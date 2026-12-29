-- How many events the statistics took today (worker.js DAY_SHARE): one row per UTC day, old ones pruned.
CREATE TABLE IF NOT EXISTS day_share (day TEXT PRIMARY KEY, n INTEGER NOT NULL) WITHOUT ROWID;
