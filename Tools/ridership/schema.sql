-- Ironhorse Frontier play statistics: one row per event a copy of the game reports.
-- No names, emails, IP addresses or device identifiers: `player` is a hash of a random id the game makes
-- on first launch (a new one after "Delete account and data").
CREATE TABLE IF NOT EXISTS plays (
  id      INTEGER PRIMARY KEY,
  player  TEXT    NOT NULL,           -- 64 hex characters
  name    TEXT    NOT NULL,           -- session.start, play.time, level.up, goal.done, guide.done, purchase, advert
  at      INTEGER NOT NULL,           -- unix seconds, when it happened on the phone
  day     TEXT    NOT NULL,           -- UTC date of `at`, YYYY-MM-DD
  os      TEXT    NOT NULL,           -- ios | android
  version TEXT    NOT NULL,
  test    INTEGER NOT NULL DEFAULT 0, -- 1 = TestFlight, development or Editor copy
  country TEXT,                       -- two letters, from Cloudflare; the address itself is never stored
  level   INTEGER,
  minutes REAL,                       -- play.time only
  detail  TEXT                        -- goal id, product id, advert reward...
);
CREATE INDEX IF NOT EXISTS plays_day    ON plays (day, name);
CREATE INDEX IF NOT EXISTS plays_player ON plays (player, at);
