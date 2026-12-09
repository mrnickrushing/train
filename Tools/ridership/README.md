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
- **Privacy**: the player is a SHA-256 of a random id made on the device; no name, account, advertising id or IP
  address is stored (Cloudflare's two-letter country is). Rows older than 400 days are deleted. The privacy page
  (gh-pages `privacy.html`) describes it.
- **Server**: Cloudflare Worker `ironhorse-stats` (https://ironhorse-stats.mrnickrushing.workers.dev) and D1 database
  `ironhorse-stats` (schema in `schema.sql`). Deploy with `npx wrangler deploy` from this folder. The account's
  free plan has no cron triggers left, so old rows are pruned on about one request in 500.
- Ad hoc questions: `npx wrangler d1 execute ironhorse-stats --remote --command "SELECT ..."`.
