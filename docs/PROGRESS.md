# Progress

Only things that were run and checked are marked done. See BLOCKED.md for what cannot be finished here.

## Resume here: real recorded motion (in progress)
Asked for: every animation real, and first person only. Test studio: `docs/run-method.sh Brassfall.Editor.MotionReel.Run reel -reel run,crouch` writes pictures to `captures/motion`.
- [x] Every camera is first person, also after death and while watching. Checked on pictures from a built game
- [x] Walk, run, strafe, sprint, turn, crouch, crawl, jump from recordings (`MotionLibrary`, `SoldierRig`). Filmed in the studio only, not yet in a match
- [x] Human speeds: slower sideways and backwards, real time to start, crouch, lie down and get up
- [ ] Reload seen from outside: hand to magazine, belt, back, action. Same timing as `WeaponArms.PoseMagazine`. No free recording exists, so key poses. Guns get loose `Magazine_`, `Pump_`, `Bolt_`, `Charging_` parts from `third_person.py`
- [ ] Pump and bolt worked by hand, old gun lowered before the new one comes up
- [ ] Throw: recording `111_33`, mirrored so the left hand throws. Release about 0.4 s after the key, no shooting meanwhile, bots keep aiming until release, guests on the network need a "throw began" message. First person has no throw at all yet
- [ ] Hits push the part that was hit. Deaths: ragdoll whose joints first follow recording `90_18` (hit from the front) or fold forwards, then go limp. Joints must be built in the rest pose
- [ ] Hit zones of kneeling and lying bodies must match the visible body (`Fighter.PlaceZones`)
- [ ] Slide pose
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
