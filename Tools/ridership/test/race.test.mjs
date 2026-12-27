// The story leaderboard: rounds by the server's clock, boards of 30, ties, impossible scores, results and leaving.
import { test, beforeEach } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { DatabaseSync } from "node:sqlite";
import worker from "../worker.js";

const db = new DatabaseSync(":memory:");
db.exec(readFileSync(new URL("../schema.sql", import.meta.url), "utf8"));
const statement = (sql, args = []) => ({
  bind: (...a) => statement(sql, a),
  run: async () => ({ meta: { changes: Number(db.prepare(sql).run(...args).changes) } }),
  first: async () => db.prepare(sql).get(...args) ?? null,
  all: async () => ({ results: db.prepare(sql).all(...args) }),
});
const env = { DB: { prepare: sql => statement(sql) } };
const DAY = 86400, FIRST = 20814 * DAY;
let clock = 0;
Date.now = () => clock * 1000;
const key = n => String(n).padStart(43, "k");
const call = async (path, body) => {
  const res = await worker.fetch(new Request("https://w/v1/race" + path, { method: "POST", body: JSON.stringify(body) }), env, { waitUntil() {} });
  return { status: res.status, ...(await res.json()) };
};
const file = (n, score, more = {}) => call("", { key: key(n), run: 0, round: 0, score, name: "1-2-3", test: 0, ...more });
const result = (n, more = {}) => call("/result", { key: key(n), run: 0, round: 0, test: 0, ...more });

beforeEach(() => { db.exec("DELETE FROM race"); clock = FIRST + DAY; });

test("a board is best first, marks the reader and never shows who anyone is", async () => {
  await file(1, 50); await file(2, 90);
  const b = await file(3, 70);
  assert.deepEqual(b.rows, [{ name: "1-2-3", score: 90, me: false }, { name: "1-2-3", score: 70, me: true }, { name: "1-2-3", score: 50, me: false }]);
  assert.equal(b.now, clock);
});

test("a score only climbs, and reading with 0 files nothing", async () => {
  await file(1, 80); await file(1, 20);
  assert.equal((await file(2, 0)).rows.length, 1);
  assert.equal(db.prepare("SELECT score FROM race").get().score, 80);
});

test("ties go to the first there, in the board and in the result", async () => {
  await file(1, 60); clock += 60; await file(2, 60); clock += 60; await file(1, 60);
  clock = FIRST + 3 * DAY;
  assert.equal((await result(1)).place, 1);
  assert.deepEqual(await result(2), { status: 200, now: clock, done: true, place: 2, score: 60, of: 2 });
});

test("only the round on now takes scores; results wait for its end; the last round is two days", async () => {
  await file(1, 60);
  assert.equal((await file(1, 60, { round: 1 })).open, false);
  assert.equal((await file(1, 60, { run: 1 })).open, false);
  assert.equal((await result(1)).done, false);
  clock = FIRST + 3 * DAY;
  assert.equal((await file(1, 90)).open, false);
  assert.equal((await file(1, 90, { round: 1 })).open, true);
  clock = FIRST + 13 * DAY;
  assert.equal((await file(1, 90, { round: 4 })).open, true);
  clock = FIRST + 14 * DAY;
  assert.equal((await result(1, { round: 4 })).place, 1);
  assert.equal((await file(1, 90, { run: 1 })).open, true);
});

test("the 31st railroad starts a second board", async () => {
  for (let n = 1; n <= 31; n++) await file(n, 10 + n);
  assert.equal((await file(1, 11)).rows.length, 30);
  assert.equal((await file(31, 41)).rows.length, 1);
  clock = FIRST + 3 * DAY;
  assert.equal((await result(31)).place, 1);
  assert.equal((await result(1)).place, 30);
});

test("impossible scores, bad names and keys are refused", async () => {
  assert.equal((await file(1, 5000)).status, 422);
  assert.equal((await file(1, 50, { name: "Rude Name" })).status, 400);
  assert.equal((await file(1, 50, { key: "short" })).status, 400);
  assert.equal((await file(1, 1.5)).status, 400);
  assert.equal(db.prepare("SELECT COUNT(*) AS n FROM race").get().n, 0);
});

test("test copies race among themselves, and leaving clears every round", async () => {
  await file(1, 50); await file(1, 60, { test: 1 });
  assert.equal((await file(2, 0)).rows.length, 1);
  assert.equal((await call("/leave", { key: key(1) })).removed, 2);
  assert.equal((await result(1)).place, 0);
});

test("too many requests are turned away", async () => {
  env.RACE_GATE = { limit: async () => ({ success: false }) };
  assert.equal((await file(1, 50)).status, 429);
  delete env.RACE_GATE;
});

test("a full board stays full when an older one loses a line", async () => {
  clock = FIRST + DAY;
  const big = i => file(1000 + i, 1, { round: 0, run: 0 });
  for (let i = 0; i < 61; i++) await big(i);
  const boards = () => db.prepare("SELECT grp, COUNT(*) AS n FROM race WHERE run = 0 AND round = 0 AND test = 0 GROUP BY grp ORDER BY grp").all().map(r => r.n);
  const before = boards();
  await call("/leave", { key: key(1000) });
  for (let i = 61; i < 90; i++) await big(i);
  assert.ok(Math.max(...boards()) <= 30, JSON.stringify([before, boards()]));
});

test("the rounds and the most a round can earn are the game's own (Stories.cs)", async () => {
  const cs = readFileSync(new URL("../../../Assets/Scripts/Core/Stories.cs", import.meta.url), "utf8");
  assert.match(cs, /SeasonDays = 14, ChapterDays = 3/);
  assert.match(cs, /FirstDay = 20814;/);
  assert.match(cs, /st\.Renown = 30 \+ 10 \* index \+ 5 \* s;/);   // per chapter 150, 190, 230, 270, 400 (RaceTests checks)
  clock = FIRST + 13 * DAY;
  assert.equal((await file(1, 1240, { round: 4 })).open, true);
});
