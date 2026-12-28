# Ironhorse Frontier: working notes for coding agents

Unity **6000.0.85f1**, URP 17. The project is the repo root. Read `README.md` and `docs/` for the
architecture. The simulation (`Assets/Scripts/Core`) has no Unity dependency; everything visual is
built from code at runtime (`Assets/Scripts/Game`), so `Assets/Scenes/Main.unity` is empty.

## Verify every change in the real Editor

The `unity` CLI drives a running Editor through the **Pipeline** package. That package is a
local dev tool: it is **not** in the committed `Packages/manifest.json`.

```bash
unity pipeline install --project-path .     # once per clone (adds com.unity.pipeline locally)
unity open . --until-ready                  # first open imports for a few minutes
Tools/unity-recompile.sh                    # leave Play mode, refresh, recompile, list errors (exit 1 on errors)
unity command --project-path . test run editor --timeout 600 --result-only   # EditMode tests
Tools/unity-capture.sh out.png 6 'Ironhorse.Game.UIRoot.Instance.OpenDepot("locos"); return 0;'
```

`unity-capture.sh <png> [warmup-seconds] [C# to eval first]` enters Play mode, waits, optionally runs
C# (open a window, move the camera with `CameraRig.Instance.FlyTo(pos, distance)`, set
`DayNightCycle.Instance.Phase`), saves an iPhone-aspect screenshot and prints Console errors.
Look at the screenshot before calling a visual change done.

The simulation tests also run without Unity: `dotnet test Tools/CoreTests` (needs the .NET 8 SDK;
install it with `dotnet-install.sh --channel 8.0` if `dotnet --list-sdks` lacks 8.x).

## iPhone builds (TestFlight)

`Tools/ios-export.sh` exports the Xcode project from the running Editor (iOS Build Support module, local Unity Personal
license) and uploads it as the `ios-latest` GitHub release asset. Then build, sign and upload with **Expo Build (EAS)**:
`npm install` once, then `eas build -p ios --profile production` (project @rushingtechnologies/ironhorse-frontier). The
custom build `.eas/build/ios-unity.yml` downloads the export, renames Unity's app target and scheme to the name EAS
signs (IronhorseFrontier), signs with the project's iOS credentials and uploads to TestFlight itself with altool
(account-wide EAS secrets `ASC_API_KEY_P8` and `ASC_API_ISSUER_ID`). Don't use `--auto-submit` / `eas submit`: the
free EAS Submit queue waits over an hour. A build takes about 4 minutes. `.easignore` keeps the upload to the four EAS files (the Unity project is never sent).
Codemagic (`codemagic.yaml`, workflow `ios-testflight`, variable group `ios_credentials`) is kept as the fallback but
no longer started: it costs money per build minute. See README → "Building for iPhone".

## Before committing

- Keep `com.unity.pipeline` out of `Packages/manifest.json`, and don't commit
  `Packages/packages-lock.json` or `ProjectSettings/Packages/com.unity.pipeline/`.
- Recompile with 0 errors, all EditMode tests passing, Play mode with 0 Console errors.
- Commit `.meta` files with their assets.

## Gotchas

- `GetComponent<T>() ?? AddComponent<T>()` never adds: Unity's missing component is a "fake null".
- Unfocused Editors stop ticking; the capture script turns on auto-tick and Run In Background.
- The Game view must be maximized for full-resolution captures (the script does it), and async
  shader compilation is turned off so captures don't show cyan placeholder shaders.
- After a recompile the Pipeline server is briefly down during the domain reload; the scripts wait
  for `unity status --until-ready`.
- Shaders: sample inside dynamic branches with `SAMPLE_TEXTURE2D_ARRAY_GRAD` and derivatives taken
  outside the branch.
- Labels using the bundled bold faces (`UIKit.Display`, `Heading`) must use `FontStyle.Normal`, or
  Unity synthesizes a smeared extra bold.
- Screen fit: `Core/UiFit` decides the canvas scale (`CanvasFit`, on the game's canvas and the loading screen): the
  phone look on wide screens, and the safe area is never narrower than 1960 canvas units or shorter than 960, so a
  board of up to 1940 x 860 fits iPads, Android tablets and foldables too (before, boards ran off both sides on an
  iPad). Don't make a board bigger than that. `CAP_W=1104 CAP_H=828 Tools/unity-capture.sh ...` captures an iPad
  shape; `Tools/ui-fit-sweep.sh` opens every board at twelve screen shapes and lists text or buttons that fall
  outside the screen (add new boards to its `SCREENS` list).
- Text size: `T`/`T1` on the boards draw small lettering larger than the size you pass (`UIRoot.Legible`), because a canvas unit is only about
  a third of a point on a phone. Give captions room: check a new board at `CAP_W=1794 CAP_H=828` for wrapped or cut text, and prefer fewer,
  larger cards (the Depot's are 520 wide) to more small ones.
- Lines at the top of the screen: `Toast` answers a tap and shows at once in place of the one before; `News` (a telegram, a windfall, `S.Notify`) waits
  until no window is open and takes its turn. Never draw several at once: they used to pile up on launch.
- The project site view (`UIRoot.Haulage.cs`) is not rebuilt on a change: `SiteHead` and `SiteCards` redraw only what changed, by a signature
  (add whatever a card shows to its `sig`), and cards keep their place while it is open.
- How to get something: `GetMore` lists numbered steps (`StepsTo`) with have / need and a button each; the site's info row names the next one
  (`NextStepTo`) and the HUD's next-step button walks the story order (`StoryAdvice`: make, collect, haul). The story works is the first
  card under Build > Industry (`WorksCard`). A new way of making goods must appear in all of these.
- Wagons: picking a destination makes the train up from the depot's spares (`FitWagons`; never another train's wagons). Change (Send a Train, Depot)
  opens the list to choose by hand; on a full train `SwapWagon` trades one of another kind.
- Rating: `UI/UIRoot.Rate.cs` asks after the level-up at levels 6, 12 and 20 (Apple's sheet on iPhone, one small card
  on Android) through the welcome queue; Settings has a Rate button.

## Art

- **AI models** (every locomotive, wagon, building, the station and freight shed):
  `Tools/art/ai_assets.py` holds the original prompts and runs Higgsfield (GPT Image 2.5 concept ->
  Tripo H3.1 3D) then `Tools/blender/import_ai.py` (orient, scale to game size, decimate, pack PBR maps).
  Raw files live in `art-src/` (gitignored). Paid steps skip ids that already have output; review a
  concept image before paying for its 3D model. Check facing **in Unity**, not Blender: Unity reads the exporter's +Y forward as -Z, so
  `import_ai.py` turns every model 180° before export (`turn_fbx.py` fixes older files). Verify with
  a Play-mode capture or by checking that a locomotive's Smoke anchor has positive Z.
  Budgets: locomotives 40k tris / 2K maps, wagons 15k / 1K, buildings 20k / 1K.
  `import` welds the mesh before decimating (otherwise it cracks) and then runs
  `Tools/blender/rebake.py`, which gives the low-poly mesh fresh UVs and bakes colour + normals from
  the full-detail GLB (decimation wrecks the original UVs: patchy colours, white specks). Models get
  one even finish (no per-patch metal maps). `A[id]["hero"]` (the station) gets 40k tris and 2K maps.
  `Tools/blender/trim_base.py` cuts the square dirt slab Tripo puts under buildings so they stand on
  the terrain (run it after re-importing a town building; the station, freight shed, fountain and
  garden keep their bases). `Tools/blender/lod.py` writes `<id>_far.fbx` (same textures) for models
  drawn in bulk: parked yard wagons go through `Vegetation.AddModel` (GPU instanced, near/far).
- **Horses**: `A["horse"]` (animal=True) is imported like a vehicle, then `Tools/blender/horse.py` rigs it
  (four-leg armature, weights from the body plan) and authors a four-beat Walk loop into
  `Resources/Models/Animals/` (Legacy clips, like People). `Life` hitches a team of two to the
  `Props/covered_wagon` model.
- **Townsfolk**: rigged AI characters (Higgsfield Multi-Image to 3D, rigging on) turned into Walk/Idle
  loops by `Tools/blender/townsfolk.py`; check strides with `walk_strip.py`. They snap to whatever is
  underfoot via colliders on layer 2 (`Station.Walkable`).
- **Key art and cinematics**: `Tools/art/ai_media.py` (stills + Seedance clips) then `install`, which
  writes `Assets/StreamingAssets/Videos/*.mp4`, fallback stills in `Resources/UI/Cinematics`, the
  loading art, and VP8 copies in `Library/EditorVideos` because the Linux Editor can't decode H.264.
  `Celebrations` plays them (contract, level up, new locomotive, project, golden age).
- Higgsfield credits are the user's money: check `higgsfield generate cost` first and never retry a
  paid job without checking `higgsfield account transactions` for a charge.

- **UI kit**: `Tools/art/ui_kit.py` draws the shaded UI sprites (glossy buttons with a 3D lip, framed
  window, cards, hero panels, pills, ribbons, round brass-rimmed buttons) into `Resources/UI/Kit`, free.
  `UIKit.Kit(name)` 9-slices them (borders in `UIKit.KitBorder`); `UIKit.Btn` picks the button art from
  the colour (`KitFor`), and `UIKit.Stroke` gives text the thick game-style outline. Destination postcards
  (`ai_media.py postcard`) live in `Resources/UI/Destinations/<id>.jpg`; HUD icons are `nav_*` in Icons.
- **Boards**: the main screens (dispatch, fleet, contracts, build, depot, warehouse) are fixed-layout `ShowBoard`
  windows (`UIRoot.Boards.cs` widgets, `UIRoot.Screens.cs`; one building in `UIRoot.Building.cs`; foreman, territory,
  ledger, settings and land office in `UIRoot.Pages.cs`). The UI renders in linear colour space, so a dim overlay
  needs a high alpha (about 0.9) to look about two-thirds dark; `Tools/art/ui_cutouts.py` (free) cuts the white
  backdrop off the concept renders into `Resources/UI/{Locos,Wagons,Buildings}` for their art. `UIRoot.Coach.cs` is
  the first-launch guide (goals g1-g5, `settings.tutorialDone`): Hank and Clara point at the exact button inside boards
  (widgets marked with `Tag(go, id)`) or at a spot on the map, step by step; `CoachNow` decides the step from the goal and
  the open board.
- **Project sites**: `World/ProjectSites.cs` builds territory projects in the valley from ordered pieces (trestle
  cut-off across the river gorge, Fort Calder telegraph through the southern badlands; `ProjectSites.More.cs`: the Deep
  Shaft by the west mesa, the resupply depot north of the yard, Silver Lake Dam above the lake, the Golden Spike plaza); the share of goods delivered
  decides how many stand, new ones rise when the player is back on the map. `ProjectSites.Blocks` keeps scenery off them.
  Project cards show unfinished projects as a blueprint filled in colour by `ProjectSites.Built`.
- **Daily hooks**: `Core/GameSession.Hooks.cs` (tuning and content in `Core/Hooks.cs`) runs the payday streak (7-day calendar,
  local midnight via `UtcOffsetSeconds`, day 7 pays blueprints), the away summary (`Away`, `CollectAll`), mystery crates
  (rolled at dispatch, opened from a marker on the parked train), express telegrams (a `ContractState` with `express`, triple
  pay, two hours, outside the contract slots), map events (traveler, tumbleweed, gold strike, bandits; none during the
  tutorial) and the Roundhouse album (sets of owned stock give permanent perks through `CivicBonus`). Screens are in
  `UI/UIRoot.Hooks.cs`; launch queues the away card, then payday, then any featured offer (`QueueWelcome`).
- **Decisions at dispatch** (tuning and content in `Core/Hooks.cs`): `RunKind` (level 3, outposts only; `PreviewDispatch`/`Dispatch`
  take one; the "Run it" row on the dispatch board): Scenic (half as long again, +25% load), Express (half the time, a fifth less),
  Risky (`RollTrip`: `RiskyClean` chance of three loads, else `RiskyLoss` of one is taken; `TrainState.run`/`riskyClean`). `ConsistSets`
  (`ConsistFor`, `DispatchPreview.Set`): Unit Train, Cattle and Crates, Mixed Rake; the best one adds to the load. All of it pays in
  goods, not XP. **Rumours**: a gold strike or bandits are created `RumorMin`..`RumorMax` before they start (`startsAt` in the future,
  `Brewing`, `BrewLeft`, `RumorText`; nothing applies until then). **The rush order** (`PostRushOrder` with the daily board, level 5,
  `ContractState.rush`, `RushOrder`): one a day outside the slots, double pay and nuggets, gone at local midnight (`TickRush`).
- **Standing** (`Core/GameSession.Standing.cs`, content `Standing` in `Core/Hooks.cs`): the **Six O'Clock Special** (level 4:
  `SpecialToday`, the unlocked outposts take turns by the local day; 18:00-20:00 local a load from it is ×`SpecialLoad`,
  `DispatchPreview.Special`; tag on the destination card), the **empire score** (`EmpireScore`, kept in `empireBest` so a new
  territory never lowers it; `Standing.Titles`, `EmpireTitle`, on the Railroad Ledger) and **feats** (`Standing.Feats`, counted in
  `Stats`, `ClaimFeat` pays nuggets once; board from the Ledger's Feats button). In-game only: no Game Center or Play Games
  entries. Reminders also cover the peddler leaving, a rumour coming true and the Special starting. Also there (rows at the top
  of the Feats board): the **Empire Ledger** (`ClaimLedger`: a page every `LedgerEvery` score, for ever), **Blackwell's freight
  race** (level 6: `RaceScore` loads unloaded this week against `RivalScore`, which climbs to `RaceTarget`; `TurnRace` with the
  weekly board, `ClaimRace`) and the **Founders' Day pledge** (Saturdays, level 5: `MakePledge` stakes coins on three orders by
  midnight, `TickPledge` pays double or keeps it). The **wagon works** (`UpgradeWagons`, `WagonCapacity`, `State.wagonWorks`):
  three steps of +15% for every wagon of a kind, bought on the depot's wagon cards. Album sets six and seven are added in
  `Hooks`' static constructor.
- **Frontier systems**: `Core/GameSession.Frontier.cs` (content and tuning in `Core/Frontier.cs`) adds the dispatcher's board
  (4 daily jobs, daily and weekly chests; the Tasks tab of the Daily board), engineers (level 4; shards from chests, crates and the
  peddler; one per locomotive; perks feed `PreviewDispatch`, `TripSeconds`, `FuelCost`, `FareFor`), the traveling peddler (level 5),
  Full Steam combos (trains sent within 60 s haul up to 25% more; bonuses pay goods, not XP), curios (one per destination, rolled at dispatch, shown in
  `World/Museum.cs` west of Main Street) and new-territory charters (after the Golden Spike: the town restarts, stock and
  collections stay, `GameRoot.Reload` rebuilds the world). Screens: `UI/UIRoot.Frontier.cs`.
- **Platforms**: `Core/GameSession.Platforms.cs` (tuning in `Balance.Platform*`): a new railroad has 3 platforms, one locomotive
  each; platforms 4-6 cost coins plus factory goods and a track-crew timer (rushable). Old saves keep a platform for every
  engine. A bought locomotive that finds the station full gets a platform laid for it. `SellLocomotive` frees a platform
  (half price + a quarter of overhauls; wagons to the depot). The tracks and the work site are `World/Platforms.cs`.
- **Haulage and the map** (`Core/Haulage.cs`, `Core/GameSession.Haulage.cs`, `Game/Haulage/`): territory projects are supplied by
  haulers (wagons, mule train, trucks, river boats) that travel real roads (`HaulRoutes`, painted into the terrain by `HaulWorld`
  through the `_RoadMask`) or the river; `SiteRoute.RoadMeters/WaterMeters` must match the drawn route lengths. Each project has
  a map pin (character face, NEW until its story is heard; `UIRoot.Haulage.cs`), a site view (stage card, character, hauler strip,
  Get More Resources). Destinations are real places too (`World/DestinationSites.cs`): rail spurs off the main line and the scenic
  loop, a depot and a building cluster each (centrepiece art `Models/Buildings/dest_<id>` when present), cloud over locked ones;
  away trains run the spurs (`ExcursionTrain` in `TrainView.cs`). Eagle Lake (north) holds the lighthouse and lodge; later
  storyline landmarks (winery, mission, opera, capitol) use `ProjectSites.Landmarks` and finished art `<id>_done`.
  `GroundTint` paints hillside colour patches and forest-floor shade under the instanced trees. Target look/feel: the user's
  Transport Tycoon Empire 2 recordings (own art and names only).
- **Motor Age (Act II, 1.1)**: `docs/CHAPTER_2.md` is the plan. `Core/GameSession.Trucks.cs` (content and tuning in `Core/Motor.cs`):
  the Motor Garage (level 12, `garage`, bays = 1 + level) gives a free Dart Runabout when it finishes; the local delivery board
  (4 orders, one good each for a valley customer) is filled by truck: goods leave at once, pay comes when the truck is back.
  Trucks burn no fuel. World: `Game/Motor/TruckView.cs` (bays on the garage apron and inside the doors, out of town to the north),
  `TruckFactory.cs` (procedural until `Models/Trucks/<id>` exists). Board: `UI/UIRoot.Garage.cs`.
- **Balance simulator**: `Tools/BalanceSim` runs a bot that plays the game logic for a month of five short daily sessions
  and prints level, coins, nuggets and blueprints (and where each came from). `dotnet run --project Tools/BalanceSim/current
  -c Release -- 30 3` (days, seeds); `baseline` runs the same bot on the logic from before the daily hooks (extract it first,
  see `baseline/Baseline.csproj`). Rerun it after changing rewards. The bot is a very engaged player: compare runs, don't
  read the numbers as typical. Add `-p:DefineConstants="HOOKS%3BPLATFORMS%3BHAULAGE%3BWAVES"` for a bot that also uses run kinds, the ledger,
  feats, the race, the pledge and the wagon works. One seed swings by several levels: run 10 seeds and compare medians
  (2026-12-25, day 30: level 32.5 before the three waves, 29.5 ignoring them, 30.5 using them).
- **UI pictures** keep their own shape (`ArtImport`: no power-of-two scaling, ASTC 6x6 on Android too); scaling them squashed every one. The
  cut-outs also open the backdrop seen through cab windows and trusses (`ui_cutouts.py`; white or bare-metal subjects are listed in `WHITE`).
- **Snow on built scenery**: `Materials.SnowRock` / `SnowField` (`_Snow` in `VertexLit.shader`) for mesas, crops and camps.
- **Audio**: recorded music, day/night ambience beds and effects (Higgsfield Sonilo, Mirelo, Seed Audio; raw takes in
  `art-src/audio`) are trimmed, levelled and looped by `Tools/art/audio.py` (free, ffmpeg) into `Resources/Audio/*.ogg`.
  `AudioManager` loads them and falls back to its synthesized sounds for any that are missing. Seed Audio's quoted
  cost is 0.1 but it charges about 1 credit a take: check `higgsfield account transactions`.
- `Tools/art/pack_textures.py` rebuilds `Assets/Resources/Textures/*.png` from CC0 ambientCG
  materials; `Assets/Editor/ArtImport.cs` imports them as Texture2DArrays. Layer order must match
  `SurfaceKind` (`Materials.cs`) and the terrain layer list in `Terrain.shader` / `Terrain.cs`.
- `MeshBuilder` picks a surface detail layer from the palette color (`Surfaces.Classify`); set
  `mb.Surf` to override it.
- Drop-in 3D models: `docs/ART_PIPELINE.md`. Fonts are Barlow (OFL) in `Assets/Resources/Fonts`.

## Christmas event (December 1-26)

`Core/Christmas.cs` (content, tuning, reward tables) and `Core/GameSession.Christmas.cs`. The player's local date decides
everything (`LocalDate`, from `UtcOffsetSeconds`): `ChristmasSeason` (Dec 1-26) drives the look, `ChristmasActive`
(season, level 2, past the tutorial) the gameplay, `ChristmasOpen` keeps the board open until the 31st while rewards wait.
State is `State.christmas`, reset when a new year's season starts (`RollChristmas`). Candy canes come from every
`AddPassXp` (trains, contracts, goods, building), daily jobs, wishes and presents. The 25-tier Christmas Pass has a
free track (five Evergreen blueprints = the full set) and a premium track for 600 nuggets (`Christmas.PremiumNuggets`) (the Evergreen Express itself
at tier 12; a full blueprint set if every platform is taken). Spending canes in the Market never lowers the tier. Real money: `ironhorse.xmas_pass` ($4.99, the premium track, consumable so it sells again next year) and
cane packs `ironhorse.canes_150` / `canes_550` ($0.99 / $2.99), all in `Catalog.Products`. Also:
the advent calendar (missed doors for 10 nuggets or an advert, `AdReward.Advent`), three townsfolk wishes paid in
goods, and `MapEventKind.Present` gifts in town. The Evergreen is `Seasonal`: never in crates, hidden in the depot outside
the event unless owned or part-built. UI: `UI/UIRoot.Christmas.cs` (HUD tile beside the bottom bar, board, welcome card
the first thing queued on **every launch** for the whole event: days left, what the event is, and the three things for sale (premium pass, both cane packs) with their price buttons; `GiftCard` for advent doors, wishes and presents). `LoadingScreen` swaps to `UI/LoadingArtChristmas` (the Christmas key art, installed by `ai_media.py install`) with a days-left banner and Christmas tips, by the phone's date (`Christmas.InSeason`). The Send a Train board wears the season too (`XmasDress`: holly-green panel, `FairyLights`, `BoardSnow`; `XmasSnowCap` on the postcards; `DispatchCanes` on each card and in the summary). World: `World/ChristmasWorld.cs` (snow via the
global `_SnowCover`, snowfall around the camera, the town tree at `TreeSpot` with fairy lights placed on its foliage by
raycast, string lights on the eaves of every building model in `ModelRegistry.LiveBuildings`, and Santa's sleigh
(`Props/sleigh`) crossing the view every night: `SleighMarker` lets it be caught once a day, `CatchSleigh`). `_SnowCover` is read by `Terrain.shader` and by `Shaders/ArtLit.shader`, which `ModelRegistry.Material` gives
buildings, props and trees (URP Lit's lighting plus snow on faces open to the sky; `SnowFor` sets how much per category);
locomotives, wagons and people stay on URP Lit. Music: `Resources/Audio/music_christmas.ogg` replaces `music` during the season.

## What was earned is paid when its board turns over

`SettlingTests` holds these rules. A Rail Pass season that ends pays its reached, untapped tiers (`RollSeason`, on the server's time: it waits
while `AwaitingServerTime`); the daily and weekly jobs and chests pay at midnight and Monday (`SettleBoards`); each tells the player through
`_news` at the first tick. The order and truck boards refill one per interval that passed, also while away. A clock that steps back is
handled in `RepairClock`: **any new saved time (`...At`, `...Until`, `expiresAt`) must be added there**, or it stands still or lasts for weeks.
**Payday** goes by `StoryNow` (`PayDay`); days claimed ahead while offline are waited out (`SettlePaydays`). A railroad taken from the cloud
brings what was paid for on the replaced one (`CarryPurchases`, `State.paid`). A new-territory charter keeps the story, springs, hired crew, fuel and everything bought. Purchase markers use `StoryNow`.

## Story seasons (always on)

`Core/Stories.cs` (content, tuning) and `Core/GameSession.Stories.cs`; state in `State.story`. Four seasons (The Long White, The Grand
Exposition, High Water, The Bone Rush) take turns, 14 days each, turning over at midnight UTC for everyone at once. A season brings its own raw material (rides
home on every train), three goods made in its **works** building, ten **chapters** told by its two
characters (`Stories.OpensOnDay`: days 0, 1, 2.5 ... 12; two or three deliveries each, so two short sessions a day reach the last one; each of
the five places is used twice, five chapters apart, and the second waits for the first), medallions with a shop, a 20-tier pass (premium track for nuggets, no real money) and a **leaderboard that starts from zero
every 3 days** (`Stories.Rounds`, `SettleStoryRound`; prizes each round). A chapter
is a `ProjectDef` with `Season` set, so haulers, stages and pins are the haulage code's; one stage per chapter offers a choice (`Alt`,
`ChooseStage`). **Economy**: every season's works starts at level 1
with a durability of 4 batches. The Upgrades board (`OpenWorksUpgrades`, `Stories.Upgrade`) raises durability, repair time and each product's batch
(`WorksProduct.Batch`: 50, 60, 70...) for coins, raw material and fitting time (`UpgradeWorks`, two crews, then `ClaimWorksUpgrade`); the works
level is 1 + all upgrades. A chapter order is one batch at the upgrades the story has got to (`one(product, upgrades)` in `Stories.Season`), so
the third order of a season is the first that needs an upgrade; a smaller batch means a second run.
Works coin prices grow with the player's level at the start of the season (`StoryState.level`, `UpgradeCoins`), since a town's income does.
**Paying must help, not skip the season** (user's rule): `PAY=nuggets/wrenches/premium` makes the bot a buyer. At `Balance.RushCost`'s rate $5 of
nuggets a season speeds up part of it and hurrying everything takes about $20 on top of what play earns; check this after any price change.
Measure changes with the balance bot: `BOT=casual dotnet run --project Tools/BalanceSim/current -c Release "-p:BotExtra=STORY%3BWAVES" -- 29 4`
(and without BOT for the busy player): every chapter should be finished before the next opens, the busy one not past the pass before day 9.
Season goods live outside the warehouse limit and leftovers are sold for coins when the season turns.
UI: `UIRoot.Story.cs` (HUD banner, season board, news pages, Contracts > Story), `UIRoot.Works.cs`, `StoryScene.cs` (dialogue over the
live map) with the lines in `StorySeasonLines.cs`. Links: `ironhorse://story[/pass|shop|rank]`. World: `ProjectSites.Stories.cs` (five
spots used in turn, set pieces per season, centrepiece `event_<season>`), `StoryWorks.cs` (`works_<season>`). `Stories.SiteMeters` must
equal the lengths of the roads `story0`..`story4` in `HaulRoutes`. Art: `Tools/art/ai_story.py` (paid; skips what exists).
**Leaderboard across players** (`Core/Race.cs`, `Platform/RaceWire.cs`, server in `Tools/ridership`): boards of 30, made-up names from
`RaceNames`, Settings switch `onlineRace`; lines run by the game (marked Game) fill a board up to nine. A finished round waits in
`State.raceDue` for its place. **Clock**: `StoryNow` is the server's time (`ServerTime`, asked at launch, on return and when the phone's
clock jumps; `AwaitingServerTime` holds the calendar meanwhile) and never earlier than `State.serverSeen`. A season that comes back
resumes from `State.storyPast`, so nothing is collected twice. Offline it goes by the phone. The wire is off in the Editor.
To look at another season in Play mode: `GameRoot.Instance.Clock.Offset += 14 * 86400`.

## Rendering extras

- **Masks**: `Models/*/<id>_mask.jpg` (R baked occlusion, G gloss against the model's average), read by `ArtLit.shader`, which also adds
  noise weathering to scenery. `python3 Tools/art/ai_assets.py mask <ids>` bakes them for existing models (free); imports do it themselves.
- **Sky**: `Textures/sky_clouds.png` is cut by `Tools/art/sky.py` from a CC0 Poly Haven HDRI and laid over the day/night gradient.
- **Shadows**: `QualitySetup.FitShadows` follows the camera distance (not in the Editor, so it never dirties the pipeline asset).

## Android (Google Play)

`Tools/android-build.sh` builds the signed App Bundle (`android/ironhorse.aab`) with Unity in **batch mode** from a second
worktree (`git worktree add ../train-android`; the project must not be open in an Editor), so the main Editor stays on iOS.
Batch mode matters: the AdMob plugin runs the dependency resolver before every Android build and it asks with a dialog.
The upload key lives outside the repo in `~/.android-keys/ironhorse-upload.{jks,properties}`; `BuildScript.BuildAndroid`
reads it from the environment and clears it from ProjectSettings afterwards. Version code = commit count.
`ProjectSetup.ApplyAndroidSettings`: same package as the iOS bundle id, IL2CPP ARM64, API 24-36, Activity entry, adaptive
icon from the key art. The game data ships as an install-time asset pack (`splitApplicationBinary`): Play allows only
200 MB for the base module (now ~38 MB compressed; the pack ~210 MB). `Assets/Plugins/Android/AndroidManifest.xml` adds the `ironhorse://` link and POST_NOTIFICATIONS and
removes AdMob's advertising-ID permissions (non-personalised adverts only; Play's Advertising ID answer is "No").
Android branches: RevenueCat `goog_` key, AdMob Android units, `Reminders` (channel + permission), `Haptics`
(performHapticFeedback), back button (`UIRoot.Back`: top popup's Close, else the window), Apple-only rows hidden.

**Google Play Games** (2026-12-15) stands in for Game Center and iCloud on Android. Play Games Services project
**679440972330** (Saved Games on; Android credential for the Play app-signing key, so only Play-installed builds sign
in; until the project is published only testers can). `Plugins/Android/SignalboxBridge.java` + `Game/Platform/Signalbox.cs`
(GameObject `PlayGamesSignalbox`: "Roundhouse" is already a world object): Play signs a returning player in at launch,
Settings has Sign in / Achievements / Leaderboards, the season board opens Play's screen. Project id string in
`Plugins/Android/IronhorsePlayGames.androidlib`; `play-services-games-v2:22.1.0` from
`Editor/IronhorsePlayGamesDependencies.xml`, also written by hand into `mainTemplate.gradle`'s resolver block. Ids:
`GameCenterContent.PlayIds` = `store/play/games.json` (a test keeps them equal; Play icons still missing). Boards and
achievements go out through `GameCenter` (one request each at a time, 30 s expiry, confirmed achievements remembered per
Play player). The save: `Strongbox` keeps its rules, the crate lives in the saved game `railroad`. It is read after
launch, so on Android it is never taken by itself: a crate with a stamp this device doesn't know is offered (always
after a reinstall or with another Google account); a stamp becomes known only when Play confirms the write; a write goes
only over the copy it was decided over (else the newer one is offered) and never over one it can't open. Not yet tested
on a device.

## Play statistics (Ridership)

Anonymous play statistics go to the Cloudflare Worker `ironhorse-stats` (D1 `ironhorse-stats`): sessions, play time,
levels, guide goals, purchases, adverts, charters. Rules and queue in `Core/Ridership.cs`, sending in
`Game/Platform/Ridership.cs`, Settings switch "Share play statistics" (`settings.shareStats`), wiped by "Delete
account and data". `python3 Tools/ridership/report.py` answers "how many are playing"; see `Tools/ridership/README.md`.
New events: add the name to `EVENT_NAMES` in `Tools/ridership/worker.js` (and redeploy) or the server drops them.

## Updates (from 2.0)

At launch and on return the game asks the stats worker (`/v1/version`) which version its store has (`UI/UIRoot.Update.cs`, rules in
`Core/AppUpdate.cs`, off in the Editor: call `UIRoot.Instance.StoreHas("9.0", "")` to see the page). A newer one is offered with a Later button, at
most once a day; below `REQUIRED_` the page stays until the game is updated. No or an unreadable answer: the game plays. The versions are
in `Tools/ridership/wrangler.toml`: about a day after a release is live, raise `LATEST_IOS` / `LATEST_ANDROID` and deploy the worker.
Leave `REQUIRED_` empty unless a version harms players. Copies older than 2.0 don't ask.

## Deep links

`ironhorse://christmas[/advent|wishes|market]` and `ironhorse://shop` (`UI/UIRoot.Links.cs`, scheme registered in
`ProjectSetup`). The App Store in-app event's deep link is `ironhorse://christmas`. Links wait in the welcome queue.

## Purchases that arrive late or twice

`BeginPurchase` saves a marker before the store's sheet opens; `GrantPurchase(product, id, marker)` (the store's answer) and `ReconcilePurchases`
(RevenueCat's customer info) both deliver against it. RevenueCat's list and the store name the same payment by **different ids**: the list's id is
the one recorded, the store's only when the list lags behind, and a marker also counts what it was given (`settled`) so neither path repeats the other.
A pass already unlocked, or a Christmas purchase after the 26th, pays nuggets instead (`PaidGrant`); `CanBuy` is asked before the sheet opens.

## Rewarded adverts

`Game/Monetization/AdService.cs` (`IAds`, `Ads.Watch`) with `AdMobAds.cs` on the phone (Google AdMob through
`com.google.ads.mobile`, added to the Xcode project as a Swift package by the dependency manager) and the simulated
advert in the Editor. Rewarded only, never shown unasked; requests are non-personalised (`npa`). The rules and daily
limits are `GameSession.RewardAd` / `Balance.AdDailyLimit`. The App ID is in
`Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`; development and TestFlight builds use Google's test unit
(`Plugins/iOS/IronhorseEnv.mm`), App Store builds `AdMobAds.LiveUnit`. The Watch buttons are always drawn
(`IAds.Available`); `IAds.Loaded` says whether an advert can play this moment.

## Wear and wrenches

`Core/GameSession.Wear.cs`, `Game/UI/UIRoot.Wear.cs`. Every engine, truck and hauler (wagon, boat, work train) has a
durability rating, 100 when fresh (`Rating`; stored as `wear` 0..1). From player level 4 (`Balance.WearFromLevel`) a
trip takes 25 of it, less with each durability upgrade (`durability` 0..6: 25, 21, 18, 15, 13, 11, 9; `Balance.WearTripCost`), which
costs coins and **axle springs** (`Balance.Springs`: from crates, levels, the story pass and shop, or nuggets). Without a trip's worth left
it can't be sent (`WornOut` in `PreviewDispatch`, `CanSendTruck`, `CantHaul`) until it is repaired or has rested. **A wrench never repairs
everything**: it gives a vehicle back 25 (`Balance.WrenchPoints`) and a story works one batch. Time mends a vehicle from 0 to 100 in 12 hours
(`Balance.WearMendSeconds`, read through `WearOf`). `ConditionRow` is the block on a card; its Improve button opens the vehicle board
(`OpenVehicle`: repair, capacity, durability). Wrenches (`State.wrenches`, three to start): two per level gained, one per watched advert
(`AdReward.Wrench`, five a day), and the repair shop (`OpenRepairShop`): packs for nuggets and for real money (`Catalog.WrenchPacks`,
`ironhorse.wrenches_50/115/260`, $9.99/$19.99/$39.99). Free ones stop at 30 held (`AddWrenches`); bought and earned ones always arrive.

- **Both sign-ins on iPhone and Android** (one at a time; purchases follow whichever is linked). Apple on Android:
  `AppleAccount` opens Apple's page for the Services ID `com.rushingtech.ironhorsefrontier.signin` with state/nonce
  hashed from a key kept in PlayerPrefs `apple.mailkey`; the stats worker's `/v1/apple-mail` checks the token and holds
  it ten minutes (D1 `apple_mail`, migration `Tools/ridership/migrations/0001_apple_mail.sql`), the browser comes back
  through `ironhorse://apple-mail` (`UIRoot.Links`), and `Ridership.PickUpAppleMail` takes it from
  `/v1/apple-mail/pickup`. Deleting an Android Apple sign-in can't revoke it: the game points to account.apple.com.
  Google on iPhone: `GoogleLink.PhoneClientId` (iOS OAuth client), `Plugins/iOS/IronhorseGoogleDoor.mm`
  (ASWebAuthenticationSession, framework linked by `IosCapabilities`), PKCE code traded in `GoogleLink.PumpDoor`.
  Worker tests: `node --test` in `Tools/ridership`.
- **Sign in with Google (Android, optional)**: `Platform/GoogleLink.cs` + `Plugins/Android/GoogleIdBridge.java`
  (Credential Manager; libraries in `Editor/IronhorseGoogleIdDependencies.xml`). It only ties purchases to the
  Google account (`Store.Identify("google-" + sub)`); nothing goes to a server. `ServerClientId` is the OAuth web
  client of Google Cloud project `rushingtech-ironhorse` (two Android clients there: upload key and Play signing).
  Delete account also signs out of it. The stats worker's `/v1/apple-signout` revokes Sign in with Apple on delete
  once its secrets `SIGNIN_TEAM`, `SIGNIN_KEY`, `SIGNIN_PEM` are set.
