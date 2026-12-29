// Ironhorse Frontier play statistics (Cloudflare Worker + D1 database `ironhorse-stats`).
//
//   POST /v1/plays   {"player": hex64, "os": "ios"|"android", "version": "1.4.1", "test": 0|1,
//                     "events": [{"name": "level.up", "at": 1765300000, "level": 7, "minutes": 3.5, "detail": "g2"}]}
//   POST /v1/forget  {"player": hex64}   removes everything sent under that id ("Delete account and data")
//   POST /v1/apple-signout  {"authorization": "<code>"} or {"refresh": "<token>"}   "Delete account and data" for a player signed in with Apple
//        (a refresh token is what an Android phone holds, from /v1/apple-mail/pickup):
//        trades the one-time authorization code with Apple and revokes the result, so the game leaves the player's
//        Apple ID. Secrets: SIGNIN_TEAM, SIGNIN_KEY, SIGNIN_PEM (a Sign in with Apple key for
//        com.rushingtech.ironhorsefrontier). {done: true} or {done: false, why}.
//   POST /v1/apple-mail   (a form, from Apple)   Sign in with Apple on Android: Apple posts its answer for the Services
//        ID com.rushingtech.ironhorsefrontier.signin here. The identity token is checked against Apple's keys and kept
//        for ten minutes under the state; the page then hands the browser back to ironhorse://apple-mail?state=...
//   POST /v1/apple-mail/pickup  {"key": "<43 characters>"}   the phone that started the sign-in takes its answer:
//        state = SHA-256(key) and the token's nonce must be SHA-256("nonce:" + key). {token, given, refresh} or 404.
//        `refresh` is Apple's refresh token for the Services ID (traded from the code when the answer came in): useless
//        without the worker's key, the phone keeps it only to send back to /v1/apple-signout when the player deletes.
//   GET  /v1/version  {ios, android: {latest, required}}   the versions in the stores (wrangler.toml); the game offers or demands an update.
//   GET  /v1/now   {now}   the time, in unix seconds. The game's story calendar goes by it, not by the phone's clock.
//   POST /v1/race  {"key": "<43 characters>", "run": 3, "round": 1, "score": 120, "name": "4-11-2", "test": 0|1}
//        the story leaderboard: files a railroad's renown for the round being played (by this server's clock) and answers
//        {now, open, rows: [{name, score, me}]}, its board of up to 30 railroads, best first. Score 0 only reads.
//   POST /v1/race/result {"key", "run", "round", "test"}   {now, done, place, score, of} once the round is over (place 0: not on it).
//   POST /v1/race/leave  {"key"}   takes the railroad off every board.
//
// Every field is checked and anything unexpected is dropped, so a bad copy of the game can't fill the
// database with junk. Rows older than 400 days are deleted now and then while events come in (`prune`):
// the account's free plan has no cron triggers left.

const EVENT_NAMES = new Set([
  "session.start", "play.time", "level.up", "goal.done", "guide.done", "purchase", "advert", "charter",
  // 2026-12-15: the shop and purchase outcomes, adverts not given, Settings, sign-in, iCloud, reminders, errors, fps.
  "shop.open", "buy.start", "buy.cancel", "buy.fail", "restore.tap", "restore.done",
  "advert.ask", "advert.none", "advert.short", "setting", "share.open", "rate.ask", "rate.tap",
  "signin", "signout", "account.delete", "cloud.adopt", "cloud.offer", "cloud.pick",
  "notify.permit", "notify.open", "error", "fps",
]);
const MAX_BODY = 24 * 1024;
const MAX_EVENTS = 60;
const KEEP_DAYS = 400;
// All the games' servers share one Cloudflare account and its free daily allowance of database writes, so the statistics
// take at most this many events a day (many times what players send) and leave the rest to the leaderboard and sign-in.
const DAY_SHARE = 3000;
const PLAYER = /^[0-9a-f]{64}$/;
const DETAIL = /^[A-Za-z0-9_.:\-]{1,64}$/;
const VERSION = /^[0-9A-Za-z.\-]{1,20}$/;

function reply(status, body) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "content-type": "application/json", "cache-control": "no-store" },
  });
}

async function readJson(request) {
  const declared = Number(request.headers.get("content-length") || 0);
  if (declared > MAX_BODY) return null;
  const text = await request.text();
  if (text.length > MAX_BODY) return null;
  try { return JSON.parse(text); } catch { return null; }
}

function cleanEvent(e, now) {
  if (!e || typeof e !== "object" || !EVENT_NAMES.has(e.name)) return null;
  const at = Math.floor(Number(e.at));
  // Events wait on the phone while it's offline; a week is plenty, and nothing from the future.
  if (!Number.isFinite(at) || at < now - 7 * 86400 || at > now + 600) return null;
  const level = Number.isInteger(e.level) && e.level >= 0 && e.level < 10000 ? e.level : null;
  const minutes = typeof e.minutes === "number" && e.minutes >= 0 && e.minutes <= 1440
    ? Math.round(e.minutes * 100) / 100 : null;
  const detail = typeof e.detail === "string" && DETAIL.test(e.detail) ? e.detail : null;
  return { name: e.name, at, day: new Date(at * 1000).toISOString().slice(0, 10), level, minutes, detail };
}

async function plays(request, env) {
  const body = await readJson(request);
  if (!body || !PLAYER.test(body.player || "")) return reply(400, { error: "bad request" });
  const os = body.os === "ios" || body.os === "android" ? body.os : null;
  const version = typeof body.version === "string" && VERSION.test(body.version) ? body.version : null;
  if (!os || !version || !Array.isArray(body.events)) return reply(400, { error: "bad request" });

  const now = Math.floor(Date.now() / 1000);
  const events = body.events.slice(0, MAX_EVENTS).map((e) => cleanEvent(e, now)).filter(Boolean);
  if (events.length === 0) return reply(200, { stored: 0 });

  const test = body.test === 1 || body.test === true ? 1 : 0;
  const country = typeof request.cf?.country === "string" && /^[A-Z]{2}$/.test(request.cf.country) ? request.cf.country : null;
  const today = new Date(now * 1000).toISOString().slice(0, 10);
  // Room is taken before the events are filed, in one statement, so batches that overlap can't go past the share.
  const room = await env.DB.prepare("INSERT INTO day_share (day, n) VALUES (?1, ?2) ON CONFLICT (day) DO UPDATE SET n = n + ?2 WHERE n + ?2 <= ?3 RETURNING n")
    .bind(today, events.length, DAY_SHARE).first();
  if (!room) return reply(429, { error: "full for today" });   // the game keeps them and sends them later
  const insert = env.DB.prepare(
    // A phone that never heard the answer sends the same batch again: what is already here stays as it is.
    "INSERT INTO plays (player, name, at, day, os, version, test, country, level, minutes, detail) SELECT ?1,?2,?3,?4,?5,?6,?7,?8,?9,?10,?11 " +
    "WHERE NOT EXISTS (SELECT 1 FROM plays WHERE player = ?1 AND at = ?3 AND name = ?2 AND level IS ?9 AND minutes IS ?10 AND detail IS ?11)"
  );
  await env.DB.batch(events.map((e) => insert.bind(body.player, e.name, e.at, e.day, os, version, test, country, e.level, e.minutes, e.detail)));
  return reply(200, { stored: events.length });
}

async function forget(request, env) {
  const body = await readJson(request);
  if (!body || !PLAYER.test(body.player || "")) return reply(400, { error: "bad request" });
  const r = await env.DB.prepare("DELETE FROM plays WHERE player = ?").bind(body.player).run();
  return reply(200, { removed: r.meta?.changes ?? 0 });
}

const GAME = "com.rushingtech.ironhorsefrontier";

async function appleSignout(request, env) {
  const body = await readJson(request);
  const code = body && typeof body.authorization === "string" ? body.authorization.trim() : "";
  const held = body && typeof body.refresh === "string" ? body.refresh.trim() : "";
  if ((code.length < 8 || code.length > 1024) && (held.length < 8 || held.length > 1024)) return reply(400, { done: false, why: "bad request" });
  if (!env.SIGNIN_TEAM || !env.SIGNIN_KEY || !env.SIGNIN_PEM) return reply(503, { done: false, why: "not configured" });
  const client = held ? SIGNIN_WEB : GAME;
  let jwt;
  try { jwt = await signedAs(env, client); } catch { return reply(503, { done: false, why: "not configured" }); }
  const call = (endpoint, more) => fetch("https://appleid.apple.com/auth/" + endpoint, {
    method: "POST",
    headers: { "Content-Type": "application/x-www-form-urlencoded" },
    body: new URLSearchParams(Object.assign({ client_id: client, client_secret: jwt }, more)),
  });
  try {
    if (held) {
      const out = await call("revoke", { token: held, token_type_hint: "refresh_token" });
      return out.ok ? reply(200, { done: true }) : reply(502, { done: false, why: "revoke refused" });
    }
    const token = await call("token", { grant_type: "authorization_code", code });
    if (!token.ok) return reply(502, { done: false, why: "code refused" });
    const refresh = (await token.json()).refresh_token;
    if (!refresh) return reply(502, { done: false, why: "no token" });
    const out = await call("revoke", { token: refresh, token_type_hint: "refresh_token" });
    return out.ok ? reply(200, { done: true }) : reply(502, { done: false, why: "revoke refused" });
  } catch {
    return reply(502, { done: false, why: "apple unreachable" });
  }
}

// What Apple accepts in place of a password: {iss: team, sub: client id} signed ES256 by the key, good for minutes.
// The client is the app's bundle id, or the Services ID for answers that came through Apple's web page (Android).
async function signedAs(env, client = GAME) {
  const b64 = input => {
    const bytes = typeof input === "string" ? new TextEncoder().encode(input) : new Uint8Array(input);
    let bin = ""; for (const b of bytes) bin += String.fromCharCode(b);
    return btoa(bin).replace(/=/g, "").replace(/\+/g, "-").replace(/\//g, "_");
  };
  const raw = atob(env.SIGNIN_PEM.replace(/-----(BEGIN|END) PRIVATE KEY-----/g, "").replace(/[\r\n ]/g, ""));
  const der = new Uint8Array(raw.length); for (let i = 0; i < raw.length; i++) der[i] = raw.charCodeAt(i);
  const key = await crypto.subtle.importKey("pkcs8", der, { name: "ECDSA", namedCurve: "P-256" }, false, ["sign"]);
  const t = Math.floor(Date.now() / 1000);
  const text = b64(JSON.stringify({ kid: env.SIGNIN_KEY, alg: "ES256" })) + "." + b64(JSON.stringify({ iss: env.SIGNIN_TEAM, sub: client, aud: "https://appleid.apple.com", iat: t, exp: t + 180 }));
  return text + "." + b64(await crypto.subtle.sign({ name: "ECDSA", hash: "SHA-256" }, key, new TextEncoder().encode(text)));
}

// ---- Sign in with Apple on Android ----

const SIGNIN_WEB = "com.rushingtech.ironhorsefrontier.signin";
const MAIL_SECONDS = 600;
const KEY43 = /^[A-Za-z0-9_-]{43}$/;
let appleKeys = null, appleKeysFetched = 0;

const fromB64url = s => {
  const b = s.replace(/-/g, "+").replace(/_/g, "/");
  const bin = atob(b + "=".repeat((4 - b.length % 4) % 4));
  return Uint8Array.from(bin, ch => ch.charCodeAt(0));
};
const jsonPart = s => { try { return JSON.parse(new TextDecoder().decode(fromB64url(s))); } catch { return null; } };
async function sha256url(text) {
  const d = new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text)));
  let bin = ""; for (const b of d) bin += String.fromCharCode(b);
  return btoa(bin).replace(/=/g, "").replace(/\+/g, "-").replace(/\//g, "_");
}

// The token's claims when Apple signed it for the Services ID and it is still good; otherwise null.
async function appleClaims(token) {
  if (typeof token !== "string" || token.length > 4096) return null;
  const parts = token.split(".");
  if (parts.length !== 3) return null;
  const head = jsonPart(parts[0]), body = jsonPart(parts[1]);
  const now = Math.floor(Date.now() / 1000);
  if (!head || !body || head.alg !== "RS256") return null;
  if (body.iss !== "https://appleid.apple.com" || body.aud !== SIGNIN_WEB || !(body.exp > now) || typeof body.sub !== "string") return null;
  for (let attempt = 0; attempt < 2; attempt++) {
    if (!appleKeys || attempt === 1 || Date.now() - appleKeysFetched > 3600 * 1000) {
      const r = await fetch("https://appleid.apple.com/auth/keys");
      if (!r.ok) return null;
      appleKeys = (await r.json()).keys || [];
      appleKeysFetched = Date.now();
    }
    const jwk = appleKeys.find(k => k.kid === head.kid);
    if (!jwk) continue;                      // Apple may have rotated its keys: fetch them once more
    try {
      const key = await crypto.subtle.importKey("jwk", { kty: "RSA", n: jwk.n, e: jwk.e, alg: "RS256", ext: true },
        { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" }, false, ["verify"]);
      const good = await crypto.subtle.verify("RSASSA-PKCS1-v1_5", key, fromB64url(parts[2]), new TextEncoder().encode(parts[0] + "." + parts[1]));
      return good ? body : null;
    } catch { return null; }
  }
  return null;
}

const sweepMail = env => env.DB.prepare("DELETE FROM apple_mail WHERE at < ?").bind(Math.floor(Date.now() / 1000) - MAIL_SECONDS).run();

// Trades the code Apple sent with its answer for a refresh token, kept only so the sign-in can be ended when the
// player deletes their account. "" when the worker has no key or the token isn't for the same Apple user.
async function webRefresh(env, code, sub) {
  if (!code || code.length > 1024 || !env.SIGNIN_TEAM || !env.SIGNIN_KEY || !env.SIGNIN_PEM) return "";
  try {
    const r = await fetch("https://appleid.apple.com/auth/token", {
      method: "POST",
      headers: { "Content-Type": "application/x-www-form-urlencoded" },
      body: new URLSearchParams({ client_id: SIGNIN_WEB, client_secret: await signedAs(env, SIGNIN_WEB), grant_type: "authorization_code",
        code, redirect_uri: "https://ironhorse-stats.mrnickrushing.workers.dev/v1/apple-mail" }),
    });
    if (!r.ok) return "";
    const got = await r.json();
    const again = typeof got.id_token === "string" ? jsonPart(got.id_token.split(".")[1] || "") : null;
    return again && again.sub === sub && typeof got.refresh_token === "string" ? got.refresh_token : "";
  } catch { return ""; }
}

async function appleMail(request, env) {
  const text = await request.text();
  if (text.length > 16384) return reply(413, { error: "too big" });
  await sweepMail(env);
  const form = new URLSearchParams(text);
  const state = KEY43.test(form.get("state") || "") ? form.get("state") : "";
  let how = "failed";
  if (form.get("error") === "user_cancelled_authorize") how = "cancelled";
  else if (state) {
    const claims = await appleClaims(form.get("id_token"));
    if (claims && typeof claims.nonce === "string") {
      let given = "";
      try { given = String(JSON.parse(form.get("user") || "{}")?.name?.firstName || "").slice(0, 40); } catch { given = ""; }
      const refresh = await webRefresh(env, form.get("code"), claims.sub);
      // The same answer posted twice keeps whichever refresh token was actually obtained.
      await env.DB.prepare("INSERT INTO apple_mail (state, token, nonce, given, refresh, at) VALUES (?, ?, ?, ?, ?, ?) " +
        "ON CONFLICT (state, token) DO UPDATE SET refresh = excluded.refresh WHERE apple_mail.refresh = ''")
        .bind(state, form.get("id_token"), claims.nonce, given, refresh, Math.floor(Date.now() / 1000)).run();
      how = "ok";
    }
  }
  const link = "ironhorse://apple-mail?state=" + state + (how === "ok" ? "" : "&error=" + how);
  const html = link.replace(/&/g, "&amp;");
  return new Response(`<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="refresh" content="0;url=${html}"><title>Ironhorse Frontier</title>
<style>body{margin:0;min-height:100vh;display:flex;flex-direction:column;align-items:center;justify-content:center;background:#2b3a2a;color:#fbf3dc;font:19px system-ui,sans-serif}a{margin-top:20px;padding:14px 34px;background:#e0a030;color:#2b1a05;border-radius:12px;font-weight:700;text-decoration:none}</style>
</head><body><p>${how === "ok" ? "Signed in. Heading back to your railroad&hellip;" : "Heading back to your railroad&hellip;"}</p><a href="${html}">Back to Ironhorse Frontier</a></body></html>`,
    { headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store", "referrer-policy": "no-referrer" } });
}

async function appleMailPickup(request, env) {
  const body = await readJson(request);
  if (!body || typeof body.key !== "string" || !KEY43.test(body.key)) return reply(400, { error: "bad request" });
  await sweepMail(env);
  const state = await sha256url(body.key), nonce = await sha256url("nonce:" + body.key);
  // Kept until it lapses: a phone whose connection dropped asks again with the same key, which only it holds.
  const row = await env.DB.prepare("SELECT token, given, refresh FROM apple_mail WHERE state = ? AND nonce = ? AND at >= ? ORDER BY at DESC LIMIT 1")
    .bind(state, nonce, Math.floor(Date.now() / 1000) - MAIL_SECONDS).first();
  // Apple's signature was checked when the answer came in; here only that it hasn't lapsed (no call to Apple, so a
  // hiccup there can't make a waiting answer look absent).
  const claims = row ? jsonPart(row.token.split(".")[1] || "") : null;
  if (!claims || !(claims.exp > Math.floor(Date.now() / 1000))) return reply(404, { error: "nothing waiting" });
  return reply(200, { token: row.token, given: row.given, refresh: row.refresh });
}

// ---- The story leaderboard ----
// Rounds follow Stories.cs in the game: 14-day seasons from FIRST_DAY (UTC), a round every 3 days, the last one shorter.
const FIRST_DAY = 20814, SEASON_DAYS = 14, ROUND_DAYS = 3, ROUNDS = 5, BOARD = 30;
const LINE_NAME = /^\d{1,2}-\d{1,2}-\d{1,2}$/;
const unixNow = () => Math.floor(Date.now() / 1000);

function roundNow(now) {
  const day = Math.floor(now / 86400) - FIRST_DAY;
  return { run: Math.floor(day / SEASON_DAYS), round: Math.min(ROUNDS - 1, Math.floor((((day % SEASON_DAYS) + SEASON_DAYS) % SEASON_DAYS) / ROUND_DAYS)) };
}
const roundStart = (run, round) => (FIRST_DAY + run * SEASON_DAYS + round * ROUND_DAYS) * 86400;
const roundEnd = (run, round) => (FIRST_DAY + run * SEASON_DAYS + Math.min(SEASON_DAYS, (round + 1) * ROUND_DAYS)) * 86400;

// The most a round can have earned by now: every chapter open so far, finished in this round, and trains and works without a
// break (500 for a keen first hour). The game reports its own score, so this only keeps impossible ones off the board.
const mostRenown = (run, round, now) =>
  [150, 190, 230, 270, 400].slice(0, round + 1).reduce((a, b) => a + b, 0) + 500 + Math.floor((now - roundStart(run, round)) / 60);

async function raceBody(request, env) {
  // The address only counts requests for a minute inside Cloudflare's limiter; it is not stored.
  if (env.RACE_GATE && !(await env.RACE_GATE.limit({ key: request.headers.get("cf-connecting-ip") || "" })).success) return { status: 429 };
  const body = await readJson(request);
  if (!body || typeof body.key !== "string" || !KEY43.test(body.key)) return { status: 400 };
  return { body, player: await sha256url("race:" + body.key), test: body.test === 1 ? 1 : 0 };
}
const roundIn = body => Number.isInteger(body.run) && body.run >= 0 && Number.isInteger(body.round) && body.round >= 0 && body.round < ROUNDS;

// The newest board, or the next one once it is full. Counted per board, so lines that were removed don't send newcomers to a full one.
const OPEN_BOARD = `COALESCE((SELECT grp + (COUNT(*) >= ${BOARD}) FROM race WHERE run = ? AND round = ? AND test = ? GROUP BY grp ORDER BY grp DESC LIMIT 1), 0)`;

async function race(request, env) {
  const { status, body, player, test } = await raceBody(request, env);
  if (status) return reply(status, { error: "refused" });
  if (!roundIn(body) || !Number.isInteger(body.score) || body.score < 0 || !LINE_NAME.test(body.name || "")) return reply(400, { error: "bad request" });
  const now = unixNow(), on = roundNow(now), { run, round, score, name } = body;
  if (run !== on.run || round !== on.round) return reply(200, { now, open: false, rows: [] });
  if (score > mostRenown(run, round, now)) return reply(422, { error: "too much", now });
  const at = [run, round, test];
  if (score > 0) {
    // Ties go to whoever got there first, so `at` moves only when the score does.
    const filed = await env.DB.prepare("UPDATE race SET name = ?, at = CASE WHEN ? > score THEN ? ELSE at END, score = MAX(score, ?) WHERE run = ? AND round = ? AND test = ? AND player = ?")
      .bind(name, score, now, score, ...at, player).run();
    if (!filed.meta?.changes)
      await env.DB.prepare(`INSERT INTO race (run, round, test, player, grp, score, at, name) VALUES (?, ?, ?, ?, ${OPEN_BOARD}, ?, ?, ?) ON CONFLICT DO NOTHING`)
        .bind(...at, player, ...at, score, now, name).run();
  }
  // Someone who hasn't scored yet sees the board they would join.
  const mine = await env.DB.prepare("SELECT grp FROM race WHERE run = ? AND round = ? AND test = ? AND player = ?").bind(...at, player).first()
    ?? await env.DB.prepare(`SELECT ${OPEN_BOARD} AS grp`).bind(...at).first();
  const { results } = await env.DB.prepare("SELECT player, name, score FROM race WHERE run = ? AND round = ? AND test = ? AND grp = ? ORDER BY score DESC, at, player LIMIT 60")
    .bind(...at, mine.grp).all();
  return reply(200, { now, open: true, rows: results.map(x => ({ name: x.name, score: x.score, me: x.player === player })) });
}

async function raceResult(request, env) {
  const { status, body, player, test } = await raceBody(request, env);
  if (status) return reply(status, { error: "refused" });
  if (!roundIn(body)) return reply(400, { error: "bad request" });
  const now = unixNow();
  if (now < roundEnd(body.run, body.round)) return reply(200, { now, done: false, place: 0, score: 0, of: 0 });
  const at = [body.run, body.round, test];
  const me = await env.DB.prepare("SELECT grp, score, at FROM race WHERE run = ? AND round = ? AND test = ? AND player = ?").bind(...at, player).first();
  if (!me) return reply(200, { now, done: true, place: 0, score: 0, of: 0 });
  const n = await env.DB.prepare("SELECT COUNT(*) AS n, SUM(score > ? OR (score = ? AND (at < ? OR (at = ? AND player < ?)))) AS ahead FROM race WHERE run = ? AND round = ? AND test = ? AND grp = ?")
    .bind(me.score, me.score, me.at, me.at, player, ...at, me.grp).first();
  return reply(200, { now, done: true, place: n.ahead + 1, score: me.score, of: n.n });
}

async function raceLeave(request, env) {
  const { status, player } = await raceBody(request, env);
  if (status) return reply(status, { error: "refused" });
  const r = await env.DB.prepare("DELETE FROM race WHERE player = ?").bind(player).run();
  return reply(200, { removed: r.meta?.changes ?? 0 });
}

async function prune(env) {
  const cutoff = Math.floor(Date.now() / 1000) - KEEP_DAYS * 86400;
  await env.DB.prepare("DELETE FROM plays WHERE at < ?").bind(cutoff).run();
  await env.DB.prepare("DELETE FROM day_share WHERE day < ?").bind(new Date(Date.now() - 86400e3).toISOString().slice(0, 10)).run();
  await env.DB.prepare("DELETE FROM race WHERE run < ?").bind(roundNow(unixNow()).run - 4).run();   // two months of boards
}

let swept = 0;

export default {
  async fetch(request, env, ctx) {
    const { pathname } = new URL(request.url);
    // Lapsed sign-in answers go with whatever request comes next, at most once a minute per copy of the worker.
    if (Date.now() - swept > 60000) { swept = Date.now(); ctx?.waitUntil(sweepMail(env).catch(() => {})); }
    // Apple posts sign-in answers from its page in the player's browser, so the address is the player's here too.
    if (request.method === "POST" && !pathname.startsWith("/v1/race") && env.RACE_GATE
      && !(await env.RACE_GATE.limit({ key: "post:" + (request.headers.get("cf-connecting-ip") || "") })).success) return reply(429, { error: "slow down" });
    if (request.method === "POST" && pathname === "/v1/plays") {
      if (Math.random() < 1 / 500) ctx.waitUntil(prune(env));
      return plays(request, env);
    }
    if (request.method === "POST" && pathname === "/v1/forget") return forget(request, env);
    if (request.method === "POST" && pathname === "/v1/apple-signout") return appleSignout(request, env);
    if (request.method === "POST" && pathname === "/v1/apple-mail") return appleMail(request, env);
    if (request.method === "POST" && pathname === "/v1/apple-mail/pickup") return appleMailPickup(request, env);
    if (request.method === "GET" && pathname === "/v1/now") return reply(200, { now: unixNow() });
    if (request.method === "GET" && pathname === "/v1/version") return reply(200, {
      ios: { latest: env.LATEST_IOS || "", required: env.REQUIRED_IOS || "" },
      android: { latest: env.LATEST_ANDROID || "", required: env.REQUIRED_ANDROID || "" },
    });
    if (request.method === "POST" && pathname === "/v1/race") return race(request, env);
    if (request.method === "POST" && pathname === "/v1/race/result") return raceResult(request, env);
    if (request.method === "POST" && pathname === "/v1/race/leave") return raceLeave(request, env);
    if (request.method === "GET" && pathname === "/") return reply(200, { service: "ironhorse-stats" });
    return reply(404, { error: "not found" });
  },
};
