# Progress

Only things that were run and checked are marked working.

## Phase 0: Foundation
- [x] Compiles with zero errors on built-in packages. Five registry packages are blocked, see BLOCKED.md
- [x] EditMode 24/24 and PlayMode 6/6 pass
- [x] 4K capture saved and opened (captures/phase01)
- [ ] macOS build launches

## Phase 1: Render setup
- [x] Four presets created: Performance, High, Cinematic, Photo
- [ ] Exposure. The first capture was far too dark and orange, with no sky light in the shadows
- [ ] Frame time on High measured in a real build

## Phases 2 and 3: Movement and gunplay (simulation only)
- [x] Speeds, jump height, stairs, slopes, ceilings, repeatable results, 10-minute random run
- [x] Fire rate at 30/60/120 Hz, reloads, drop, penetration, ricochet, armour, no memory allocation
- [ ] Not yet playable: no scene uses the player or weapons, and feel has not been tested by hand

## Phase 4: Varrow P12
- [x] Modelled, baked to two 4K texture sets, exported with separate moving parts (37,044 triangles)
- [ ] Hands, sleeves, animations. Triangle count is below the 60,000 target
