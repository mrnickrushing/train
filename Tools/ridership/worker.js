// Ironhorse Frontier play statistics (Cloudflare Worker + D1 database `ironhorse-stats`).
//
//   POST /v1/plays   {"player": hex64, "os": "ios"|"android", "version": "1.4.1", "test": 0|1,
//                     "events": [{"name": "level.up", "at": 1765300000, "level": 7, "minutes": 3.5, "detail": "g2"}]}
//   POST /v1/forget  {"player": hex64}   removes everything sent under that id ("Delete account and data")
//   POST /v1/apple-signout  {"authorization": "<code>"}   "Delete account and data" for a player signed in with Apple:
//        trades the one-time authorization code with Apple and revokes the result, so the game leaves the player's
//        Apple ID. Secrets: SIGNIN_TEAM, SIGNIN_KEY, SIGNIN_PEM (a Sign in with Apple key for
//        com.rushingtech.ironhorsefrontier). {done: true} or {done: false, why}.
//
// Every field is checked and anything unexpected is dropped, so a bad copy of the game can't fill the
// database with junk. Rows older than 400 days are deleted now and then while events come in (`prune`):
// the account's free plan has no cron triggers left.

const EVENT_NAMES = new Set([
  "session.start", "play.time", "level.up", "goal.done", "guide.done", "purchase", "advert", "charter",
]);
const MAX_BODY = 24 * 1024;
const MAX_EVENTS = 60;
const KEEP_DAYS = 400;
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
  const insert = env.DB.prepare(
    "INSERT INTO plays (player, name, at, day, os, version, test, country, level, minutes, detail) VALUES (?,?,?,?,?,?,?,?,?,?,?)"
  );
  await env.DB.batch(events.map((e) =>
    insert.bind(body.player, e.name, e.at, e.day, os, version, test, country, e.level, e.minutes, e.detail)));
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
  if (code.length < 8 || code.length > 1024) return reply(400, { done: false, why: "bad request" });
  if (!env.SIGNIN_TEAM || !env.SIGNIN_KEY || !env.SIGNIN_PEM) return reply(503, { done: false, why: "not configured" });
  let jwt;
  try { jwt = await signedAs(env); } catch { return reply(503, { done: false, why: "not configured" }); }
  const call = (endpoint, more) => fetch("https://appleid.apple.com/auth/" + endpoint, {
    method: "POST",
    headers: { "Content-Type": "application/x-www-form-urlencoded" },
    body: new URLSearchParams(Object.assign({ client_id: GAME, client_secret: jwt }, more)),
  });
  try {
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

// What Apple accepts in place of a password: {iss: team, sub: bundle id} signed ES256 by the key, good for minutes.
async function signedAs(env) {
  const b64 = input => {
    const bytes = typeof input === "string" ? new TextEncoder().encode(input) : new Uint8Array(input);
    let bin = ""; for (const b of bytes) bin += String.fromCharCode(b);
    return btoa(bin).replace(/=/g, "").replace(/\+/g, "-").replace(/\//g, "_");
  };
  const raw = atob(env.SIGNIN_PEM.replace(/-----(BEGIN|END) PRIVATE KEY-----/g, "").replace(/[\r\n ]/g, ""));
  const der = new Uint8Array(raw.length); for (let i = 0; i < raw.length; i++) der[i] = raw.charCodeAt(i);
  const key = await crypto.subtle.importKey("pkcs8", der, { name: "ECDSA", namedCurve: "P-256" }, false, ["sign"]);
  const t = Math.floor(Date.now() / 1000);
  const text = b64(JSON.stringify({ kid: env.SIGNIN_KEY, alg: "ES256" })) + "." + b64(JSON.stringify({ iss: env.SIGNIN_TEAM, sub: GAME, aud: "https://appleid.apple.com", iat: t, exp: t + 180 }));
  return text + "." + b64(await crypto.subtle.sign({ name: "ECDSA", hash: "SHA-256" }, key, new TextEncoder().encode(text)));
}

async function prune(env) {
  const cutoff = Math.floor(Date.now() / 1000) - KEEP_DAYS * 86400;
  await env.DB.prepare("DELETE FROM plays WHERE at < ?").bind(cutoff).run();
}

export default {
  async fetch(request, env, ctx) {
    const { pathname } = new URL(request.url);
    if (request.method === "POST" && pathname === "/v1/plays") {
      if (Math.random() < 1 / 500) ctx.waitUntil(prune(env));
      return plays(request, env);
    }
    if (request.method === "POST" && pathname === "/v1/forget") return forget(request, env);
    if (request.method === "POST" && pathname === "/v1/apple-signout") return appleSignout(request, env);
    if (request.method === "GET" && pathname === "/") return reply(200, { service: "ironhorse-stats" });
    return reply(404, { error: "not found" });
  },
};
