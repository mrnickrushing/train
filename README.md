# Ironhorse Frontier

An original 3D railroad-tycoon game for iPhone and iPad, built in **Unity 6**.
Grow a dusty railhead town in the Sundown Territory into a Golden Age rail empire. You send
locomotives out to frontier outposts for timber, coal, cattle and gold, turn raw goods into
steel and tools, fill orders on the contract board, and build out your town.

> Status: **playable prototype of the core loop.** Every model, sound and UI element is generated
> from code, so the game runs as soon as you open it with no art assets. The art pipeline is built
> so hand-made models, music and UI art can replace the procedural versions one piece at a time.
> See [docs/GAME_DESIGN.md](docs/GAME_DESIGN.md).

## What's in the box

| Area | What you get |
|---|---|
| **World** | Procedural valley (prairie to the north, desert to the south, red-rock mountains on the rim), a river and lake, layered sandstone mesas with stone tunnel portals, pines, cottonwoods, saguaros, sagebrush, rocks, telegraph lines, windmills with spinning wheels, drifting clouds |
| **Station** | Six-platform depot with clock tower, island platforms with canopies, yard throats merging into the main line, water cranes, coal stage, freight shed, lamps that glow at night |
| **Trains** | 8 locomotive types: a saddle-tank switcher, 4-4-0, 2-6-0, 4-6-0, 2-8-2, an art-deco streamlined 4-6-4 and two streamlined diesels. Spoked drivers spin and side rods animate; smoke scales with speed; trains leave through the east tunnel and return through the west. 10 wagon types show visible loads: log stacks, ore heaps, cattle |
| **Town** | 22 building types on 36 lots: cabins to a grand hotel, a sawmill with a spinning blade, a smelter with a tall stack, a windmill grist mill, refinery, water tower, saloon, schoolhouse, bank, clock tower, gardens, fountain. Scaffolding and build-up animation, chimney smoke, production animations |
| **Systems** | Dispatch, cargo classes, warehouse limits, production chains, rent, civic bonuses, contracts, a goal chain, XP/levels with unlocks, land purchase, locomotive and building upgrades, rush timers with gold nuggets, offline progress, autosave |
| **Graphics** | URP renderer with bloom, ambient occlusion, warm color grading, vignette and tilt-shift depth of field (built-in renderer kept as a fallback); a high map-like camera; a freight yard with parked wagon strings and gantry cranes; a roundhouse with a working turntable; townsfolk and horse-drawn wagons; drop-in slots for real 3D models (see [docs/ART_PIPELINE.md](docs/ART_PIPELINE.md) and [docs/ART_SHOPPING_LIST.md](docs/ART_SHOPPING_LIST.md)) |
| **Atmosphere** | Day/night cycle with golden hour, stars, glowing windows and a sky-reflection probe; soft shadows; animated water; synthesized audio (chuffs, whistles, coins, birds, crickets) and a plucked-guitar music loop |
| **Depth** | Crew-run factories with conveyor queues (buy slots and hire hands), 6 multi-stage territory projects with permanent bonuses, passenger service to 3 towns, the Foreman's endless task sets, workshop parts for overhauls, and blueprints to assemble top-tier locomotives |
| **Monetization** | Coal & Water fuel, gold-nugget packs, starter pack, weekly featured bundles, a permanent fuel-tank upgrade, a 30-tier Rail Season Pass, rewarded ads, and RevenueCat-ready purchases. See [docs/MONETIZATION.md](docs/MONETIZATION.md) |
| **Platforms** | iPhone and iPad: Game Center and an iCloud save (`Strongbox`). Android: Google Play Games (Play Games Services project 679440972330) for sign-in, the same achievements and leaderboards, and a Play Games saved game in iCloud's place (`Game/Platform/Signalbox.cs`, `Plugins/Android/SignalboxBridge.java`) |
| **UI** | Full-screen sheets with big condensed titles, chunky 3D buttons, ribbon banners, job-card grids with notepad delivery slips, "Rewards" rows, a locomotive depot card grid, offer seals, a foreman with a speech bubble; wood-and-brass frontier palette; safe-area aware for notched iPhones |

## Opening the project (Windows or Mac)

1. Install **Unity Hub**, then **Unity 6 (6000.0 LTS)** with the **iOS Build Support** module.
   (iOS Build Support works on Windows: you can export the Xcode project there, you just can't
   compile it without a Mac. That's what Codemagic is for.)
2. In Unity Hub choose **Add → Add project from disk** and pick this folder.
   If Hub asks to change the editor version, any 6000.0.x works.
3. On first open, the `Ironhorse → Set Up Project` step runs automatically. It creates
   `Assets/Scenes/Main.unity`, adds it to Build Settings, sets iOS player settings, configures
   **URP graphics** (`Assets/Settings/IronhorseURP.asset`) and generates a placeholder app icon.
   If the graphics look flat (no bloom or soft shadows), run **Ironhorse → Set Up URP Graphics** once.
4. Open `Assets/Scenes/Main.unity` and press **Play**. The whole world builds itself.

Controls in the editor: left-drag to pan, right-drag to rotate, scroll to zoom, click to select.
On a phone: drag, pinch, two-finger twist, tap.

Developer tools (debug builds only) are under **••• → Developer tools**: coins, resources, levels,
and skipping time.

## Building for iPhone with Codemagic

`codemagic.yaml` has two workflows. Both read an App Store Connect API key (Admin role) from a
Codemagic variable group `ios_credentials` (`APP_STORE_CONNECT_PRIVATE_KEY` = the `.p8` contents,
`APP_STORE_CONNECT_KEY_IDENTIFIER`, `APP_STORE_CONNECT_ISSUER_ID`). Xcode signs automatically with
it (bundle id `com.rushingtech.ironhorsefrontier`) and Codemagic uploads to **TestFlight**.

- **`ios-testflight`** (works with Unity Personal): export the Xcode project here, then build it on
  Codemagic.
  1. Once: `unity install-modules --editor-version 6000.0.85f1 -m ios --cm --accept-eula -y`.
  2. `Tools/ios-export.sh` exports from the running Editor (using your local Unity license) and
     uploads `ios-xcode.zip` to the `ios-latest` GitHub release.
  3. Start `ios-testflight` in Codemagic (app **train**).
- **`ios-unity`** runs Unity on the Mac itself. It needs a variable group `unity_credentials` with
  `UNITY_EMAIL`, `UNITY_PASSWORD` and `UNITY_SERIAL` (Unity Plus/Pro).

The App Store Connect app record must exist (My Apps → + → New App, same bundle id) for the upload;
the signed `.ipa` is kept as a build artifact either way.

## Tests

The simulation (`Assets/Scripts/Core`) is plain C# with no Unity dependency, so it's fully
unit-tested, including a bot that plays the economy to level 5 to catch dead ends:

```bash
dotnet test Tools/CoreTests        # anywhere with the .NET 8 SDK
```

The same tests appear in Unity's **Window → General → Test Runner → EditMode**, and GitHub
Actions runs them on every push.

## Project layout

```
Assets/
  Scripts/Core/      Simulation: content database, balance, state, GameSession (no Unity refs)
  Scripts/Game/
    App/             GameRoot bootstrap, save system, clock, quality, clouds
    World/           Mesh builder, terrain, track, scenery, station, effects, day/night, camera
    Trains/          Locomotive/wagon model factory, train views, ambient excursion train
    Town/            Building model factory (22 styles), town & plot views
    UI/              UI kit, HUD, world markers, all windows
    Audio/           Synthesized SFX + music
  Resources/Shaders/ VertexLit (world), Water, Smoke, Sky
  Editor/            Project setup, iOS build script, placeholder icon
  Tests/EditMode/    NUnit tests for the simulation
Tools/CoreTests/     Runs the same tests with `dotnet test`
docs/                Game design document & roadmap
codemagic.yaml       iOS CI/CD → TestFlight
```

## Originality

Ironhorse Frontier is an original game in the railroad-tycoon genre. Its setting, characters,
locations, content, numbers and visual design are its own.
