# Garden system: handoff notes

How the Garden scene in ChillLofi works today, for starting a new chat to add features.
Last updated 2026-12-10. Unity 6000.3.22f1, URP (RenderGraph), Windows standalone, Mono scripting backend.

Everything lives in `Assets/_ChillLofi/Garden/`. Nothing here is committed to git yet.

---

## 1. Rules for working on this project

- **Test Unity through the Unity MCP only** (`Unity_RunCommand`, `Unity_GetConsoleLogs`, `Unity_Camera_Capture`). Never use computer use / desktop control.
- **Don't touch or save the RoomEditor scene.** The Garden reuses RoomEditor pieces but has its own scene.
- **Don't change the shared pipeline assets** `Assets/Settings/PC_RPAsset.asset` and `PC_Renderer.asset`. The Garden has its own copies (see section 6).
- **Don't change the sun** (direction, intensity) without asking. An open question: lower and turn it so shadows fall toward the camera? Currently it's nearly vertical (rotation about 67.1, 13.8, 349.4; Hard shadows), so shadows sit behind items.
- **Stop Play Mode before `AssetDatabase.Refresh`.** A recompile in the middle of Play Mode resets non-serialized fields (for example `MaterialPropertyBlock`) and throws NullReferenceExceptions.
- **Never use `Shader.Find` for runtime materials.** It returns null in builds for shaders that no built asset uses. Use `GardenDesigner.UnlitTemplate(transparent)` or a material under `Resources/`.
- **A console error on leaving Play Mode is not ours.** It comes from LocalizeManager ("objects not cleaned up"); ignore it.

### Unity MCP tips
- A `Unity_RunCommand` script is `internal class CommandScript : IRunCommand`. No reflection and no DOTween reference in these scripts.
- After a recompile or Play Mode change the bridge says "Unity not detected". Wait for it:
  `until ls "$USERPROFILE/.unity/mcp/connections" | grep -q 33932; do sleep 3; done`
- Commands sent together run in the same editor frame. To compare "before / after a switch", run the switch, wait (sleep) in a separate step, then capture.
- Static fields don't survive between commands. `EditorApplication.update` callbacks do, so use them for frame-by-frame recording.

---

## 2. Scene and entry point

- **Scene:** `Garden/Scenes/Garden.unity`. It's the only enabled scene in Build Settings; the build output is `F:\UnityProjects\ChillLofi\Builds\GardenLofi.exe`.
- **Scene builder:** menu `ChillLofi/Garden/Create Garden Scene` (`Editor/GardenSceneBuilder.cs`) creates it: isometric camera, warm light, ModulesContainer and `GardenDesigner` (the HUD comes from the UIMan screen). It overwrites the scene file.
- **Camera:** orthographic isometric, Pitch 35, Yaw 45, Distance 30, Zoom 4 (`GardenCamera`).
- **Components added by `GardenDesigner.Awake`:** `GardenPerformance`, `GardenBaker`, and `GardenVisitors` (when `VisitorCount > 0`).
- **Added in `GardenDesigner.Start`:** `GardenAmbience` (section 9), and then the mascot.
- **HUD:** at the end of `GardenDesigner.Start` the designer calls `UIMan.Instance.ShowScreen<UIMainGameplayScreen>(designer)`. UIMan loads the prefab asynchronously the first time. When the garden is destroyed, the designer unbinds the HUD and hides the screen, because UIMan outlives the scene. The Garden scene has no HUD object of its own.

## 3. File map

### Runtime (`Scripts/`)
| File | Role |
|---|---|
| `GardenDesigner.cs` (~2,500 lines) | The core: grid ownership, input (place, move, rotate, remove, area select, tile drag), coins, pot, seeds and plants, watering and harvest, chest, mystery boxes, cheat, guide, splash and outline effects, save and load. Counterpart of RoomEditor's `InteriorDesigner`; reuses Exoa `GhostController` (catalog placing preview only), `ModuleController`, `HDInputs`/`BaseTouchInput`, and `SaveLoad`/`SaveData`. |
| `GardenGrid.cs` | Square grid. A cell is 1 m (`CellSize`); a tile is 0.5 m high; up to `MaxHeight = 3` tiles per cell, plus one thing on top. Cell (x, y) is centred on world (x, *, y). |
| `GardenItem.cs` | Data on every prefab: `Id`, `Kind`, `Comfort`, `RequiredTile`, `LovesNeighbours`, `LightRadius`, `PotWeight`, `Interaction`, `CoinsOnTop`, seed and seed pot fields. Also the runtime state that is saved (cell, level, turns, light on, stage, timers, chest contents, mystery box contents). |
| `GardenPlant.cs` | Growth settings: `StageSeconds` (3 timed stages), `WaterCut`, `WaterCooldown`. Stages: Seeded, Sprouting, Growing, Harvestable. |
| `GardenClock.cs` | UTC time plus a saved offset. Timers store end times, so growth continues while the game is closed; the cheat moves the offset. |
| `GardenCatalog.cs` | Every prefab under `Resources/GardenModules`, looked up by id. |
| `GardenSaveData.cs` | Plain save data inside the project's `SaveData.Garden` (`Assets/_ChillLofi/Scripts/SaveLoad/SaveData.cs`). `CurrentVersion = 2`: older saves are rebuilt with the starter island. |
| `UIMainGameplayScreen.cs` | The UIMan screen that holds the HUD. Prefab `A1UIMan/Resources/Screens/UIMainGameplayScreen` (a full-screen rect with CanvasGroup, `GardenHUD` and this script), made by menu `ChillLofi/Garden/Build Main Gameplay Screen`. `OnShow(designer)` calls `GardenHUD.Bind`; `OnHide` calls `Unbind`. `UIMainGameplayScreen.Current` is the loaded instance. |
| `GardenDefaultSettingSO.cs` | Inspector-tuned garden settings, loaded from `Resources/GardenDefaultSetting.asset`. `OutlineThickness` is the world-space width of the white/red outline shown on dragged, hovered and selected items (coins included); it is re-applied each time an outline turns on, so it can be tuned in Play mode. |
| `GardenHUD.cs` | The HUD, built in code as children of the screen (no canvas of its own; UIMan's overlay canvas, reference 1920x1080 matched by height, scales it, and UIMan dialogs draw above it): stats (comfort, pot coins), tile stack, catalog bar (demo: free to place), selected item card, toasts, guide, controls hint, mystery box button, cheat and Timers buttons. Panels are built on the first `Bind`; later binds only re-subscribe to the designer's events. |
| `UIGardenTimersDialog.cs` | UIMan dialog listing every countdown. Prefab `A1UIMan/Resources/Dialogs/UIGardenTimersDialog`, made by menu `ChillLofi/Garden/Build Timers Dialog`. |
| `GardenThumbnails.cs` | Renders the HUD icons once, with a temporary camera far below the island. |
| `GardenTint.cs` | Recolours "petal" submeshes, so one flower model serves every species. |
| `GardenVisitor.cs` / `GardenVisitors.cs` | Flame fairies that hop between free cells and give a coin when clicked. |
| `Ambience/GardenAmbience.cs` | Ambient birds, bees and butterflies (visual only). See section 9. |
| `Ambience/GardenAnchors.cs` | Names and lookup of the anchors on item prefabs that critters use. |
| `GardenBaker.cs` | The billboard system (section 5). |
| `GardenPerformance.cs` | Frame-rate caps, pipeline swap, cameras and physics turned off, build diagnostics (section 6). |

### Editor (`Editor/`)
| File | Role |
|---|---|
| `FormaGlbImporter.cs` | Scripted importer for `.formaglb` (Forma's binary glTF, renamed so it doesn't clash with other glTF packages). Bakes all nodes into one mesh with one submesh per material, using URP Lit; no textures. |
| `GardenPrefabBuilder.cs` | Menu `ChillLofi/Garden/Build Module Prefabs`. Turns `Models/*.formaglb` into prefabs under `Resources/GardenModules/{Core,Items,Plants,Tiles}` from the `Specs` table and the `Flowers` species list. It also adds the critter anchors (its `Anchors` table) and builds the critter prefabs. It rebuilds prefabs in place, so it's safe to run again. |
| `GardenSceneBuilder.cs` | Creates the scene (see above). |
| `GardenDialogBuilder.cs` | Builds the Timers dialog prefab and the `UIMainGameplayScreen` prefab. |
| `GardenBakerMenu.cs` | Menu toggle `ChillLofi/Garden/Scene View Shows Billboards`. |

### Assets
- `Models/`: about 40 Forma models (`.formaglb`), made with the Forma MCP.
- `Resources/GardenModules/`: the generated prefabs (Core: Coin, GeneratorPot, ItemChest, MysteryBox, SeedPot; Items: 19 decorations; Plants: Seed_, Plant_ and Flower_ for Daisy, Poppy and Bluebell; Tiles: Grass, Sand, Soil, Stone, Water, Wood).
- `Resources/GardenVisitors/Fairy.prefab`.
- `Resources/GardenAmbience/{Bird,Bee,Butterfly}.prefab`: critters made from `Models/{Bird,Bee,Butterfly}_{Body,Wing}.formaglb`.
- `Resources/GardenImpostor.shader`, `GardenImpostorDepth.shader`: billboard shaders.
- `Resources/GardenRenderPipeline.asset`, `GardenRenderer.asset`: the lean Garden pipeline (used in the editor only).
- `Resources/GardenUnlit.mat`, `GardenUnlitTransparent.mat`: templates for runtime Unlit materials.

## 4. Gameplay loop

1. **Coins** appear on free tiles (`CoinInterval` 5 s, at most `MaxCoinsOnBoard` 3). Fairies also give coins when clicked. Coins can be dragged and stacked on flat-topped items (`CoinsOnTop`).
2. **Coins feed the magic pot** (`GeneratorPot`), which pops out a random item, weighted by `PotWeight`, onto the nearest free tile. Every `TileRefillEvery` items it also adds `TileRefillAmount` tiles to the **tile stack**.
   Every other item (all but tiles) is dragged the same way as a coin: it floats over the cell under the pointer just above what is there, tilts with its speed, and is outlined white where it may land and red where it may not; it bounces down on release, or back to where it came from. Only coins stand up over the pot. A selected item is outlined white; the tile under it is not highlighted.
3. **Tiles** from the stack are placed to grow the island. Tiles can be dragged; Ctrl + drag selects an area to move.
4. **Comfort** sums the items' `Comfort`, plus `LovesNeighbours` bonuses, plus 1 for each item on a lit cell. Light sources (`LightRadius`) warm the tint of nearby tiles.
5. **Seeds:** the seed pot makes a seed packet every `Cooldown` seconds. Drag it onto soil to plant. Plants grow through their stages; clicking waters them (cuts the current stage by `WaterCut`, then waits `WaterCooldown`). Harvest when in bloom to get a flower bunch (Produce).
6. **Item chest:** drop items on it to store them.
7. **Mystery boxes:** one arrives every `MysteryBoxInterval` (600 s), up to `MaxBoxesWaiting` 3. Click one to drop it, click again to pop out 3–5 items.
8. **Cheat button:** skips all timers to `CheatLeadSeconds` (5 s) left. **Timers dialog:** lists all countdowns.
9. **Controls:** right or middle drag, or WASD, pans; the wheel zooms; Q/E turn a quarter; F returns to the pot; R rotates; X returns a tile; Del removes; Esc cancels.

## 5. Rendering: per-item billboards (`GardenBaker`)

The view is orthographic, so a picture taken from the camera's exact angle matches the 3D mesh pixel for pixel. Every resting item is baked into its own billboard while the camera holds still.

- **Each item gets three textures:** colour, depth and shade. The billboard quad writes the item's real depth for every pixel, so fairies and other items pass in front of and behind it correctly.
- **When an item drops back to 3D:** while it moves (tweens, drags, punches). It's baked again once it has been still for `SettleTime` 0.4 s. Rotating the camera drops everything to 3D, and the new angle is baked when the rotation ends (`BakesPerFrame` 6). A zoom keeps the billboards and re-bakes them at the new resolution.
- **3D meshes are kept, only hidden from the game camera.** In the Scene view you see the 3D meshes unless the menu toggle is on; clicking in the Scene view selects the billboard quad.
- **Shadows:**
  - Bakes render with a 4096 shadow map fitted tightly to each item (`BakeShadowResolution`).
  - Billboards also receive live shadows from items currently in 3D: the impostor shader samples the main light's shadow map and blends toward the baked shade texture, which was rendered with the sun off.
- **Neighbour re-bakes:**
  - When an item moves, neighbours within `NeighbourReach` are marked for re-baking.
  - Neighbours inside the item's shadow footprint (or near an item with a point light) are re-baked **in the same frame**, so a placed item never shows a frame without its shadow.
- **Live 3D quality while items are in 3D:** `UpdateLiveShadows` fits the camera's near/far planes and the shadow distance to a sphere around the garden, with border 0 and resolution 4096. Everything goes back to the original values when every item is baked, and in `OnDisable`.
- **Animation hook:** implement `GardenBaker.IAnimatedBillboard` (`FrameCount`, `FramesPerSecond`, `PoseFrame(i)`, `EndPose()`) on an item. Its frames are baked side by side and played on the billboard. No item uses it yet.
- **Settings:** `Billboards` (off = everything in 3D, for comparing), `MaxTextureSize` 1024, `FitLiveShadows`, `LiveShadowResolution` 4096, `LiveShadowPadding` 3.
- **Measured:** 63/63 items baked, 131 bakes at startup, about 15 MB of textures.

## 6. Performance and builds (`GardenPerformance`)

- **Frame rate:** `ActiveFps` 60 while interacting, `IdleFps` 30 after 8 s idle, `BackgroundFps` 10 when unfocused (builds only). vSync is off.
- **Skipped work:** cameras that render nothing are disabled (UIMan's BGCamera); physics runs queries only (`SimulationMode.Script`, one `SyncTransforms` per frame).
- **Pipeline:**
  - **Editor:** swaps in `Resources/GardenRenderPipeline` (one cascade, no HDR, no depth or opaque texture, Hard shadows only).
  - **Builds:** a runtime copy of the current quality pipeline (PC_RPAsset) with the same lean settings (`LeanCopyOfCurrent`).
  - **Why builds differ:** Unity only builds shader variants for pipelines listed in Quality settings. With the Resources asset swapped in, shaders were missing and the Intel HD 620 hung or showed "device removed" (black window). Don't switch builds back to the Resources asset unless that asset is added to a Quality level.
- **Diagnostic launch flags** (builds; nothing happens without them):
  - `-gardenScreenshot <file.png>`: after 15 s, logs `[Garden] build check: frame, time, pipeline, billboards x/y, bakes` and saves a screenshot.
  - `-gardenNoPipelineSwap`: keeps the project pipeline.
  - `-gardenNoBillboards`: turns the baker off.
  - Example: `GardenLofi.exe -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile run.log -gardenScreenshot C:/tmp/shot.png`
- **Player log:** `%USERPROFILE%\AppData\LocalLow\DefaultCompany\GardenLofi\Player.log`.
- **Test PC:** Intel HD Graphics 620, 4 cores. D3D12 is refused by the device filter for 4 or fewer cores, so it runs on D3D11.
- **Startup (Mono, test PC):**
  - The garden is running about 7–8 s after launch; code loading is about 0.9 s of that.
  - Only the very first launch from a new folder took about 36 s for code loading, most likely Windows Defender scanning the new files.
  - IL2CPP was considered (it would save about 1–2 s) but not done: it needs Visual Studio's C++ tools, and drive C: lacks the 7.45 GB they need.

## 7. How to add things

**A new decoration item**
1. Model it (Forma MCP) and export it to `Garden/Models/<Id>.formaglb`.
2. Add a line to `Specs` in `Editor/GardenPrefabBuilder.cs`, for example `Item("Birdbath", "Bird bath", 2, 0.8f, loves: new[] { "Bush" })`. Set light, required tile, interaction and so on as needed.
3. Run `ChillLofi/Garden/Build Module Prefabs`. The prefab appears in `Resources/GardenModules/Items`, so `GardenCatalog`, the pot (by `PotWeight`), the catalog bar and the baker pick it up automatically.

**A new flower species:** add a `Species` to `Flowers` (key, name, petal colour, stage seconds, watering cooldown), then rebuild. This creates Seed_, Plant_ and Flower_ prefabs; add the seed id to the seed pot's `Drops`.

**A new item behaviour:**
- Add a `GardenItemKind` or `GardenInteraction` **at the end** of the enum, because prefabs store the number. Handle it in `GardenDesigner`.
- Runtime state that must persist goes on `GardenItem` **and** `GardenCellSave`, copied in the designer's save and load code.
- If the starter layout changes, bump `GardenSaveData.CurrentVersion`.

**Anything that moves:** let it drop to 3D while it moves (the baker detects moving transforms), or implement `IAnimatedBillboard` for looping animation that should stay baked.

**Runtime materials:** `new Material(UnlitTemplate(false/true))`, never `Shader.Find`.

**HUD changes:** add panels in `GardenHUD.Build()` (parent them to `root`, the screen). New UIMan dialogs go in `A1UIMan/Resources/Dialogs`, built from code like `GardenDialogBuilder`; dialogs draw above the gameplay screen automatically.

## 8. Open items and ideas

- The sun question in section 1 is unanswered.
- Nothing is committed to git.
- Ideas for weak PCs (not done; measure first):
  - Pick a low preset at startup on integrated GPUs: 1024–2048 shadows, render scale 0.75, no MSAA, 30 fps.
  - Turn off live shadows on billboards on low settings.
  - If turning always snaps to 90°, pre-bake all four angles (about 60 MB) so turning never falls back to 3D.
  - Smaller same-frame bake budget on low settings.
  - Remove unused packages (Exoa HomeDesigner, Mirror, …) to cut load time.
  - Fewer real-time point lights for lanterns.
  - Split frequently-updating HUD text onto its own canvas.

## 9. Ambient critters (`GardenAmbience`)

Birds, bees and butterflies that make the island feel alive. They are visual only: no gameplay, no saving, no clicks.

### Anchors on item prefabs
These are empty child GameObjects that tell critters where to go. `GardenPrefabBuilder` adds them from its `Anchors` table.

| Anchor | Used by | On |
|---|---|---|
| `Anchor_BirdLanding` | A bird perches here | The pine's tip, the round tree, lanterns, the scarecrow's arms, the fence, the bench's backrest, rock, stump, crate, bucket, sundial, weathervane, tent, mushrooms, the beehive's roof |
| `Anchor_Flower` | Bees and butterflies visit here | Plants (only under the Growing and Harvestable stage models, so young plants are skipped), cut flower bunches, the lavender pot, the berry bush, the cactus pot |
| `Anchor_BeeHome` | Bees live here | The beehive's front, at 40% of its height |

- **Placement:** each anchor is placed on the model's real surface. The builder casts a ray down onto the mesh, or for `Front` anchors in from the front, at a spot given as a fraction of the model's bounds.
- **Adding one:** add a line to `Anchors` and rebuild. You can also add a child named like this to any prefab by hand, but a rebuild overwrites builder-owned prefabs.
- **Skipped anchors:** inactive ones (an anchor under a hidden plant stage) and anchors whose item is selected or being moved are skipped.

### Behaviour
- **Birds** (at most 2, one every 12–35 s):
  - **Arrival:** a bird flies in on a curve from off the island and lands on a free perch. 30% of birds land on a free grass cell instead.
  - **While perched:** it pecks, turns with a little hop, looks around and ruffles its wings.
  - **Leaving:** after 15–45 s it flies off. It leaves early when:
    - the player drags within 1.6 cells;
    - the mascot walks within about 0.8 cells;
    - its item is picked up or removed;
    - night falls.
- **Bees:**
  - **With a hive:** 2 bees per beehive (at most 4). Each pops out of `Anchor_BeeHome`, buzzes with a wobble from flower to flower (hovering, or landing 40% of the time), then flies back in and rests 6–15 s.
  - **With no hive:** a wild bee comes for the flowers every 20–45 s and leaves afterwards.
  - **Flower choice:** a bee never revisits the flower it just left.
- **Butterflies** (2 when there are flowers, else 1, one every 8–25 s):
  - **Colour:** each gets a random pastel wing colour, set with a `MaterialPropertyBlock` on the `bf_wing` material.
  - **Movement:** it flutters, bobbing on each flap and meandering, to a different flower. It rests there 4–10 s with its wings slowly opening and closing, or wanders over the island.
  - **Leaving:** it leaves after 45–120 s.
- **Night** (19:00–06:00, same as the mascot): no new critters arrive, birds and butterflies leave, and bees go home.
- **Tuning:** the fields on the `GardenAmbience` component, which `GardenDesigner` adds at runtime. Defaults are set in code: counts, intervals, stay times, scales (bird 1.25, bee and butterfly 2.0), butterfly colours and night hours.
- **Rendering:**
  - Critters sit on the Ignore Raycast layer, so they never block picking.
  - Birds cast shadows; bees and butterflies don't.
  - Billboard bakes skip them (the baker only draws the item it bakes).

