import { test } from "node:test";
import assert from "node:assert/strict";
import worker from "../worker.js";

const ask = async env => (await worker.fetch(new Request("https://w/v1/version"), { DB: { prepare: () => ({ bind() { return this; }, run: async () => ({}) }) }, ...env }, { waitUntil() {} })).json();

test("each store has its own versions, and none set means nothing to say", async () => {
  assert.deepEqual(await ask({ LATEST_IOS: "2.6", REQUIRED_ANDROID: "2.5", LATEST_ANDROID: "2.5" }),
    { ios: { latest: "2.6", required: "" }, android: { latest: "2.5", required: "2.5" } });
  assert.deepEqual(await ask({}), { ios: { latest: "", required: "" }, android: { latest: "", required: "" } });
});
