// Sign in with Apple on Android: Apple's answer waits under the state; only the phone's key picks it up.
// Run in Tools/ridership: node --test
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { DatabaseSync } from "node:sqlite";
import worker from "../worker.js";

const keys = await crypto.subtle.generateKey({ name: "RSASSA-PKCS1-v1_5", modulusLength: 2048, publicExponent: new Uint8Array([1, 0, 1]), hash: "SHA-256" }, true, ["sign", "verify"]);
const pub = await crypto.subtle.exportKey("jwk", keys.publicKey);
const passThrough = globalThis.fetch;
const appleCalls = [];
globalThis.fetch = async (url, init) => {
  url = String(url);
  if (url === "https://appleid.apple.com/auth/keys")
    return new Response(JSON.stringify({ keys: [{ kty: "RSA", kid: "t1", alg: "RS256", n: pub.n, e: pub.e }] }));
  if (url === "https://appleid.apple.com/auth/token" || url === "https://appleid.apple.com/auth/revoke") {
    const form = new URLSearchParams(init.body.toString());
    appleCalls.push({ url, form });
    if (url.endsWith("/revoke")) return new Response("", { status: 200 });
    const who = form.get("code") === "code-for-someone-else" ? "000777.other" : "000123.feed.0456";
    return new Response(JSON.stringify({ refresh_token: "refresh-" + form.get("code"), id_token: "x." + b64(JSON.stringify({ sub: who })) + ".y" }));
  }
  return passThrough(url, init);
};

const b64 = x => Buffer.from(x).toString("base64url");
const hash = async t => b64(new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(t))));
async function appleToken(extra) {
  const now = Math.floor(Date.now() / 1000);
  const h = b64(JSON.stringify({ alg: "RS256", kid: "t1" }));
  const b = b64(JSON.stringify({ iss: "https://appleid.apple.com", aud: "com.rushingtech.ironhorsefrontier.signin", sub: "000123.feed.0456", exp: now + 600, iat: now, ...extra }));
  return h + "." + b + "." + b64(await crypto.subtle.sign("RSASSA-PKCS1-v1_5", keys.privateKey, new TextEncoder().encode(h + "." + b)));
}

const db = new DatabaseSync(":memory:");
db.exec(readFileSync(new URL("../schema.sql", import.meta.url), "utf8"));
const prep = (sql, args = []) => ({
  bind: (...a) => prep(sql, a),
  first: async () => db.prepare(sql).get(...args) ?? null,
  run: async () => db.prepare(sql).run(...args),
});
const ec = await crypto.subtle.generateKey({ name: "ECDSA", namedCurve: "P-256" }, true, ["sign"]);
const pem = "-----BEGIN PRIVATE KEY-----\n" + Buffer.from(await crypto.subtle.exportKey("pkcs8", ec.privateKey)).toString("base64") + "\n-----END PRIVATE KEY-----";
const env = { DB: { prepare: sql => prep(sql) }, SIGNIN_TEAM: "TEAM", SIGNIN_KEY: "KEY", SIGNIN_PEM: pem };
const ctx = { waitUntil() {} };

const mail = form => worker.fetch(new Request("https://w/v1/apple-mail", { method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" }, body: new URLSearchParams(form).toString() }), env, ctx);
const pickup = key => worker.fetch(new Request("https://w/v1/apple-mail/pickup", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ key }) }), env, ctx);
const linkIn = async res => new URL(/url=([^"]+)"/.exec(await res.text())[1].replace(/&amp;/g, "&").replace("ironhorse://", "https://x/"));
const freshKey = () => b64(crypto.getRandomValues(new Uint8Array(32)));

test("the answer waits under the state; the link back carries the state only; the key picks it up", async () => {
  const key = freshKey(), state = await hash(key);
  const token = await appleToken({ nonce: await hash("nonce:" + key) });
  const link = await linkIn(await mail({ state, id_token: token, code: "c", user: JSON.stringify({ name: { firstName: "Ada" } }) }));
  assert.deepEqual([...link.searchParams.keys()], ["state"]);
  assert.equal((await pickup(state)).status, 404, "the state alone is not the key");
  const got = await pickup(key);
  assert.equal(got.status, 200);
  assert.deepEqual(await got.json(), { token, given: "Ada", refresh: "refresh-c" });
  const trade = appleCalls.find(c => c.url.endsWith("/token"));
  assert.equal(trade.form.get("client_id"), "com.rushingtech.ironhorsefrontier.signin");
  assert.equal(trade.form.get("redirect_uri"), "https://ironhorse-stats.mrnickrushing.workers.dev/v1/apple-mail");
  assert.equal((await pickup(key)).status, 200, "asked again after a dropped connection");
});

test("tokens Apple didn't sign for the Services ID, cancels and odd states are turned away", async () => {
  const key = freshKey(), state = await hash(key), nonce = await hash("nonce:" + key);
  assert.equal((await linkIn(await mail({ state, id_token: await appleToken({ nonce, aud: "com.rushingtech.ironhorsefrontier" }) }))).searchParams.get("error"), "failed");
  const forged = (await appleToken({ nonce })).replace(/\.[^.]+$/, "." + b64(new Uint8Array(256)));
  assert.equal((await linkIn(await mail({ state, id_token: forged }))).searchParams.get("error"), "failed");
  assert.equal((await linkIn(await mail({ state, id_token: await appleToken({ nonce, exp: 5 }) }))).searchParams.get("error"), "failed");
  assert.equal((await linkIn(await mail({ state, error: "user_cancelled_authorize" }))).searchParams.get("error"), "cancelled");
  assert.equal((await linkIn(await mail({ state: "x\"><script>", id_token: await appleToken({ nonce }) }))).searchParams.get("state"), "");
  assert.equal((await pickup(key)).status, 404);
});

test("someone else's answer under the same state neither counts nor pushes the real one out", async () => {
  const key = freshKey(), state = await hash(key);
  await mail({ state, id_token: await appleToken({ nonce: "not-this-phone" }) });
  assert.equal((await pickup(key)).status, 404);
  const real = await appleToken({ nonce: await hash("nonce:" + key), sub: "000999.real" });
  await mail({ state, id_token: real });
  await mail({ state, id_token: await appleToken({ nonce: "not-this-phone-either" }) });
  assert.equal((await (await pickup(key)).json()).token, real);
});

test("a refresh token for another Apple user is not kept; a held one is revoked for the Services ID", async () => {
  const key = freshKey(), state = await hash(key);
  await mail({ state, id_token: await appleToken({ nonce: await hash("nonce:" + key) }), code: "code-for-someone-else" });
  assert.equal((await (await pickup(key)).json()).refresh, "");
  const out = await worker.fetch(new Request("https://w/v1/apple-signout", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ refresh: "refresh-abcdefgh" }) }), env, ctx);
  assert.equal(out.status, 200);
  const revoke = appleCalls.at(-1);
  assert.ok(revoke.url.endsWith("/revoke"));
  assert.equal(revoke.form.get("client_id"), "com.rushingtech.ironhorsefrontier.signin");
  assert.equal(revoke.form.get("token"), "refresh-abcdefgh");
});
