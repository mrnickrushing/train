# January update: store listing + Reels plan

Prepared 2026-12-09 for the first update of 2027. Nothing here is live yet. Everything in "Ships with the update" goes
in with that version's submission (the keyword field and screenshots only change with a new version on the App Store),
so it costs no extra review. Rule from the owner: no extra App Store submissions just for this.

## Why

App Store Connect, Nov 8 - Dec 7: 2,060 impressions, 147 product page views (7%), 23 first downloads (16% of page
views), 2 purchases. Nearly all traffic is App Store search. The page is seen but rarely opened, and the listing gives
search very little to match: the keyword field repeats four words already in the name and subtitle, the five
screenshots are raw HUD captures with no captions, there is no preview video, and the App Store shows **0 ratings**.

## Ships with the update: App Store (en-US)

| Field | Now | January | Why |
|---|---|---|---|
| Name (30) | Ironhorse Frontier: Train Game | *keep* (30) | "train game" is the biggest search term we can own; the brand stays first |
| Subtitle (30) | Wild West railroad tycoon sim | **Railroad Tycoon & Town Builder** (30) | adds "town builder" (a big casual-sim search) and keeps railroad + tycoon; "wild west" moves to keywords |
| Keywords (100 bytes) | train,railroad,tycoon,steam,locomotive,railway,station,western,frontier,builder,simulation,town | **railway,locomotive,steam,station,western,west,wild,cowboy,idle,sim,transport,empire,city,rail,engine** (100) | the old field wasted 35 bytes on words Apple already indexes from the name/subtitle (train, railroad, tycoon, frontier); new terms: wild, west, cowboy, idle (trains keep running while away), transport, empire, city, engine |
| Promotional text (170, no review needed) | Christmas text, ends Dec 26 | see below | |

Never repeat a word across name, subtitle and keywords: Apple indexes each word once.

**Promotional text** (can be changed any time without a review):
- **From Dec 27 until the update:** `Ride the iron horse into 1869. Steam trains, gold mines, a boomtown to build and a race to the golden spike. Relaxing to play a few minutes at a time.` (150)
- **Update week:** lead with the update's headline feature, e.g. `New in January: <feature>. Plus steam trains, gold mines and a frontier town to grow, a few relaxing minutes at a time.` (fill in, keep under 170)

**Description opening** (not indexed on Apple, but it's what the page shows above "more"):

> Run your own Wild West railroad. Send steam trains to mines, ranches and logging camps, haul the goods home and grow
> a two-cabin railhead into a booming frontier town.

The rest of the current description stays; add one line under RUN A REAL RAILROAD:
`• Trains keep running while you're away: come back to full wagons and fresh contracts`.

**In-app event:** if the January update has an event, publish it as an App Store in-app event (it shows in search
results and on the page; deep link like `ironhorse://christmas`).

## Ships with the update: screenshots (both stores)

Eight landscape shots, world only (no HUD), each with a headline band. Apple indexes the caption text, so the words
match searches. Only the first three show in search results; they carry the pitch.

| # | Caption | Scene |
|---|---|---|
| 1 | Run your own Wild West railroad | hero: a long steam train on the Crooked River trestle at golden hour, valley behind |
| 2 | Collect 8 hand-crafted steam locomotives | roundhouse + turntable, three different eras of engine on the stalls |
| 3 | Build a booming frontier town | wide town at a high level: Main Street, station, mills smoking |
| 4 | Haul timber, coal, cattle and gold | a mixed train leaving an outpost (flatcars, hoppers, stock cars) |
| 5 | Turn raw goods into steel and tools | sawmill/smelter with conveyors running, a train unloading beside it |
| 6 | Bridge the gorge, race to the golden spike | territory project site mid-build, haulers on the road |
| 7 | From steam to chrome streamliners | Golden Age streamliner next to a diamond-stack steamer |
| 8 | Lamps glow when the sun goes down | night: lit platforms, headlights in the valley |

Play takes at most 8 phone screenshots; use all 8. The order is the same on both stores.

**How to make them** (Editor open, Play mode, warm up ~45 s so the loading screen is gone; the first render call
after entering Play mode can fail with a NullReference while the camera spins up, so just run it again):

```bash
unity command --project-path . script eval --result-only \
  "$(sed "s/__W__/2868/; s/__H__/1320/; s/__HUD__/false/; s#__OUT__#/abs/raw1.png#" Tools/store-shot.cs)"
python3 Tools/store-caption.py /abs/raw1.png store/shots/1_iphone.png "Run your own Wild West railroad"
```

iPad 13": 2752x2064. Place the camera with `CameraRig.Instance.FlyTo(pos, distance)` and the time of day with
`DayNightCycle.Instance.Phase` (see CLAUDE.md). Render after Dec 26 so the snow is gone (the season follows the
date). Use a save past the Golden Age so shots 3 and 7 show a full town and the streamliners.

**App preview video** (App Store, up to 30 s, plays muted) and a **YouTube video for Play** (unlisted, ads off):
cut from the same footage as Reels 1, 2 and 5 below: trestle crossing, the town growing, night. No voice-over;
captions on screen.

## Ships with the update: Google Play

| Field | Now | January |
|---|---|---|
| Title (30) | Ironhorse Frontier | **Ironhorse Frontier: Train Game** (30), same as the App Store |
| Short description (80) | Run steam trains across the Old West and grow a frontier railroad town. | **Train tycoon: run steam railroads across the Wild West and build a frontier town** (80) |
| Full description | same as App Store | the App Store text, plus a closing paragraph (Play indexes the full description) |

Closing paragraph for Play:

> If you like train games, railroad tycoon sims, idle transport empires or relaxing town builders, Ironhorse
> Frontier brings them together: a steam railway simulator, a city builder and a Wild West story in one.

No emojis, capitals or "best/#1/free" in the Play title (policy). The Play listing can change any time, but it ships
with the update so both stores move together and the numbers compare cleanly.

## Ratings

The App Store shows 0 ratings, which is the biggest drag on page-to-download conversion. The game asks after
the level-ups at levels 6, 12 and 20 (`UI/UIRoot.Rate.cs`). Before the update, run
`python3 Tools/ridership/report.py` (once the stats build is out) and check how many players reach level 6. If most
stop earlier, move the first ask to level 4, right after the first level-up that follows a finished
territory-project stage (a happy moment).

## Reels plan: 4 weeks around the update (@rushingtechnologies)

Three a week (Tue / Thu / Sat), 9:16 vertical, 12-20 s, captions burned in, game sound only, no voice. Framing
rule: wide gameplay, never tight on one train or one character. The game is landscape, so frame the 9:16 crop on the
action (a train crossing the frame) or stack a wide shot over a close detail. Each ends on 1 s of the name and
"Free on iPhone and Android". Link in bio goes to the App Store page.

| Week | Day | Reel | Hook (first second, on screen) |
|---|---|---|---|
| -1 (teaser) | Tue | Night run: one train crossing the valley as lamps come on | "POV: you run a railroad in 1869" |
| | Thu | Town timelapse: two cabins to a boomtown (old save → new save cross-fade) | "Day 1 vs day 60 of my frontier town" |
| | Sat | The update's new feature, 3 quick cuts, "coming next week" | "Something new is coming down the line" |
| 1 (launch) | Tue | Update out: the feature in action + "update now" | "It's here" |
| | Thu | Trestle crossing in real time, ASMR (wheels, steam, river) | "The most satisfying bridge in the territory" |
| | Sat | Consist planning: picking wagons for timber/coal/cattle, then the train leaving full | "Packing the perfect freight train" |
| 2 | Tue | 8 locomotives, one per second, Dusty to the streamliner | "Rate my roundhouse" |
| | Thu | Factory chain: timber → planks → train out | "Where your planks come from" |
| | Sat | Bandits on the line / gold strike map event | "Bandits on the Ironback line" |
| 3 | Tue | Golden spike moment (project finish cinematic) | "We finally finished the railroad" |
| | Thu | Morning in Dry Creek: sunrise, first trains out, chimneys smoking | "Cozy railroad morning" |
| | Sat | Before/after of one locomotive upgrade (speed + wagons) | "Level 1 vs level 10 engine" |

Track it: Instagram insights per Reel (reach, link taps) against App Store page views and first downloads by week
(App Store Connect → Analytics), and new players by day in `Tools/ridership/report.py` once the stats build is out.

## Checklist for the update

1. Dec 27 (no review): swap the promotional text to the evergreen one above.
2. Render 8 + 8 screenshots (iPhone 6.9", iPad 13") and the Play set; record preview footage.
3. Version page: subtitle, keywords, promotional text, description opening, screenshots, preview video.
4. Play: ~~title, short and full description, screenshots~~ done early on 2026-12-13 (`store/play/`, seven shots rendered from a
   balance-simulator save; captions and text fact-checked against the code). The Play video (23 s, five in-game shots with captions, the game's own music, an end card) was rendered on 2026-12-13
   from the same save (`/mnt/storage/playlist/ih/video/`, frames by a per-frame camera recorder in Play mode). It still has to go up
   on YouTube (unlisted, ads off), then `play-publish video com.rushingtech.ironhorsefrontier <url>`.
5. In-app event if the update has one.
6. Reels week -1 starts the week before release.
7. Two weeks after release: compare impressions → page views → downloads with the Nov 8 - Dec 7 numbers above.
