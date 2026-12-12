# Garden mascot: the mage girl

Design for the mage girl who lives in the garden. She is **visual only**: the player does every action, and she reacts, idles and shows the player where things are happening.
One exception, added 2026-12-11 at the user's request: she waters thirsty plants now and then (section 13, *Watering*).
Written 2026-12-11; built the same day (see section 13 for what was built and how it differs). Read `GARDEN_SYSTEM.md` first for the garden itself.

New code goes in `Assets/_ChillLofi/Garden/Scripts/Mascot/`.

---

## 1. Rules

1. **She never changes the game.** No coins, no watering, no harvesting, no moving items. Every gameplay result comes from the player.
2. **She never gets in the way.**
   - Clicks go through her. She has no collider on any layer the designer raycasts against.
   - She steps aside when the player works near her (section 5.1).
   - She fades out when she hides the selected or dragged item (section 9).
3. **She's calm.** Most of the time she does slow, quiet things. Reactions are short, rare and on cooldowns. Players will leave this running beside their work for hours.
4. **She's cheap.** The brain ticks twice a second, there's no NavMesh, there's one skinned mesh, and nothing runs while she holds a pose beyond the Animator.
5. **She isn't a `GardenItem`.** `GardenBaker` only bakes `GardenItem`s, so she always renders live in 3D. Her shadow still lands on billboards, because billboards receive live shadows from 3D objects (`GARDEN_SYSTEM.md`, section 5).

---

## 2. Character

- **Who:** a young apprentice mage who looks after this floating garden. Magic is how she does chores: a wand with a sprout on the tip, a spellbook, a broom that sweeps by itself.
- **Personality (shown only through animation):** gentle, curious, a little clumsy, delighted by small things like a first bloom or a bee.
- **Ties to existing content:**
  - The flame **fairies** (`GardenVisitors`) are her little helpers. She plays with them sometimes.
  - The **magic pot** is "hers": she watches it closely when the player feeds it.
- **Proportions:** chibi, about 2.5–3 heads tall, so she reads clearly at the isometric zoom. Her height is about 1 cell (1 m) including the hat.
- **Silhouette:** a big hat with a flower on it, a short cape and a wand. She must be recognizable as a few pixels from far away.
- **Colours:** one strong accent (for example the hat) that doesn't match any flower, so she never blends into the garden.

### Format: 3D or 2D?
| | **3D rigged model (recommended)** | Spine 2D (spine-unity is already in the project) |
|---|---|---|
| Fits the garden | Same low-poly look, real shadows, correct depth | A flat sprite among 3D items; needs depth and shadow tricks |
| Camera turns (Q/E) | Works automatically | Needs 2–4 facing directions drawn |
| Animation cost | Retargeting on a Humanoid rig, reusable clips | Cheap to animate if the art is 2D anyway |
| Head look-at | Humanoid IK, free | Bone rotation per direction |

**Recommendation:** a 3D low-poly Humanoid rig, so Humanoid animations (including bought or retargeted ones) work and Animator IK handles look-at. Forma models have no rig, so she needs a modeler and rigger, or a base model you customize.

---

## 3. How it fits together

```
GardenEvents (new, static)         ← GardenDesigner, GardenVisitors, timer, clock fire typed events
        │
MascotController (MonoBehaviour)   ← owns everything, ticks the brain at 2 Hz
  ├── MascotBrain                  picks the next activity (scores, cooldowns)
  ├── MascotActivity (base) + kinds  enter / tick / exit; ends by itself or is interrupted
  ├── MascotMotor                  grid path, walk, hop, teleport
  ├── MascotAnimator               clip names → hashes, crossfades, props, VFX via animation events
  ├── MascotLook                   head and eye look-at in OnAnimatorIK
  └── MascotFader                  dithered fade when she hides the player's item
MascotSpot (component on item prefabs)   what she can do at an item, and where she stands
MascotConfig (ScriptableObject)          speeds, cooldowns, weights: tune without code changes
```

### Files
```
Scripts/Mascot/
  GardenEvents.cs        typed events (section 4)
  MascotController.cs
  MascotBrain.cs
  MascotActivity.cs      base class + small activity classes (or one file per activity)
  MascotMotor.cs
  MascotAnimator.cs
  MascotLook.cs
  MascotFader.cs
  MascotSpot.cs
  MascotConfig.cs
Resources/Mascot/MageGirl.prefab, MascotConfig.asset
```

---

## 4. Events she listens to (`GardenEvents`)

Today the garden only has `GardenDesigner.OnPlayerAction(string)` for the guide, plus HUD events. Add one static class with typed events, and fire them from the places listed:

```csharp
public static class GardenEvents
{
    public static event Action<GardenItem> ItemPopped;          // pot or mystery box produced an item
    public static event Action<GardenItem> ItemPlaced;          // player dropped an item or tile on a cell
    public static event Action<GardenItem> ItemRemoved;
    public static event Action<GardenItem> CoinCollected;       // CollectCoin
    public static event Action<GardenItem> CoinFedToPot;
    public static event Action<GardenItem> SeedPlanted;
    public static event Action<GardenItem> PlantWatered;
    public static event Action<GardenItem, int> PlantStageChanged; // (plant, new stage); stage 3 = Harvestable
    public static event Action<GardenItem> PlantHarvested;      // Harvest
    public static event Action<GardenItem> BoxArrived;          // a mystery box appeared
    public static event Action<GardenItem> BoxOpened;           // OpenBox
    public static event Action<GardenItem> VisitorClicked;      // fairy gave a coin
    public static event Action<Vector3> DragStarted;            // world position of what's being dragged
    public static event Action DragEnded;
    public static event Action<GardenItem> ItemToggled;         // lantern on/off, weathervane spin...
    // later: FocusEvents.PhaseChanged from the music spec, weather, time of day

    // one Raise method per event, e.g.
    public static void RaisePopped(GardenItem i) => ItemPopped?.Invoke(i);
}
```

Where to fire them in `GardenDesigner.cs` (line numbers as of today):
- `CollectCoin` (about line 1144) → `CoinCollected`
- `Harvest` (about 2180) → `PlantHarvested`
- `OpenBox` (about 2422) → `BoxOpened`
- the pot spit-out and the box pop → `ItemPopped`
- the drop code (`DropMoving`, `DropGroup`, tile placement) → `ItemPlaced`
- `RemoveSelected` and `RemoveTopTileUnderPointer` → `ItemRemoved`
- the watering click and seed drop → `PlantWatered`, `SeedPlanted`
- the plant timer where `ShowStage` is called with a new stage → `PlantStageChanged`

`GardenVisitors` fires `VisitorClicked`.

**Events must not fire while a save is loading**, or she'll cheer for 60 plants at startup. Add a `GardenEvents.Muted` flag that the load code sets.

---

## 5. Brain: what she does and when

The brain ticks at **2 Hz** (unscaled time). Each tick it checks, from top priority to bottom:

| Priority | Layer | Example | Interrupts lower layers? |
|---|---|---|---|
| 1 | **Make way** | Player is dragging within 2 cells of her → step aside | Yes, always |
| 2 | **Reaction** | Plant harvested nearby → clap | Yes, if its cooldown allows |
| 3 | **Point of interest** | A plant is ready to harvest → walk near it, admire it, glance at the camera | Only idle activities |
| 4 | **Activity at an item** | Sit on the bench and read | No |
| 5 | **Idle** | Stand, breathe, look around | No |

### 5.1 Make way
- **When:** a drag or area selection is within 2 cells of her, or the player drops something on her cell.
- **What:** short hop or walk to the nearest free cell at least 3 cells from the pointer. If none is reachable, teleport.
- **She doesn't occupy cells.** The grid ignores her completely; she's the one who moves out of the way.

### 5.2 Reactions
A reaction is a short one-shot (1–3 s), played on the **upper-body layer** so she can do it while walking.
She first turns her head (and body, if standing) toward the event.

| Event | Reaction | Condition | Cooldown |
|---|---|---|---|
| `ItemPopped` from the pot | Surprised → clap | Pot within 6 cells, or on screen | 20 s |
| `ItemPopped` rare item (low `PotWeight`) | Jump + cheer | Any distance (she teleports closer after) | 0 s |
| `PlantHarvested` | Clap or cheer (random) | On screen | 30 s |
| `PlantStageChanged` → Harvestable | Point at it, then a point of interest (5.3) | On screen | 60 s |
| `SeedPlanted` | Nod and smile | Within 5 cells | 45 s |
| `PlantWatered` | Small wand flick: sparkles over the plant (cosmetic, the player already watered) | Within 5 cells | 30 s |
| `BoxArrived` | Look up at it, curious | — | 60 s |
| `BoxOpened` | Surprised → happy | On screen | 30 s |
| `VisitorClicked` | Wave at the fairy | Within 4 cells | 60 s |
| `ItemPlaced` decoration within 3 cells of her | Look at it, nod | — | 40 s |
| Focus session completed (timer) | Big celebration, wave at the camera | Always | — |
| Player clicks *her* (optional, section 8) | Shy giggle | — | 3 s |

**Overall limit:** at most one reaction every **8 s**, no matter which event. Events during the limit are dropped, not queued. A queue of claps 10 seconds late looks broken.

**"On screen"** means her viewport position and the target's are both inside the camera view. Don't react to things the player can't see together with her.

### 5.3 Points of interest (gentle hints, never actions)
Things that wait for the player:
- harvestable plants
- a seed packet sitting in the seed pot
- a mystery box waiting
- coins on the board that haven't been collected

**What she does:**
1. Walk to a cell next to the thing.
2. Play **Admire** (crouch and look) or **Point** at it.
3. After about 6 s, glance at the camera once.
4. Go back to normal activities. She doesn't stay there nagging.

**Limits:**
- Each point of interest at most once every 3 minutes.
- **None during a focus session** (section 6). Hints are for breaks.
- There's a setting to turn hints off.

### 5.4 Activities at items (`MascotSpot`)
Each decoration prefab can have zero or more `MascotSpot`s:

```csharp
public class MascotSpot : MonoBehaviour   // child of the item prefab; its transform marks where she stands and faces
{
    public string ActivityId;              // "SitRead", "WarmHands", "Nap"...
    public float Weight = 1;               // how often she picks it, compared with others
    public Vector2 Duration = new(30, 90); // seconds
    public SpotTime When = SpotTime.Any;   // Any, Day, Night, Rain...
    public bool OnTop;                     // she stands on the item (rock, stump) instead of next to it
}
```

Add them through `Specs` in `GardenPrefabBuilder`, so rebuilding prefabs keeps them.

| Item | Activity | Notes |
|---|---|---|
| Bench | **SitRead** (book), **SitTea** (mug), **Nap** (night) | Her favourite spot: higher weight |
| Campfire | **WarmHands**, **SitByFire** (evening, night) | |
| Lantern, StoneLantern | **ReadByLight** (night) | Only when the light is on |
| Beehive | **WatchBees** | |
| Scarecrow | **PatScarecrow** | Plays the scarecrow's existing wobble at the same time (visual only, through its `GardenInteraction`) |
| Weathervane, Sundial | **LookUp** / **CheckSundial** | |
| PineTree, RoundTree | **LeanOnTree**, **NapUnderTree** | |
| Mushrooms | **CrouchInspect** | |
| Rock, Stump | **SitOnTop** (`OnTop`) | |
| Tent | **NapInTent** (night): she goes inside and disappears; Zzz particles come out | |
| Water tile | **LookAtWater**, **SkipStone** | Spot added in code for any water cell next to land |
| Tile_Soil with a growing plant | **AdmirePlant** | Generated in code for each plant in Sprouting or Growing |
| Bucket, Crate | **SitOnTop** | |
| Generator pot | **StirPot** (wand) | Only when the pot is idle |
| Any open cell | **PracticeSpell**, **Sweep** (magic broom), **Journal**, **Stretch**, **LookAtSky** | No item needed, so she always has something to do |

### 5.5 How the brain picks an activity
When the current activity ends, collect candidates: every reachable spot plus the free-cell activities. Score each:

```
score = spot.Weight
      × contextMultiplier   (time of day, weather, focus phase; see section 6)
      × noveltyMultiplier   (0.2 if done in the last 5 minutes, 0.6 if in the last 15)
      × distanceMultiplier  (1 / (1 + cells / 8): nearby things are preferred, far ones aren't excluded)
```

Pick **at random, weighted by score**, among the top 5. This gives variety without odd choices.

Between two activities, idle for 4–12 s (section 7, idle variations). That stops her from looking busy all the time.

### 5.6 Interruptions and edge cases
- **The item she's using is removed or moved:** end the activity with a small "Oops" reaction, then pick again.
- **The tile under her is removed or lowered:** teleport to the nearest valid cell (she's a mage; no fall animation needed).
- **Her target becomes unreachable:** teleport if it's more than 12 cells away or the path is blocked; otherwise pick a different activity.
- **The island is empty or tiny:** free-cell activities on the pot's tile.
- **On load:** she appears next to the pot with a teleport-in effect.
- **Camera turn (Q/E):** nothing changes. Look-at targets are world positions.

---

## 6. Context: focus timer, time of day, weather, player activity

| Context | Effect |
|---|---|
| **Focus phase** (timer running) | Calm: longer activities (60–180 s), reading, sitting, quiet gardening. Reactions only for big events (rare item, harvest), with smaller gestures. **No points of interest.** No sound effects from her. |
| **Break** | Livelier: waves at the camera when the break starts, stretches, plays with fairies, makes hints, tea on the bench. |
| **Session completed** | A big celebration once, then a cheerful activity. |
| **Player inactive 10+ minutes** (no input, timer not running) | She gets sleepy: yawns, then naps (bench, tree or tent). Any input → she wakes with a stretch. |
| **Night** (from `GardenClock` and the local time, or a future day-night system) | Prefers lanterns and the campfire; naps more; fireflies around her wand. |
| **Rain** (future weather) | Opens an umbrella (prop) or stands under a tree; puddle hop sometimes. |
| **Music** | Sometimes sways or taps her foot to the beat (the music spec's `MusicBeat.Phase`) while idle. Rare, and never during focus. |

Activities have a context multiplier per state, set in `MascotConfig`, for example `SitRead: Focus ×3, Break ×1, Night ×1.5`.

---

## 7. Animations she needs

**Loop** = plays until the activity ends. **One-shot** = plays once and returns.
**Layer:** *Base* = full body. *Upper* = upper body only (avatar mask), so it can play while walking. *Face* = blend shapes.
**MVP** = needed for a first playable version. Clip lengths are suggestions.

### 7.1 Locomotion
| Clip | Type | Layer | Length | MVP | Notes |
|---|---|---|---|---|---|
| `Idle` | loop | Base | 4–6 s | ✅ | Breathing, slight sway, wand held. The pose everything returns to. |
| `Walk` | loop | Base | 1 s cycle | ✅ | Slow, bouncy, cute. About 1.2 cells/s. |
| `HopUp` / `HopDown` | one-shot | Base | 0.5 s | ✅ | Up or down one tile (0.5 m). Can be one clip played reversed. |
| `TeleportOut` / `TeleportIn` | one-shot | Base | 0.6 s | ✅ | Spin and shrink into sparkles, then the reverse. Used for long trips, blocked paths and spawning. |
| `TurnLeft` / `TurnRight` | one-shot | Base | 0.4 s | | MVP can rotate the root smoothly instead. |
| `Run` | loop | Base | 0.6 s cycle | | Only for rare-item reactions. |

### 7.2 Idle variations (one-shots from `Idle`, every 6–15 s while idle)
| Clip | MVP | Notes |
|---|---|---|
| `Idle_LookAround` | ✅ | Head left and right |
| `Idle_Stretch` | ✅ | Arms up; also used for waking |
| `Idle_Yawn` | ✅ | Sleepy context and night |
| `Idle_FixHat` | | Hat slips, she pushes it back up |
| `Idle_TwirlWand` | | Small sparkle |
| `Idle_Hum` | | Sways side to side; music notes VFX |
| `Idle_CheckBook` | | Flips the spellbook open briefly |
| `Idle_SwatBug` | | Clumsy-cute; rare |

### 7.3 Activities
| Clip(s) | Type | MVP | Used for |
|---|---|---|---|
| `Sit_Enter` / `Sit_Loop` / `Sit_Exit` | enter, loop, exit | ✅ | Bench, rock, stump, crate |
| `SitRead_Loop` (+ `Read_PageTurn` one-shot) | loop | ✅ | Bench, lantern at night |
| `SitTea_Loop` | loop | | Bench on breaks (mug prop) |
| `Crouch_Enter` / `Crouch_Loop` / `Crouch_Exit` | enter, loop, exit | ✅ | Admiring plants, mushrooms, hints |
| `Cast_Loop` | loop | ✅ | Practising spells, stirring the pot |
| `Nap_Loop` (sitting) | loop | ✅ | Bench, tree; Zzz VFX |
| `Sweep_Loop` | loop | | The broom sweeps by itself and she directs it with the wand |
| `WarmHands_Loop` | loop | | Campfire |
| `LeanTree_Loop` | loop | | Trees |
| `LookUp_Loop` | loop | | Weathervane, sky, beehive |
| `Journal_Loop` (sitting, writing) | loop | | Free cells |
| `PlayFairy_Loop` | loop | | Reaches up, a fairy circles her |
| `PatScarecrow` | one-shot | | Scarecrow |
| `SkipStone` | one-shot | | Water's edge |
| `Umbrella_Idle` | loop | | Rain (umbrella prop) |

### 7.4 Reactions (Upper layer where possible)
| Clip | Length | MVP | Used for |
|---|---|---|---|
| `React_Clap` | 1.2 s | ✅ | Harvest, pot item |
| `React_Cheer` (jump, arms up) | 1.5 s | ✅ | Rare item, session completed (Base layer: it's a jump) |
| `React_Surprised` | 1 s | ✅ | Pot, box |
| `React_Wave` | 1.5 s | ✅ | Camera on break start, fairies |
| `React_Point` | 1.5 s | ✅ | Hints. Aim with IK (section 8), or make three versions: left, front, right |
| `React_Nod` | 0.8 s | | Seed planted, decoration placed |
| `React_Oops` | 1 s | | Her item was moved away |
| `React_WandFlick` | 0.8 s | | Sparkles over a watered plant |
| `React_Giggle` | 1 s | | Player clicked her |
| `React_Celebrate` (spin, confetti) | 2.5 s | | Session completed; bigger than Cheer |
| `React_Shiver` | 1 s | | Rain, winter |

### 7.5 Face (blend shapes on the Face layer, driven by code)
- **Eyes:** `Blink` (random every 2–6 s, from code), `EyesHappy` (^ ^), `EyesClosed` (sleep), `EyesWide`, `EyesSleepy`
- **Mouth:** `Smile` (default), `MouthOpen` (cheer, surprise), `MouthO`, `MouthFlat`
- **Extras:** `Blush`, `Sweat` (a texture or small mesh)

Each activity and reaction sets an expression; code eases blend shape weights over 0.15 s.

### 7.6 Props (on bones; shown and hidden by animation events)
Wand (always), spellbook, mug, broom (moves on its own along a short path), umbrella, journal and pen.

### 7.7 Effects (particle systems, low counts)
- Teleport sparkles, wand-cast glow, Zzz, hearts (giggle and celebration), music notes (humming), confetti (session done), fireflies around the wand at night.
- Each under about 30 particles, using an unlit material made from `GardenDesigner.UnlitTemplate` (never `Shader.Find`).

**MVP set (about 18 clips):** Idle, Walk, Hop, Teleport, 3 idle variations, Sit (3), SitRead, Crouch (3), Cast, Nap, Clap, Cheer, Surprised, Wave, Point, plus Blink, Happy, Smile and MouthOpen blend shapes.

---

## 8. Animator setup

- **Driven by code.** No transition spaghetti. `MascotAnimator.Play(id)` calls `animator.CrossFadeInFixedTime(hash, 0.2f, layer)`. The graph only holds states, and enter/loop/exit chains with exit-time transitions.
- **Layers:**
  1. **Base:** locomotion, activities, full-body reactions
  2. **Upper:** avatar mask with spine, arms and head; weight 0 normally, faded to 1 for an upper-body reaction, then back to 0
  3. **Face:** blend shapes from code (no Animator layer needed)
- **Look-at:** `MascotLook` uses `OnAnimatorIK` → `SetLookAtWeight(0.7, body 0.2, head 0.8, eyes 1)` and `SetLookAtPosition`. Targets: the current reaction's item, a point of interest, the camera (for "glance at the player"), or nothing. Weight eases over 0.3 s.
- **Pointing:** IK on the right hand toward the target with weight 0.6 over the `React_Point` clip, or three directional clips.
- **Root motion:** off. `MascotMotor` moves her transform along the path, and the walk clip's speed matches the move speed (`animator.SetFloat("WalkSpeed", ...)` scales playback).
- **Culling:** `Animator.cullingMode = CullUpdateTransforms`. At `BackgroundFps` (10 fps) the Animator still updates once per frame, which is cheap for one character.
- **Clicking her (optional):** a trigger collider on its own `Mascot` layer, tested **only when the designer's raycast hits nothing else**. It only triggers the giggle reaction, never anything in the game.

---

## 9. Movement (`MascotMotor`)

- **Grid:** walkable cells come from `GardenGrid`. A cell is walkable if it has at least one tile and the tile's top isn't water.
  - She stands on top of decorations only at spots marked `OnTop`.
  - She can step between cells whose heights differ by **one tile** (0.5 m), with a `HopUp`/`HopDown`. A bigger difference, a gap or water means **teleport**.
- **Pathfinding:** A* on the 4-neighbour grid, limited to 400 node visits. Cache the walkable map and rebuild it only on `ItemPlaced`, `ItemRemoved` and tile changes.
- **She walks around decorations**, treating cells with a decoration as blocked, unless that cell is her target spot.
- **Speed:** 1.2 cells/s walking. Turn toward the next cell over 0.2 s.
- **Long trips:** if the path is longer than 12 cells, teleport instead. It looks magical and saves walking time across a big island.

### Fading out of the way (`MascotFader`)
- **When the player selects or drags an item,** check whether her screen rectangle overlaps that item's screen rectangle and she's nearer the camera.
- **If so,** fade her to about 35% with a dithered (screen-door) shader, which avoids transparency sorting problems with the billboards. Fade back once the overlap ends.
- **Check 4 times per second**, not every frame.

---

## 10. Settings (in `SaveSetting`, per device)

| Setting | Default | Effect |
|---|---|---|
| `MascotOn` | on | Hide her completely |
| `MascotHints` | on | Points of interest (section 5.3) |
| `MascotCalm` | off | Halves reactions and movement; only sits and reads during focus |

**Nothing about her is saved per slot.** On load she appears next to the pot. Her position isn't worth saving.

---

## 11. Performance budget

| Item | Budget |
|---|---|
| Brain and motor | 2 Hz brain tick; A* only when picking a new target. Under 0.1 ms on average. |
| Rendering | One skinned mesh, under 8k triangles, one or two materials, up to 4 bones per vertex (2 is fine) |
| Animator | One Animator, 3 layers; culled when off screen |
| Effects | Under 30 particles each; never more than 2 systems playing at once |
| Garbage | No allocations per tick. Reuse candidate lists and path buffers. |

---

## 12. Build order

1. **Grey box:**
   - A capsule with a hat, `MascotController`, `MascotMotor` (walk, hop, teleport) and `MascotBrain` with free-cell activities only.
   - **Done when** she wanders the island, steps up and down tiles, teleports across gaps, and steps aside when the player drags near her.
2. **Events and reactions:**
   - `GardenEvents` fired from `GardenDesigner`, reactions with cooldowns, and a muted load.
   - **Done when** each event in section 5.2 makes the capsule react (log plus a placeholder pop), and loading a save triggers none.
3. **Spots:**
   - `MascotSpot` on prefabs through `GardenPrefabBuilder`, plus scoring and novelty.
   - **Done when** she uses the bench, campfire, trees and plants, without repeating the same spot back to back.
4. **Model and MVP animations:**
   - Rig, the Animator layers, look-at and blend shapes.
5. **Context:**
   - Focus and break behaviour (with a fake timer firing `FocusEvents`), inactivity naps and night.
6. **Polish:**
   - Fader, hints, props, effects, optional clicking, and the remaining animations.

### Testing (Unity MCP only)
- Fire events from `Unity_RunCommand` (for example `GardenEvents.RaisePopped(item)`) and check reactions and cooldowns in `Unity_GetConsoleLogs`.
  - Add a debug log line per decision: `[Mascot] pick SitRead@Bench (score 2.4), reaction Clap (PlantHarvested)`.
- **Long run:** record her choices for 30 minutes of game time (raise `Time.timeScale`, or shorten durations in a test config). Check that activity variety is good, no spot repeats back to back, and reactions stay within the limits.
- `Unity_Camera_Capture` to check she's visible at the default zoom, and that the fade works over a selected item.

---

## 13. As built (2026-12-11)

### Character and clips
- **Model:** `thief_hood` (Bitgem D&D Heroes, Humanoid, about 5k triangles), scale 0.55, with the Bitgem `wand` on `hand_r`. No blend shapes, so there is no Face layer (section 7.5).
- **Clips:** copied from the PROTOFACTOR UltimateAnimationCollection by `Editor/MascotAnimationBuilder.cs` (menu **ChillLofi/Garden/Build Mascot Animations**). It writes:
  - 42 `.anim` clips to `Garden/Animations/Mascot/`, plus `MascotUpper.mask` and `Mascot.controller`;
  - `Resources/Mascot/MageGirl.prefab` (a variant of `thief_hood` with `MascotController`);
  - `Resources/Mascot/MascotConfig.asset` (created once, never overwritten: tune it there).
- **Clip choices** are in the builder's entry table. They mostly use the `Protof-Actress@` set.
- **Clips the pack lacks, and the workarounds:**
  - Teleport: a fast CastSpell clip, plus a code spin, scale and sparkles.
  - Sit enter and exit: blend-only states.
  - Seated nap: `Sit_Loop` plus Zzz.
  - Standing stretch: waking uses `Nap_Exit`.
  - Sweep, Lean, PlayFairy, Umbrella and Shiver: not built.
- **Height:** clips keep their original Y (sit, crouch and lie work), except the hops, where `MascotMotor` moves her up and down.

### Scene
- **Startup:** `GardenDesigner.Start` calls `MascotController.Spawn` after the island loads.
  - `Garden.unity` holds a `MageGirl` instance, which waits for that call.
  - `GardenSceneBuilder` adds the instance when it rebuilds the scene. If the instance is missing, Spawn loads her from Resources.
- **Events:** `GardenEvents` are raised from `GardenDesigner` and `GardenVisitor.Poke`. They stay muted for the first 3 frames, so loading and growth catch-up raise none.

### Pace and walking (2026-12-11)
- **Pace:** she walks at a slow lofi pace.
  - `WalkSpeed` is 0.6 cells/s, so the walk clip plays at about 0.8×.
  - Making way is a walk, not a run.
- **Strolls:** most gaps between activities are a `StrollActivity`.
  - 1–3 stops (`StrollStops`), each 1–4 steps away (`StrollCells`).
  - A pause of 1–3.5 s at each stop, sometimes with a look around.
  - `StrollChance` is 0.75, halved in calm mode or a focus session.
  - None while she's sleepy.
- **Free activities** (spell practice, journal, sweep and so on) happen at a cell a short walk away, not where she stands.
- **Shorter stays:** outside focus sessions, activity durations are scaled by `ActivityDurationScale` (0.6).
- **Measured:** on the 5×5 test island (18 of 25 cells full) she walked about 25–30% of the time, up from about 3%. On a roomier island she walks more.

### Watering
- **Which plants:** `WaterActivity` handles any plant where `GardenDesigner.NeedsWater` is true (still growing, watering cooldown over).
- **Where she stands:**
  - Next to the plant if a side is free.
  - Otherwise the nearest free cell anywhere (`TryNearestFree`).
  - She walks there, or teleports when the path is long or missing.
- **The spell:**
  - She faces the plant, points and plays `Cast_Loop` with the wand glow.
  - At 1.2 s, `GardenDesigner.WaterPlant(plant, byMascot: true)` really waters it: timer cut, cooldown, splash, and the toast "The mage girl watered …".
  - She then nods.
- **Rules:**
  - Her own watering doesn't raise `PlantWatered`, so she doesn't react to herself.
  - If the player watered first, she skips the cast.
- **How often:** at most once per `WaterEvery` (60–150 real seconds). Inside that window the `WaterPlant` rule (weight 6) usually wins the pick, so a thirsty plant is rarely ignored for long.
- **Verified in Play Mode:**
  - She walked to the nearest free cell (every side of the daisy was taken) and cast.
  - The daisy's timer and cooldown changed.

### Differences from the design
- **Spots:** spot defaults per item id live in `MascotSpot.cs`, not in `GardenPrefabBuilder`. A `MascotSpot` component on a prefab still overrides them.
- **Seats:** a seat (OnTop) faces the item's −Z by default, because the bench's backrest is on +Z.
- **Fading:** `MascotFader` swaps to transparent unlit copies, made from `GardenDesigner.UnlitTemplate(true)`, instead of using a dither shader.
- **Visitor events:** `VisitorClicked` carries a position, not an item.
- **Clicking her:** she is hit-tested by her screen rect on an empty click, with no physics layer.

### Verified in Play Mode (Unity MCP)
- **Spawn and look:** she spawns by the pot, about one cell tall, standing on the tile with her shadow, wand in hand.
- **Activities:** she wanders and picks Journal, PracticeSpell, StirPot, hints at plants and boxes, and naps under the pine at night. No activity repeated back to back.
- **Make way:** a drag next to her made her break off her nap and move away (here by teleport).
- **Reactions:** a harvest gives Cheer. The end of a focus session gives Celebrate, plus a Wave on the Upper layer.
- **Bench:** she sits on the seat (hips 4 cm above it, `SitHipHeight` 0.25) with her back to the backrest.

### Open
- **Wand in SitRead:** her pose (`IdleSitPhone`) lifts the wand to her face. Hide the wand or swap in a book.
- **Sit_Enter:** not yet checked that it blends smoothly.
- Not yet checked by eye:
  - The fader over a selected item.
  - Campfire and tent spots.
  - A long run with weather.

