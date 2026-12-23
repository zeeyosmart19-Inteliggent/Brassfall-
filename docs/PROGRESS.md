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
- [ ] NEXT: hit zones. Measured with `MotionReel.Zones`, numbers in `docs/data/zones_before.txt`. Standing and kneeling heads and chests match. LYING IS WRONG: the zones stand upright at the head, while the visible chest is 0.37 m, the hips 0.59 m and the feet 1.4 m behind it, so bullets pass through the back and legs. Head while crouch walking is 0.10 m too far forward, standing knees 0.13 m outside. Fix in `Fighter.PlaceZones`, then measure again and run the tests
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

## Balance (docs/balance.sh, Regular bots, equal money)
- Breach Charge: attackers win about 54% over the last three runs (879 rounds). Single runs swing from 47 to 61%. Map ends 45 to 55%
- Last Unit: the east end still wins about 60% of rounds. Trading ends at half-time evens it out between the teams (46 to 54% per run). The map itself is not yet inside the guide's 45 to 55%

## Open
- [ ] Look scores below 4, see LOOK_SCORES.md
- [ ] Killcam, gamepad-only check, 40 m readability check, other lighting setups
- [ ] A person has not yet judged feel, sound or readability
- [ ] 42 of 48 guns, 11 of 12 maps, 6 of 14 modes, factions, progression, release build
