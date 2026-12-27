# Ridership: Ironhorse Frontier play statistics

Who's playing and how: players today / this week / this month, new players, sessions and minutes played, how far
they get, whether they come back, the first-launch guide, purchases, adverts, store, version and country.

```bash
python3 Tools/ridership/report.py          # App Store and Google Play copies
python3 Tools/ridership/report.py --test   # TestFlight, development and Editor copies
```

- **Game side**: `Assets/Scripts/Core/Ridership.cs` (`RidershipLog`: what's recorded, the queue, the batch JSON;
  tested in `RidershipTests`) and `Assets/Scripts/Game/Platform/Ridership.cs` (sends a batch every two minutes and
  when the app goes to the background, keeps unsent events in PlayerPrefs, Settings switch, `Forget` on
  "Delete account and data"). Off in the Editor unless `Ridership.SendFromEditor = true`.
- **Events**: `session.start` (`new` on a brand-new railroad; back after 5+ minutes away is a new session),
  `play.time` (minutes), `level.up`, `goal.done` (g1-g5 are the guide), `guide.done` (`finished` or
  `skipped:gN`), `purchase` (product id), `advert` (reward), `charter` (new territory). Every event carries the level.
- **Added 2026-12-15** (each name is in `EVENT_NAMES` in `worker.js`; deploy the worker before a build sends them,
  or the server drops them). `detail` is one word of letters, digits and `_ . : -`, 64 characters at most:
  | Event | detail |
  |---|---|
  | `shop.open` | the shop tab |
  | `buy.start`, `buy.cancel` | product id (`purchase` is the completed one) |
  | `buy.fail` | `reason:product`; reason is network, pending, notallowed, owned, store, payment, other or unknown |
  | `restore.tap`, `restore.done` | -, how many came back |
  | `advert.ask`, `advert.short` | reward (`advert` is the rewarded one) |
  | `advert.none` | `limit:reward`, `off:reward` (no ad network) or `unloaded:reward` |
  | `setting` | `music|sfx|vibration|reminders|batterysaver|statistics:on|off` (turning statistics off can't be sent) |
  | `share.open`, `rate.tap` | -, `settings` or `card` |
  | `rate.ask` | `apple` (the review sheet was requested; Apple may not show it), `play` (Play's flow launched) or `card` |
  | `signin`, `signout` | `apple` or `google` |
  | `account.delete` | - (sent under the new id, from the fresh railroad) |
  | `cloud.adopt`, `cloud.offer`, `cloud.pick` | -, -, `local` or `cloud` |
  | `notify.permit`, `notify.open` | `yes` or `no`, - |
  | `error` | `ExceptionType:Class.Method` (never the message text); each once a session, ten a session at most |
  | `fps` | frames a second over 5 minutes of play, `:lite` or `:full` (battery saver) |

```bash
Q() { npx wrangler d1 execute ironhorse-stats --remote --command "$1"; }
# Purchase funnel by product (last 30 days).
Q "SELECT name, detail, COUNT(*), COUNT(DISTINCT player) FROM plays WHERE test = 0 AND day >= date('now','-29 days')
   AND name IN ('shop.open','buy.start','buy.cancel','buy.fail','purchase') GROUP BY 1, 2 ORDER BY 2, 1"
# Adverts asked for against given and not available.
Q "SELECT name, detail, COUNT(*) FROM plays WHERE test = 0 AND name LIKE 'advert%' GROUP BY 1, 2 ORDER BY 3 DESC"
# Errors per version.
Q "SELECT version, detail, COUNT(*), COUNT(DISTINCT player) FROM plays WHERE name = 'error' GROUP BY 1, 2 ORDER BY 1 DESC, 3 DESC"
# Frame rate by store and setting.
Q "SELECT os, substr(detail, instr(detail, ':') + 1) AS mode, ROUND(AVG(CAST(detail AS INTEGER)), 1), COUNT(*)
   FROM plays WHERE test = 0 AND name = 'fps' GROUP BY 1, 2"
```
- **Privacy**: the player is a SHA-256 of a random id made on the device; no name, account, advertising id or IP
  address is stored (Cloudflare's two-letter country is). Rows older than 400 days are deleted. The privacy page
  (gh-pages `privacy.html`) describes it.
- **Server**: Cloudflare Worker `ironhorse-stats` (https://ironhorse-stats.mrnickrushing.workers.dev) and D1 database
  `ironhorse-stats` (schema in `schema.sql`). Deploy with `npx wrangler deploy` from this folder. The account's
  free plan has no cron triggers left, so old rows are pruned on about one request in 500.
- **Story leaderboard** (`/v1/race`, `/v1/race/result`, `/v1/race/leave`, and `/v1/now` for the time; table `race`,
  `migrations/0002_race.sql`): boards of 30 railroads per three-day round, by this server's clock (midnight UTC). The game
  side is `Core/Race.cs` and `Platform/RaceWire.cs`. A railroad is a hash of a random key made for the board (not the
  statistics id) and a name of three numbers that pick words from the game's lists: no free text. Scores are what the game
  reports; only impossible ones are refused (`mostRenown`). Test copies have boards of their own. `FIRST_DAY`, the season and
  round lengths and the chapter totals must match `Stories.cs` (tests on both sides check). Try it locally with
  `npx wrangler d1 execute ironhorse-stats --local --file schema.sql && npx wrangler dev --local --port 8799`, then in the
  Editor set `Ridership.Endpoint = "http://127.0.0.1:8799"`, `RaceWire.InEditor = true` and `RaceWire.Attach(G.Session)`.
  A round's board: `SELECT grp, name, score FROM race WHERE test = 0 AND run = 0 AND round = 0 ORDER BY 1, 3 DESC`.
- Ad hoc questions: `npx wrangler d1 execute ironhorse-stats --remote --command "SELECT ..."`.
