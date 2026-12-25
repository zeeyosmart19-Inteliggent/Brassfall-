# Progress

Only things that were run and checked are marked done. See BLOCKED.md for what cannot be finished here.

## Resume here: real recorded motion (in progress)
Asked for: every animation real, and first person only. Test studio: `docs/run-method.sh Brassfall.Editor.MotionReel.Run reel -reel run,crouch` writes pictures to `captures/motion`.
- [x] Every camera is first person, also after death and while watching. Checked on pictures from a built game
- [x] The four recordings the player gave (Running, Strafe, Reloading, Dying) are in `ArtSource/Motion/given`, movement only. They win wherever they fit: jog and run forward, slow strafe, reload, most standing deaths
- [x] Walk, run, strafe, sprint, turn, crouch, crawl, jump from recordings (`MotionLibrary`, `SoldierRig`). Filmed in the studio only, not yet in a match
- [x] Human speeds: slower sideways and backwards, real time to start, crouch, lie down and get up
- [x] Reload from the recording the player gave (`Given_Reloading`, `ReloadMotion`, `HandWork`): chest, head, gun, both arms, every finger. The hand is only moved so that it touches our magazine and bolt. A reload with a round left skips the bolt. Filmed standing and running with the rifle
- [x] Old gun lowered before the new one comes up. Pump filmed, bolt not looked at yet
- [x] Throw seen from outside: recording `111_33` mirrored, release 0.42 s after the key, bots keep aiming, guests get a "throw began" message (`Wire.Wind`, version 4). Filmed in the studio, network not checked yet
- [ ] Throw in first person: nothing is shown yet
- [x] Hits push the part that was hit (`Struck`). Deaths (`Dead`, `Ragdoll`): recorded fall on the back, recorded knees giving way, or loose at once, then physics whose muscles follow the recording and fade. Joints are built in the rest pose. Filmed: front, back, side, head, running, crouching, lying, grenade
- [x] Hit zones follow the body standing, running, kneeling, crouch-walking and lying (`Fighter.PlaceZones`, numbers in `docs/data/zones_after.txt`). Hands are left out on purpose; running feet are still off by 0.19 m on average
- [x] First-person hands play the recorded reload on all six guns, with a forearm that bends at the wrist (`ArmImport`, `WeaponArms`)
- [x] Credits page in Settings. Menu soldiers start where they stand, so their legs no longer spread
- [ ] Small flaw: from the hip the sniper's bolt can hardly be seen moving
- [x] Slide pose from recording `131_05`
- [ ] First person: bob from the recorded chest instead of sine waves, sprint pose must blend instead of jump
- [ ] Then: look at a real match, EditMode, PlayMode, network check, bot trials (speeds changed), frame time

## Working now
- [x] Mac build launches and plays: menu, settings, 12 languages, buy menu, HUD, scoreboard
- [x] Movement, shooting, grenades, reloads, penetration, armour. Last test runs (EditMode 82/82, PlayMode 8/8) were before the new motion
- [x] Six guns with first-person hands, two 4K soldiers
- [x] Bots at four levels, none stuck in the balance runs
- [x] Online play over a local network. The host decides everything and a cheating guest gains nothing
- [x] Nine modes: Last Unit, Crossfire, Breach Charge, Longshot, Armory Climb, Holdpoints, Lone Wolf, Colours, Holdout. Teams trade ends at half-time
- [x] Changeable keys
- [x] One finished map: Drydock Nine

## Balance (docs/map-trials.sh, Regular bots, equal money, 2026-12-23)
- Breach Charge, final build, 10 matches per map: attackers win 590 of 1180 rounds. Per map 42% (Turbine Hall) to 56% (Red Quarry). Before: 58% on seven maps and 35% on Monsoon Market.
- How: `MapList` holds one number per map, where bots wait when they defend a site. In front of the site helps defenders, behind it helps attackers. Bots also wait in corners instead of in the open.
- Last Unit: the seven mirrored maps give the east end 1271 of 2481 rounds (51%), Monsoon Market the most with 57%. Drydock Nine is not mirrored and gave it 64%. New starts and zones: 53% (154 of 292). Run to run a map moves by about 5 points.

## Steady 60 and Holdout (2026-12-24, 03:15)
- Cause of the 30 frames: screen sync on macOS in Low Power Mode, not the graphics. Drydock, full screen 3024x1964: with sync 33.3 ms, with the game's own timing 16.7 ms (p99 17.6). A smaller picture changed nothing under sync.
- `FrameKeeper` sets 60 without screen sync and trims the inner size to 72% at the least when graphics are too slow (`FrameBudget`, tested). Settings: "Steady 60 frames"; Off goes back to screen sync.
- Measured on a mostly quiet Mac: Drydock Nine 60 (no slow frame), Kiln Street 60 (3 of 356 frames slow, other programs used the processor).
- All eight maps run at 60 (median 16.7 ms). Frames over 33 ms in 6 seconds: Drydock, Turbine Hall, Sanatorium and Line 6 none, Kiln Street 3, Cold Ledger 8, Monsoon Market 9, Red Quarry 13.
- [ ] Find the slow frames on Monsoon Market (Mac was quiet) and repeat Cold Ledger and Red Quarry (other programs were busy, so theirs may not be the game's fault)
- [ ] Without screen sync the picture could tear. Pictures cannot show that, a person has to look
- Holdout: 1 to 4 players, 20 waves, shop between waves, raiders get stronger. Played online with a host and two guests. `docs/holdout.sh`: Regular bots alone reach wave 4 to 9.
- [ ] Nobody has reached wave 20 in the real game yet, so speed and difficulty of late waves are only known from the rules test

## Open
- [ ] Look scores below 4, see LOOK_SCORES.md
- [ ] Killcam, gamepad-only check, 40 m readability check, other lighting setups
- [ ] A person has not yet judged feel, sound or readability
- [ ] 42 of 48 guns, 4 of 12 maps, factions, progression, release build

## The last five modes (2026-12-24)
- Blades: knives only, two strokes and a stab, all three recorded. Model Ostrand Fang.
- Outbreak: one of eight turns into one of the Crusted, whoever falls turns too. Five kinds (Runner, Brute, Spitter, Burster, Howler) with their own crystals. Fewer Crusted are tougher and come back sooner (`MatchRules.CrustHealth`, tested).
- Convoy: a hauler rolls along a way through the map while attackers stand at it. Recovery: crates to find and carry home. Proving Ground: lesson and a timed course of 12 steel plates on any real map, best time kept for each map.
- `docs/tour.sh -bfTourMode <Mode>` takes pictures of each, `docs/trials.sh` plays them with bots, `docs/lan.sh` online (LAN_ROUND = short rounds).
- Big bakes one after the other: three at 4096 at once ran out of graphics memory and left blank pictures without an error. `crust.sh` now stops when that happens.

## Home page (2026-12-24)
- Buttons are rifle rounds that slide forward when chosen, the name is worn brass with bullet holes, maps are photo cards. Behind it: two soldiers with recorded motion and a live fight on the open map (`HomeBattle`): bursts, blasts, burning wreck fires (`Pyre`), falling brass. It uses the real effects and sounds, so every mute switch and "Reduced flashing/shake" works on it. Everything stops when a match starts.
- Pictures come from `ArtSource/Home` (home.py, flame.py, run with Blender). Check with `docs/tour.sh -bfHome [-bfMap X]`, window size by TOUR_W and TOUR_H.
- A new AssetPostprocessor for textures makes Unity import every texture again (over 10 minutes). Store settings in the .meta files instead.

## Slow frames (2026-12-24)
- Cause of most frames over 33 ms: the engine's own timer. A frame that needs 17 ms waits for the next beat and is shown after 33. `FramePace` starts late frames at once and catches up in the next.
- Cause of the half-second stop in the first run after a build: the graphics chip had no program yet for something new on screen. `docs/trace.sh` records the programs of all maps and modes, `RangeScene.Pipelines` joins them, `Warmup.Pictures` prepares them while the map loads.

## Real gun sounds, Esc shop, finer guns (2026-12-23)
- Every gun has its own recorded shot, distant shot, reload and handling sounds, cut by ArtSource/Audio/guns.py. Sources and the real gun behind each: ArtSource/Audio/SOURCES.md. No free recording of a belt-fed machine gun was found, so the Anvil is an AK-47 tuned 10% deeper.
- The shop opens only from the Esc menu during a match. In modes with money it works at any time while alive. In free modes a gun can be changed every 10 seconds, armor and grenades only within 12 seconds of spawning. A new gun never refills the other one.
- All six guns were modelled again on ArtSource/Weapons/kit.py. preview.sh renders them, rebake.sh bakes them without touching the hands.

### Where the work stands (2026-12-24, 00:55)
- Done and checked in the real game: gun sounds in all 8 maps, Esc shop, mute, six new guns, whole magazine on reload, sleeve out of the way while aiming.
- Frame time, Drydock, High, 3024x1964, battery in Low Power Mode: 12.3 ms on average with guns, 11.8 ms without. With screen sync on (as in play) every frame takes 33.3 ms: an even 30 per second. The graphics chip needs 15 to 16.5 ms, just too close to the 16.7 ms that 60 per second allows.
- smoke.sh: -bfSync times the game as played, -bfNoGuns hides the guns. Without -bfSync short and long frames alternate, so its p99 says little.
- The first photo tours stood still because the script was waiting, not because the game hung. Exact trigger unknown. The tour now makes the photographer safe and closes pages that stop the time.
- Next: reach 60 per second with sync on in Low Power Mode, then the open guide work.

## All guns, blades, throwables, armor (2026-12-24, evening)
- 49 guns: the 48 of the guide (the 48th is the launcher Varrow Thumper) and the Tallis Perch as an extra. Each has its own model and its own cut of a real recording (ArtSource/Audio/SOURCES.md says which takes were tuned). `arsenal.txt` lists what `rebake.sh` can bake.
- 6 hand weapons (`blades.py`, given out in turn in Blades mode), 8 throwables (`throwables.py`), 3 armor levels (vest, helmet, heavy plates).
- Surfaces of the 42 newer guns are baked at 1024, the blades at 2048. The guide asks for 4096: `NOCOPY=1 zsh ArtSource/Weapons/rebake.sh 4096 ...` takes about 3 hours for all, then `copy-guns.sh` and `RangeScene.Armory`.
- `check-bakes.py` stops when a baked map is empty. That had happened to the Corvane Gate (black barrel) when the graphics memory was full.
- Maps that vanished: Unity's GPU Resident Drawer lost its list of still objects and never rebuilt it. It is off now (reproduced and checked with `docs/switch.sh -bfWipe`).
- Green stripes, seen once with two copies running and memory full (10 of 72 pictures; 0 of 72 with one copy): light data that is exchanged on the graphics chip while playing. It is loaded once now (`supportProbeVolumeGPUStreaming` off). `docs/green.py` finds such pictures.
- Shop: the gun view stands beside the list and ends left of the crosshair (`docs/tour.sh -bfShop`).
- Still open: 40 attachments, maps 9 to 12, more weather per map, 16 characters, killcam, progression, release build.
- Aiming: the forearm runs straight back from the hand (`WeaponArms.AimElbow`, `AimBend`); on straight stocks and pistols the hand rolls around the grip instead of folding the wrist. Compare settings with `docs/elbow.sh`.
- Test runs (any `-bf...` word, or no window) play no sound: `MasterLimiter`.

## Open-air maps (2026-12-25)
- Fernwood Vale (forest valley) and Frostpine Pass (snow pass): 10 maps now. Code in `MapPlansC.cs`, plants and rocks in `Nature.cs`.
- Models: 12 scans from Poly Haven (CC0), made game-sized by `ArtSource/nature.py` (near and far version, leaves thinned).
- Checked: map fairness 0 problems, map switching 22 of 22, no glare in either, EditMode 193/193, PlayMode 8/8.
- [ ] Frame rate on the two new maps is not measured: the Mac was busy and in Low Power Mode.
- [ ] Far mountains still look faceted on every open map.

## 4K gun surfaces (2026-12-25)
- All 48 guns and blades baked at 4096 and copied into the game. EditMode 193/193, PlayMode 8/8, map switching 22 of 22.
- The Mac build grew from 9 GB to 15 GB. In play: 5.5 GB of memory, 60 frames a second on the two maps measured.
- All ten maps were measured at 60 before this change; some draw at about 72% resolution to hold it.
