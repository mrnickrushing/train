// The play statistics: which event names are filed, and what happens to the detail.
// Run in Tools/ridership: node --test
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { DatabaseSync } from "node:sqlite";
import worker from "../worker.js";

const db = new DatabaseSync(":memory:");
db.exec(readFileSync(new URL("../schema.sql", import.meta.url), "utf8"));
const statement = (sql, args = []) => ({
  bind: (...a) => statement(sql, a),
  run: async () => db.prepare(sql).run(...args),
  first: async () => db.prepare(sql).get(...args) ?? null,
  all: async () => ({ results: db.prepare(sql).all(...args) }),
});
const env = { DB: { prepare: sql => statement(sql), batch: async list => Promise.all(list.map(s => s.run())) } };
const ctx = { waitUntil() {} };
const player = "a".repeat(64);
const send = events => worker.fetch(new Request("https://w/v1/plays", {
  method: "POST", headers: { "content-type": "application/json" },
  body: JSON.stringify({ player, os: "ios", version: "1.5.0", test: 1, events }),
}), env, ctx);

const added = ["shop.open", "buy.start", "buy.cancel", "buy.fail", "restore.tap", "restore.done", "advert.ask", "advert.none",
  "advert.short", "setting", "share.open", "rate.ask", "rate.tap", "signin", "signout", "account.delete", "cloud.adopt",
  "cloud.offer", "cloud.pick", "notify.permit", "notify.open", "error", "fps"];

test("every event the game added on 2026-12-15 is filed, with its detail", async () => {
  const at = Math.floor(Date.now() / 1000);
  const res = await send(added.map(name => ({ name, at, level: 4, detail: name === "error" ? "NullReferenceException:UIRoot.OpenShop" : "x:1" })));
  assert.equal(res.status, 200);
  assert.deepEqual(await res.json(), { stored: added.length });
  const kept = db.prepare("SELECT name, detail FROM plays WHERE player = ? ORDER BY rowid").all(player);
  assert.deepEqual(kept.map(r => r.name), added);
  assert.equal(kept.find(r => r.name === "error").detail, "NullReferenceException:UIRoot.OpenShop");
});

test("unknown names are dropped and free text never reaches the detail", async () => {
  const at = Math.floor(Date.now() / 1000);
  db.exec("DELETE FROM plays");
  const res = await send([{ name: "made.up", at, level: 1 }, { name: "error", at, level: 1, detail: "Object reference not set (me@mail.com)" }]);
  assert.deepEqual(await res.json(), { stored: 1 });
  assert.equal(db.prepare("SELECT detail FROM plays").get().detail, null);
});

test("a day's share of events, then no more until tomorrow", async () => {
  const at = Math.floor(Date.now() / 1000), today = new Date().toISOString().slice(0, 10);
  db.exec("DELETE FROM plays; DELETE FROM day_share");
  assert.equal((await send([{ name: "level.up", at, level: 2 }, { name: "level.up", at, level: 3 }])).status, 200);
  assert.equal(db.prepare("SELECT n FROM day_share WHERE day = ?").get(today).n, 2);
  db.prepare("UPDATE day_share SET n = 2999").run();
  assert.equal((await send([{ name: "level.up", at, level: 4 }, { name: "level.up", at, level: 5 }])).status, 429);   // two don't fit in one
  const rush = await Promise.all([6, 7, 8, 9].map(level => send([{ name: "level.up", at, level }])));
  assert.deepEqual(rush.map(r => r.status).sort(), [200, 429, 429, 429]);
  assert.equal(db.prepare("SELECT COUNT(*) AS n FROM plays").get().n, 3);
  assert.equal(db.prepare("SELECT n FROM day_share WHERE day = ?").get(today).n, 3000);
  db.prepare("UPDATE day_share SET day = '2020-01-01'").run();
  assert.equal((await send([{ name: "level.up", at, level: 4 }])).status, 200);
});
