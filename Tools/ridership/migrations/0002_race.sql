-- The story leaderboard (worker.js /v1/race): one row per railroad per three-day round, on a board of 30 (`grp`).
-- `player` is a hash of a random key the game made for the board (not the statistics id); `name` is three numbers
-- that pick words from the game's own lists, so nothing a player typed is ever here.
CREATE TABLE IF NOT EXISTS race (
  run    INTEGER NOT NULL,             -- season number, 0 = the one that began 27 December 2026
  round  INTEGER NOT NULL,             -- 0..4 within the season
  test   INTEGER NOT NULL DEFAULT 0,   -- 1 = TestFlight, development or Editor copy: boards of their own
  player TEXT    NOT NULL,
  grp    INTEGER NOT NULL,
  score  INTEGER NOT NULL,
  at     INTEGER NOT NULL,             -- unix seconds the score was reached (ties: the earlier one leads)
  name   TEXT    NOT NULL,
  PRIMARY KEY (run, round, test, player)
);
CREATE INDEX IF NOT EXISTS race_board  ON race (run, round, test, grp, score);
CREATE INDEX IF NOT EXISTS race_player ON race (player);
