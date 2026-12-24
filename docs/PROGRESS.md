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
- [x] Eight modes: Last Unit, Crossfire, Breach Charge, Longshot, Armory Climb, Holdpoints, Lone Wolf, Colours. Teams trade ends at half-time
- [x] Changeable keys
- [x] One finished map: Drydock Nine

## Balance (docs/map-trials.sh, Regular bots, equal money, 2026-12-23)
- Breach Charge, final build, 10 matches per map: attackers win 590 of 1180 rounds. Per map 42% (Turbine Hall) to 56% (Red Quarry). Before: 58% on seven maps and 35% on Monsoon Market.
- How: `MapList` holds one number per map, where bots wait when they defend a site. In front of the site helps defenders, behind it helps attackers. Bots also wait in corners instead of in the open.
- Last Unit: the seven mirrored maps give the east end 1271 of 2481 rounds (51%), Monsoon Market the most with 57%. Drydock Nine is not mirrored and gave it 64%. New starts and zones: 53% (154 of 292). Run to run a map moves by about 5 points.

## Open
- [ ] Look scores below 4, see LOOK_SCORES.md
- [ ] Killcam, gamepad-only check, 40 m readability check, other lighting setups
- [ ] A person has not yet judged feel, sound or readability
- [ ] 42 of 48 guns, 11 of 12 maps, 6 of 14 modes, factions, progression, release build

## Real gun sounds, Esc shop, finer guns (2026-12-23)
- Every gun has its own recorded shot, distant shot, reload and handling sounds, cut by ArtSource/Audio/guns.py. Sources and the real gun behind each: ArtSource/Audio/SOURCES.md. No free recording of a belt-fed machine gun was found, so the Anvil is an AK-47 tuned 10% deeper.
- The shop opens only from the Esc menu during a match. In modes with money it works at any time while alive. In free modes a gun can be changed every 10 seconds, armor and grenades only within 12 seconds of spawning. A new gun never refills the other one.
- All six guns were modelled again on ArtSource/Weapons/kit.py. preview.sh renders them, rebake.sh bakes them without touching the hands.

### Where the work stands (2026-12-24)
- Done: sounds cut, shop code, six models baked and imported, shop button built after the match starts (GameUi.Launch).
- To do 1: ViewModel.Magazine/Bolt/Pump/Charging are saved in each map from the old models, so half the magazine stays behind on reload. Read the parts by name (X_A, X_B) in ViewModel.Ready.
- To do 2: GameAudio.Clips is saved in each map too. Check that the new sounds are in every map, else refresh the list without rebuilding the maps (a rebuild loses the baked light).
- To do 3: build, tours -bfKeys and -bfClose, pictures of all six guns, EditMode and PlayMode tests, frame time, commit, report.
