# BRASSFALL: Zero-to-Finished Guide Prompt

**An ultra-realistic first-person team shooter for Mac and Windows.**

Brassfall is an original game. It delivers the fast rounds, buy menu, bots, many modes and online play that fans of Special Forces Group 3 enjoy, with its own name, world, factions, maps, weapons, characters, interface and music. All names here are working titles: search app stores and trademark databases before release.

**Written for this computer:** MacBook Pro, Apple M5 (10-core GPU), 24 GB memory, 3024 x 1964 display, Unity 6000.6.0f1.

---

## 1. Start here (the parts only you can do)

1. **Sign in to Unity.** This Mac is currently signed out, and Unity refused to download packages because of it. Run this and finish in the browser:

   ```bash
   unity auth login
   ```

2. **Install the art tools.** Blender makes the models, Git LFS stores big files, FFmpeg handles sound and video.

   ```bash
   brew install --cask blender
   ```

   ```bash
   brew install git-lfs ffmpeg
   ```

3. **Make an empty folder** called `BrassfallProject`, put this file in it, and open that folder in Claude Code.
4. **Choose the strongest model and highest effort** you have.
5. **Paste the Master Prompt** below. If a session ends, paste the Resume Prompt from section 13.

Keep at least 150 GB of disk free.

### Master Prompt

```text
Read BRASSFALL_GUIDE_PROMPT.md completely before doing anything. Then build the game
it describes, working through Phases 0 to 20 in order. Go straight from each phase to
the next. Do not ask me whether to continue.

For every phase:
1. Read docs/PROGRESS.md and the code you are about to change.
2. Write a short plan, then build the whole phase. No stubs, no buttons that do
   nothing, no TODO standing in for a required feature.
3. Compile with zero errors. Run EditMode and PlayMode tests.
4. Run the game, capture screenshots, OPEN them and look at them critically.
5. Score the visuals with the rubric in section 6. Below 4 in any row: fix and redo.
6. Measure performance against section 7. Over budget: optimize before moving on.
7. Tick every "Done when" item, with proof (test name, number or screenshot path).
8. Update docs/PROGRESS.md: what works, what was measured, what is missing.
9. Commit to local git. Do not push.

Stop only for: a sign-in, a purchase, accepting a license, creating an account,
publishing anything, or a decision this guide truly cannot answer. If one task is
blocked, record it in docs/BLOCKED.md and carry on with work that is not blocked.

Never say something works unless you ran it. Never call placeholder art finished.
```

---

## 2. What was already tested on this Mac

These results come from throwaway test projects, so they are facts to build on.

| Check | Result | What it means |
|---|---|---|
| Create an HDRP project from the command line | Works | Use the exact command in Phase 0 |
| Render a 3840 x 2160 image with no window open | Works | The agent can always check its own visuals |
| Hardware ray tracing in Unity | Not available on Mac | Never depend on it. HDRP offers it on Windows with DirectX 12 only |
| DLSS and FSR2 | Not available on this Mac | Use STP, Unity's own upscaler, which is supported |
| Download extra Unity packages | Refused, signed out | Sign in first (section 1) |

**Cost of effects at 4K output, rendered at 50% and upscaled with STP:**

| Setup | Time per frame |
|---|---|
| Native 4K, no upscaling, everything on | 136 ms (about 7 fps) |
| Everything on | 40 ms |
| Without screen-space global illumination (SSGI) | 24 ms |
| Without volumetric fog | 31 ms |
| Without either | 16 ms |
| Without screen-space reflections | 39 ms |
| Without ambient occlusion | 39 ms |
| Without contact shadows | 40 ms |

**Cost of Unity's quality presets at 3024 x 1964 output, rendered at 50% with STP, SSGI off:**

| Unity preset | No volumetric fog | Fog on Low |
|---|---|---|
| High Fidelity | 13.5 ms | 14.7 ms |
| Balanced | 11.6 ms | 12.3 ms |
| Performant | 11.3 ms | 11.0 ms |

Turning on SSGI at Low quality raised High Fidelity to 21.0 ms.

These were timed in a nearly empty scene, with each frame forced to finish before the next. Treat them as relative costs and measure again in the real game.

**Rules that follow from this:**
- Never render live gameplay at native 4K on this Mac.
- Bake global illumination. Use SSGI only in Photo Mode and the Cinematic preset.
- Keep volumetric fog on its Low quality setting in live play. It cost about 1 ms there, against about 9 ms at default quality in the 4K test.
- 60 fps allows 16.6 ms, and an almost empty scene already used 11 to 15 ms. Start the High preset from Balanced, not High Fidelity, and trim it.
- Reflections, ambient occlusion and contact shadows are cheap. Keep them on.

---

## 3. The target: beating SFG3

SFG3 figures come from its App Store listing. "100 times better" is not one measurable number, so this table defines better as things you can count and check.

| Area | Special Forces Group 3 | Brassfall target |
|---|---|---|
| Modes | 9 | 14 |
| Maps | 40+ | 12 dense maps x 4 light and weather setups = 48 |
| Guns | 39 | 48, each with attachments |
| Grenades | 3 types | 8 types |
| Players | 8v8 | 8v8 online first, then 12v12 with bots |
| Bots | Yes | Bots that hear, flank, cover and communicate |
| Recoil and ballistics | Arcade | Learnable recoil, bullet drop, penetration, ricochet |
| Destruction | Not listed | Breakable glass, wood, plaster, tile and props |
| Audio | Not listed | Distance layers, room echo, muffling through walls |
| Lighting | Mobile | Baked indirect light, live sun, volumetric air |
| Weather | Not listed | Rain, storm, snow and fog that affect play |
| Extras | Skins | Replays, killcam, Photo Mode, map editor, range |
| Languages | 10 | 12 |

**Quality order: one perfect thing first, then many.** Finish one weapon, one character and one map to final quality before making the second of anything.

---

## 4. Original identity

### World
The **Korrow Isles** are a fictional storm-beaten island chain that lived off shipping, salt and stone. A deep-sea mining accident emptied most of it. Two groups now fight over what was left behind.

| Faction | Who they are | Look |
|---|---|---|
| **Stillwater Response** | Rescue and recovery teams from many countries | Slate, bone and signal orange. Clean, modular, weatherproof |
| **The Ferrymen** | Dock crews and smugglers who armed themselves | Oxide red, tar black, faded canvas. Patched and improvised |
| **The Crusted** (Outbreak mode) | People overgrown by mineral crystals from the mine | Salt-white growth, cracked glassy skin, brine-soaked clothes |

Each playable faction has 8 characters with their own face, voice, body and gear.

### Originality rules (the agent must follow these)
- Create every layout, model, name, logo, line, icon and song for this game.
- Do not recreate maps, characters, skins, sounds or interfaces from any other game, including SFG3 and Counter-Strike.
- Use the invented makers in section 10. No real gun brands, logos or model names.
- No real countries, armies, police units, flags or terror groups.
- Any reference photo guides light and material quality only. Do not copy its model or camo pattern.
- Log every outside asset in `docs/ASSET_LICENSES.md`: source, author, license, link, date.

---

## 5. The hero shot

Everything visual is judged against one image. Build it in Phase 5 and never let quality fall below it.

> First-person view. A pump-action shotgun crosses the frame from the lower right toward the center. Its painted metal has an original broken-block finish in cold grey and bone, worn to bare steel along the edges. A short rail carries a small ring sight. The left hand holds the pump in a knitted tactical glove, and each strand catches the light. A camouflage sleeve bunches into real folds with visible stitching. Low, warm sun burns through sea haze behind it, putting a bright rim on the barrel and knuckles. The background falls softly out of focus.

**What makes it look real:**

| Element | Requirement |
|---|---|
| Edges | Every hard edge has a bevel that catches light. No razor-sharp corners |
| Metal | Base metal, coating, wear, oil and fingerprints are separate layers |
| Roughness | Varies across every surface. No single flat value |
| Cloth | Weave visible at arm's length, fuzz at the silhouette, real folds |
| Skin | Subsurface scattering, pores, uneven color |
| Scale | Correct real-world sizes. 1 unit = 1 meter |
| Light | One clear key light, softer fill, visible indirect color |
| Contact | Fingers press against the gun with no gaps or clipping |
| Motion | Weight, delay, overshoot and settle on every movement |
| Camera | Slight grain and vignette. No heavy blur or bloom |

---

## 6. Visual scoring rubric

After each visual change, capture 6 fixed viewpoints and score each row from 1 to 5. **4 is the minimum.** Save scores in `docs/LOOK_SCORES.md` next to the screenshot paths. Describe the worst flaw in each image before giving any score.

| Row | 1 | 3 | 5 |
|---|---|---|---|
| Silhouette | Boxes | Recognizable | Convincing from every angle |
| Material | Flat color | Correct type | Layered, worn, believable up close |
| Lighting | Even, no mood | Clear direction | Photographic, with rich indirect light |
| Detail | Empty | Some props | Dense at far, middle and near range |
| Grounding | Objects float | Shadows present | Contact dirt, stains, debris, decals |
| Color | Random | Consistent | Controlled palette, enemies readable |
| Artifacts | Obvious | Minor | None visible while moving |

---

## 7. Resolution, textures and performance

### Textures: 4K minimum, 8K where it counts

| Asset | Size |
|---|---|
| Hands, sleeves, held weapons | 4K, two sets per weapon, plus tiling detail maps |
| Characters | 4K body, 4K head, 4K gear |
| Walls, floors, ground | 4K tiling, plus detail maps and decals |
| Landmarks and large unique surfaces | 8K |
| Small props | Shared 4K trim sheets and atlases |
| Interface | Vector, or drawn for 4K |

One compressed 4K material with three maps uses about 67 MB. An 8K one uses about 268 MB. Turn on mipmap streaming with a 6 GB budget, and keep texture density at 10 to 20 pixels per centimeter for the world and 40 or more for held weapons.

### Presets

| Preset | Output | Internal resolution | Indirect light | Target |
|---|---|---|---|---|
| Performance | 1920 x 1247 | 60 to 75% STP | Baked | 60 fps minimum, 90+ goal |
| **High (default)** | 3024 x 1964 | 50% STP | Baked | 60 fps |
| Cinematic | 3840 x 2160 | 50 to 67% STP | Baked + SSGI | 30 fps |
| Photo Mode | Up to 7680 x 4320 | 100%, tiled, many samples | Baked + SSGI | Still images |

A stronger Windows PC with a ray tracing GPU can add an optional ray traced preset.

### Frame budget on High (16.6 ms)

| Work | Budget |
|---|---|
| Geometry and depth | 3.0 ms |
| Shadows | 2.0 ms |
| Lighting, reflections, occlusion | 4.0 ms |
| Fog and effects | 2.0 ms |
| Upscaling and post-processing | 2.5 ms |
| Interface | 0.5 ms |
| Spare | 2.6 ms |

CPU stays under 10 ms with 16 characters. Zero garbage per frame during combat. Total memory stays under 12 GB.

### Triangle budgets

| Asset | LOD0 |
|---|---|
| First-person weapon | 60,000 to 120,000 |
| First-person arms | 40,000 |
| Character | 60,000 to 90,000, with 4 LODs |
| Visible scene | 6 to 10 million after culling |

---

## 8. Technical blueprint

**Engine:** Unity 6000.6.0f1 with HDRP 17.6. HDRP receives no major new features now but is still supported, and it has Unity's strongest realism tools. It does not run on phones, so a mobile version would need a separate URP edition.

### Packages

| Purpose | Package | Version for this Editor |
|---|---|---|
| Rendering | `com.unity.render-pipelines.high-definition` | 17.6.0, built in |
| Effects | `com.unity.visualeffectgraph` | 17.6.0, built in |
| Cameras | `com.unity.cinemachine` | 6.6.0, built in |
| Procedural animation | `com.unity.animation.rigging` | 6.6.0, built in |
| Local multiplayer testing | `com.unity.multiplayer.playmode` | 3.0.0, built in |
| Input | `com.unity.inputsystem` | 1.20.0 |
| Networking | `com.unity.netcode.gameobjects` | 2.14.0 |
| Lobby and relay | `com.unity.services.multiplayer` | 2.6.0 |
| Navigation | `com.unity.ai.navigation` | 2.0.17 |
| Asset loading | `com.unity.addressables` | 5.0.0 |
| Languages | `com.unity.localization` | 1.5.14 |

Netcode 3.x needs Unity 6000.7, so stay on 2.x. The built-in packages were tested together here: they compiled and passed a Play Mode test with Cinemachine and Animation Rigging. The others were found in Unity's package registry but could not be downloaded while signed out, so confirm they compile in Phase 0.

### Folders

```text
Brassfall/
  Assets/Brassfall/
    Art/{Weapons,Characters,Environment,VFX,UI}
    Audio/  Data/  Maps/  Settings/  Shaders/
    Code/{Core,Sim,Weapons,Characters,AI,Modes,Net,World,Audio,UI,Meta,Editor}
    Tests/{EditMode,PlayMode}
  ArtSource/        Blender files and build scripts
docs/               PROGRESS, BLOCKED, LOOK_SCORES, PERFORMANCE, ASSET_LICENSES
captures/           screenshots for each phase
```

### Architecture rules
1. **Simulation is separate from presentation.** `Code/Sim` holds plain C# with no visuals, so it can be tested and predicted over the network.
2. **Movement and shooting advance through one function:** `Step(state, input, dt)`, at a fixed 60 ticks per second. The same input always gives the same result.
3. **The server decides** movement, hits, ammo, money and score. Clients send input only.
4. **All balance lives in data** (ScriptableObjects). No damage numbers in code.
5. **Pool** bullets, casings, decals, effects and sounds.
6. **One assembly definition per code folder**, with no circular references.
7. **Every bug fix gets a test** that failed before the fix.
8. **Build scenes with repeatable editor scripts**, so any map can be regenerated.

### How the agent checks its own work

With the Editor closed:

```bash
unity test Brassfall --mode EditMode --output docs/test-edit.xml
```

```bash
unity test Brassfall --mode PlayMode --output docs/test-play.xml
```

```bash
unity run Brassfall --no-tail --log-file docs/capture.log -- -executeMethod Brassfall.Editor.Capture.Run
```

`Capture.Run` opens each map, places the 6 fixed cameras, renders at least 24 frames so temporal effects settle, saves a PNG, then calls `EditorApplication.Exit(0)`. The first run takes minutes because shaders compile, so allow a long timeout.

With the Editor open:

```bash
unity status
```

```bash
unity recompile Brassfall
```

```bash
unity command console status
```

```bash
unity command editor.playmode start
```

```bash
unity command capture game_view --output-path Screenshots/check.png
```

Only one Unity process can use a project at a time. Close the Editor before batch commands.

**If these skills are installed, load them when relevant:** `unity-cli`, `unity-pipeline`, `craft-game-floors`, `initialize-ai-navigation`, `build-multiplayer-game`, `fix-3d-physics-collisions`, `optimize-audio`, `localize-unity-project`, `project-auditor-fixes`.

---

## 9. Where the art comes from

Code alone does not make a game look real. Use this order:

| Need | Source | License notes |
|---|---|---|
| Surfaces, skies, props | [Poly Haven](https://polyhaven.com/license) | CC0. Free API. Send a generic User-Agent with no personal details |
| More surfaces | [ambientCG](https://docs.ambientcg.com/license/) | CC0 |
| Human base bodies | [MPFB for Blender](https://static.makehumancommunity.org/mpfb.html) | Core assets are CC0. Check community add-ons one by one |
| Body motion | [Mixamo](https://www.mixamo.com/) | Free in games. You must sign in with Adobe. Do not share raw files |
| Sounds | [Freesound](https://freesound.org/help/faq/) | Use the CC0 filter |
| Weapons, gloves, uniforms, landmarks | Original, built in Blender | Yours |

### Weapon build process (Blender)
1. Write a one-page design: maker, purpose, silhouette, proportions, moving parts.
2. Block out the shape. Check it from first-person view before adding detail.
3. Build the high-detail version with bevels, screws, seams, welds and markings.
4. Build the game version, unwrap it, and bake normals, occlusion and curvature.
5. Texture in layers: metal, coating, edge wear, scratches, oil, dust, fingerprints.
6. Separate every moving part: trigger, bolt, pump, magazine, shells, sights, safety.
7. Add attachment sockets, then make LODs and the third-person version.
8. Import, light it in the hero scene, capture, score, repeat.

Share a parts kit of screws, rails, sights and grips so later weapons are faster and consistent.

**If a self-made asset cannot reach 4 after three honest attempts,** mark it `NEEDS ARTIST` in `docs/BLOCKED.md`, describe exactly what is needed, and suggest a licensed option with its price. Do not buy anything.

---

## 10. Content lists

### Weapons: 48
Health is 100. Damage is to the chest at close range with no armor.

| Class | Count | Damage | Rounds per minute | Magazine | Chest hits to kill |
|---|---|---|---|---|---|
| Pistols | 10 | 26 to 48 | 300 to 450 | 7 to 20 | 3 to 4 |
| Submachine guns | 8 | 21 to 27 | 750 to 1000 | 25 to 40 | 4 to 5 |
| Shotguns | 6 | 9 pellets x 9 to 14 | 65 to 240 | 5 to 10 | 1 to 2 |
| Rifles | 13 | 27 to 38 | 550 to 850 | 20 to 35 | 3 to 4 |
| Snipers and marksman rifles | 6 | 55 to 120 | 40 to 280 | 5 to 15 | 1 to 2 |
| Light machine guns | 4 | 28 to 34 | 600 to 800 | 75 to 120 | 3 to 4 |
| Launcher | 1 | Area damage | 30 | 1 | Varies |

**Invented makers:** Varrow (rugged), Ostrand (precise), Tallis (compact), Corvane (modern), Merrow (old and heavy).

| Class | Names |
|---|---|
| Pistols | Tallis T4, Tallis Wren, Varrow V9, Varrow Mule, Ostrand Lark, Ostrand 45, Corvane C2, Corvane Burst, Merrow Six, Merrow Bulldog |
| Submachine guns | Tallis Hornet, Tallis Needle, Corvane Shrike, Corvane C7, Varrow Rattle, Varrow Docker, Ostrand Swift, Merrow Typist |
| Shotguns | **Varrow P12**, Varrow Twin, Corvane Gate, Corvane Drum, Merrow Lever, Tallis Stub |
| Rifles | Corvane AR1, Corvane AR3, Corvane Compact, Varrow R7, Varrow Bastion, Varrow Hauler, Ostrand Meridian, Ostrand Bull, Ostrand Quarter, Tallis Scout, Tallis Fold, Merrow Field, Merrow Longarm |
| Snipers | Ostrand Horizon, Ostrand Cold Bore, Varrow Pike, Corvane DM4, Merrow Bolt, Tallis Reach |
| Machine guns | Varrow Anvil, Merrow Belt, Corvane Surge, Ostrand Weight |
| Launcher | Varrow Thumper |

**Build order:** Varrow P12 (hero shotgun), Corvane AR1, Tallis T4, Tallis Hornet, Ostrand Horizon, Varrow Anvil, then the rest.

**Also include:** 6 melee weapons, 8 throwables (frag, flash, smoke, fire, stun, decoy, sensor, breaching charge), 3 armor levels, and 40 attachments across sights, barrels, grips, stocks, magazines and lasers.

### Maps: 12, all original layouts

| Map | Setting | Special feature |
|---|---|---|
| **Drydock Nine** (first) | Ship-breaking yard | Half-cut hull, moving crane |
| Glasshouse | Flooded botanical garden | Shattering glass roof |
| Kiln Street | Brickmaking old town | Furnace glow, tight lanes |
| Cold Ledger | Mountain archive in snow | Rolling shelves change cover |
| Saltworks | White evaporation ponds | Blinding glare, brine reflections |
| Line 6 Terminus | Abandoned metro | Power can be cut |
| Ropeway | Cable car station | Moving cabins over a drop |
| Monsoon Market | Covered night market | Heavy rain hides footsteps |
| Turbine Hall | Hydroelectric dam | Loud machines mask sound |
| Red Quarry | Open marble pit | Long sight lines, dust |
| Stormwall | Lighthouse and sea wall | Waves flood the low route |
| Sanatorium | Cliffside hospital | Main Outbreak map |

Each has four setups: clear day, golden hour, night and severe weather.

**Layout rules:** three main routes with links between them. First contact 8 to 12 seconds after spawn. At least two ways into every objective. No sight line over 60 m except on sniper maps. Test in plain grey before adding art.

### Modes: 14

| Mode | Rules |
|---|---|
| Last Unit | Rounds with no respawn. First to 9 |
| Crossfire | Team deathmatch |
| Lone Wolf | Everyone for themselves |
| Breach Charge | Plant or defuse a charge |
| Colours | Capture the enemy flag |
| Armory Climb | Each kill gives a new weapon |
| Blades | Melee only |
| Longshot | Sniper rifles only |
| Outbreak | The Crusted spread by infecting players |
| Holdout | 1 to 4 players survive waves together |
| Holdpoints | Control three areas |
| Convoy | Move or stop a vehicle |
| Recovery | Find a crate and carry it out |
| Proving Ground | Shooting range, drills and tutorial |

---

## 11. How it must feel

**Movement**

| Action | Speed |
|---|---|
| Walk / run / sprint | 1.9 / 4.4 / 6.2 m/s |
| Crouch / prone | 1.6 / 0.8 m/s |
| Sideways / backwards | 85% / 72% of the forward speed |
| Time to full run / to crouch / to lie down / to get up from the ground | 0.15 / 0.2 / 0.65 / 0.8 s |
| Jump height | 0.9 m |
| Mantle | Up to 1.6 m |

Include leaning, sliding, vaulting and ladders. Input responds on the next frame. Animation follows input and never delays it.

**Shooting**
- Bullets are simulated with speed, drop, drag and penetration by material.
- Recoil has a learnable pattern with small random variation. Aiming returns smoothly.
- The camera, weapon and hands react separately.
- A shot triggers, in order: muzzle flash and light, bolt movement, casing, smoke, impact, sound tail.
- Hits show a clear but small marker. Armor, headshots and kills each sound different.

**First-person animation, per weapon:** equip, idle, walk, sprint, aim, fire, dry fire, partial reload, empty reload, inspect, melee and jam. Shotguns reload shell by shell and can be interrupted. Animate the hands with IK, so grips fit every attachment.

**Sound:** each gun has close, middle and distant layers, a mechanical layer and a tail that matches indoors or outdoors. Walls muffle sound. Footsteps depend on surface, speed and gear.

---

## 12. The phases

### Phase 0: Foundation
**Build:** confirm Unity sign-in and tools. Create the project:

```bash
unity projects create Brassfall --output-dir . --editor-version 6000.6.0f1 --template com.unity.template.hdrp-blank --no-cloud --non-interactive
```

Creation can take 2 to 10 minutes and prints little while it works. Do not start a second copy.

Set up Git and Git LFS before adding any large file. Add packages, folders, assemblies, docs, tests and `Capture.Run`. Record a performance baseline.

**Done when:**
- [ ] Zero compile errors with all packages installed
- [ ] One EditMode and one PlayMode test pass
- [ ] A 4K capture is saved and has been opened
- [ ] A macOS build launches

### Phase 1: Render setup
**Build:** the presets in section 7 as separate HDRP Assets. Turn on Adaptive Probe Volumes, GPU Resident Drawer, STP and mipmap streaming. Set physical light units, exposure, tone mapping and a calibration scene with grey, chrome and color charts. Calibrate exposure first: a bare test scene rendered far too dark with default settings.

**Done when:**
- [ ] Middle grey reads correctly in all four lighting setups
- [ ] The empty scene takes under 10 ms on High, measured in a real build. If it cannot, record the best result, then lower the internal resolution toward 40%
- [ ] Switching presets works while playing

### Phase 2: Player movement
**Build:** the `Step` simulation, input for keyboard, mouse and gamepad, all movement in section 11, camera motion and surface detection.

**Done when:**
- [ ] The same recorded input always gives the same final position
- [ ] No sticking or falling through in a 10-minute automated run
- [ ] Sensitivity, field of view, invert and camera motion can be adjusted

### Phase 3: Gunplay core
**Build:** the data-driven weapon system, ballistics, recoil, spread, damage zones, armor, penetration, ricochet, reloads, attachments and pooling. Use simple shapes for now.

**Done when:**
- [ ] Tests confirm damage, drop, fire rate and penetration for each class
- [ ] Fire rate is identical at 30, 60 and 120 fps
- [ ] No memory allocation while firing

### Phase 4: Hero weapon and hands
**Build:** the Varrow P12 through all of section 9, first-person arms with knitted gloves and folded sleeves, and every animation in section 11.

**Done when:**
- [ ] The full reload shows no clipping, floating or finger gaps
- [ ] Weapon, glove and sleeve hold up in a 4K close-up
- [ ] Every rubric row scores 4 or more

### Phase 5: The hero shot
**Build:** the section 5 scene, with a small piece of the drydock behind it. Use it to finalize lighting, haze, lens and color.

**Done when:**
- [ ] The hero shot scores 4 or more in every row and 5 in Material and Lighting
- [ ] It runs within budget on High
- [ ] The image is saved as the permanent quality reference

### Phase 6: Impact, effects and destruction
**Build:** muzzle flash, smoke, casings, tracers, impacts for 12 surfaces, decals, blood with an off switch, and breakable glass, wood, plaster and tile.

**Done when:**
- [ ] Each surface has its own sound, particle and mark
- [ ] 16 people firing together stays within budget
- [ ] Flashes respect a reduced-flash setting

### Phase 7: Drydock Nine, playable in grey
**Build:** the full layout in plain shapes, with spawns, objectives, cover and navigation.

**Done when:**
- [ ] All layout rules in section 10 are measured and met
- [ ] No spot escapes the map
- [ ] Bot matches finish with each side winning 45 to 55% over 100 rounds (run this again after Phase 9)

### Phase 8: Characters
**Build:** one finished fighter per faction, with layered gear, cloth, skin, eyes, LODs, hit zones, movement blending, foot IK, aiming, hit reactions and ragdolls.

**Done when:**
- [ ] Factions can be told apart at 40 m in every lighting setup
- [ ] Feet do not slide
- [ ] 16 characters stay within budget

### Phase 9: Bots
**Build:** sight, hearing, memory, cover, flanking, retreating, grenades, objectives, squad roles and callouts. Four difficulty levels change reaction, aim and teamwork. Bots never see through walls.

**Done when:**
- [ ] 100 automatic matches finish with no stuck bots
- [ ] Bots react only to things they saw or heard, proven by tests
- [ ] 15 bots use under 3 ms of CPU

### Phase 10: Match flow and first modes
**Build:** rounds, money, buy menu, scoring, spectating, killcam, and Last Unit, Crossfire and Breach Charge.

**Done when:**
- [ ] A complete match runs from menu to results and back
- [ ] The economy is tested for wins, losses and streaks
- [ ] Buying takes at most three key presses

### Phase 11: Drydock Nine, final art
**Build:** final 4K and 8K materials, original landmarks, hundreds of props, decals, wetness, baked indirect light, reflection probes, fog and all four light and weather setups.

**Done when:**
- [ ] All 6 viewpoints score 4 or more in every lighting setup
- [ ] No visible texture repetition from normal play positions
- [ ] 60 fps on High in a 16-player fight, measured in a real build

### Phase 12: Audio
**Build:** layered guns, room echo, muffling, footsteps, ambience, voice callouts, adaptive original music and a clear mix.

**Done when:**
- [ ] A player can point toward unseen gunfire correctly in testing
- [ ] Footsteps stay audible in combat
- [ ] No clipping with 16 people firing

### Phase 13: Interface
**Build:** main menu, loadouts, buy menu, HUD, scoreboard, settings, key rebinding and 12 languages. Include color-blind modes, subtitles, text scaling, hold or toggle options, and reduced shake.

**Done when:**
- [ ] The whole game can be used with only a gamepad
- [ ] Text fits in every language at every supported size
- [ ] Every control does something and saves

### CHECKPOINT: Vertical slice
One map, one hero gun, two fighters, three modes, bots, sound and menus, all at final quality. Record a 2-minute video. **Fix every weak point now**, because everything after this multiplies what exists.

### Phase 14: Multiplayer
**Build:** local network play first, then internet play. Add server authority, client prediction, correction, smoothing of other players, and lag compensation capped at 200 ms. Netcode for GameObjects does not promise built-in shooter-grade prediction in the version used here, so build it on `Step` and check the current docs first. Add lobbies, reconnecting, server validation and text chat with mute, block and report.

**Done when:**
- [ ] Two real builds complete a match on a local network
- [ ] Play stays fair at 100 ms delay with 2% packet loss
- [ ] Altered clients cannot change damage, ammo, money or speed
- [ ] 8v8 uses under 256 kbps per player

Internet relay needs a Unity Cloud project and may cost money at scale. Stop and ask before turning it on.

### Phase 15: All weapons
**Build:** the remaining guns, melee, throwables, armor and attachments, in the section 10 order. Every weapon follows the full art process.

**Done when:**
- [ ] All 48 guns pass the rubric or are marked `NEEDS ARTIST`
- [ ] Automated duels show no gun above 55% wins against its own class
- [ ] Each gun looks, sounds and handles differently

### Phase 16: All maps
**Build:** the remaining 11 maps, one at a time: grey layout, bot testing, art, light, optimization.

**Done when:**
- [ ] Every map meets the Phase 7 and Phase 11 checks
- [ ] Each special feature changes how people play
- [ ] Maps load in under 15 seconds

### Phase 17: All modes and factions
**Build:** the other 11 modes, all 16 characters, and the Crusted with 5 types that attack differently.

**Done when:**
- [ ] Every mode finishes correctly with bots and online
- [ ] Holdout runs 20 waves without slowing down
- [ ] Late joiners and leavers never break a match

### Phase 18: Progression and extras
**Build:** levels, challenges, 120 original skins, statistics, replays, Photo Mode up to 8K, and a map editor. Skins never affect power. No paid random boxes.

**Done when:**
- [ ] Progress survives crashes and updates
- [ ] A saved replay matches the original match
- [ ] Photo Mode exports a clean 7680 x 4320 image

### Phase 19: Optimization and testing
**Build:** profile every map, fix the worst costs, and test long sessions, low memory, missing files and lost connections.

**Done when:**
- [ ] All section 7 budgets are met in real builds
- [ ] The slowest 1% of frames stay above 45 fps on High
- [ ] 4 hours of automatic matches with no crash or memory growth
- [ ] No known serious bugs

### Phase 20: Release candidate
**Build:** macOS and Windows builds, icons, credits, license list, privacy text, age-rating notes, crash logs, original trailer and store images. Building for Windows needs Unity's Windows module.

**Done when:**
- [ ] A clean Mac installs and plays it
- [ ] The Windows build is tested on a real PC, or marked untested
- [ ] Every outside asset is credited
- [ ] `docs/PROGRESS.md` lists honestly what is finished and what is not

Do not publish or upload anything. That is my decision.

---

## 13. Helper prompts

**Resume**

```text
Read BRASSFALL_GUIDE_PROMPT.md, docs/PROGRESS.md, docs/BLOCKED.md and the last 10 git
commits. Run the tests, fix anything broken, then continue from the first unfinished
item. Continue through the remaining phases without asking me.
```

**Make it look more real**

```text
Capture the 6 fixed viewpoints of [MAP]. Open each image and list its 5 most fake-looking
things. Fix the worst 10 overall, starting with lighting, then materials, then detail.
Capture again from the same positions and compare. Repeat until every rubric row scores
4 or more and performance is still within budget.
```

**Improve a weapon**

```text
Bring [WEAPON] up to the hero shot standard. Check it at 4K in first person: bevels,
wear, roughness variation, finger contact, recoil weight, reload timing and sound layers.
Fix every weakness, then show me before and after captures.
```

**Fix the frame rate**

```text
Profile [MAP] in a real build during a 16-player fight. List the 5 biggest CPU and GPU
costs with numbers. Fix them one at a time and measure after each. Do not lower visual
quality on High unless nothing else works, and tell me if you do.
```

**Fix a bug**

```text
Bug: [WHAT HAPPENS]. Expected: [WHAT SHOULD HAPPEN]. Reproduce it first and write a test
that fails. Fix the cause, not the symptom. Run all tests and report what was wrong.
```

**Honest check**

```text
Play the current build like a harsh reviewer. List what is truly finished, what is only
partly working, what is placeholder and what was never tested. Give proof for each.
Update docs/PROGRESS.md, then fix the most important problem.
```

---

## 14. What to expect

- **Systems are the strong part.** Movement, shooting, bots, modes, menus and networking suit an AI agent well.
- **Art is the hard part.** Film-quality weapons, faces and animation usually need skilled artists. Expect some items marked `NEEDS ARTIST`, and plan for bought assets or hired help if you want everything at hero quality.
- **This takes many sessions.** The checkpoint after Phase 13 is a good, playable game by itself.
- **This Mac has limits.** 60 fps on High is a tough goal, not a promise. Live 4K aims for 30 fps with upscaling. Real 8K is for photos.
- **Phones are not included.** SFG3 is a mobile game, but this level of graphics targets computers.
