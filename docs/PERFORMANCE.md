# Performance log

Apple M5, 24 GB. Real build, full screen 3024x1964, High preset, 16-bot fight (`docs/smoke.sh`). Budget is 16.7 ms.

| Date | Change | Median | Slowest 1% |
|---|---|---|---|
| 2026-12-23 | Before effect rework | 10.3 ms | 15.4 ms |
| 2026-12-23 | After effects, balance cover | 10.1 ms | 12.2 ms |
| 2026-12-23 | Board crates, pipes, shed and ship wear, clean puddles | 10.2 to 13.6 ms | 15.1 to 17.3 ms |

- The same build gives about 10 ms or about 13 ms depending on how warm the Mac is. Compare only runs made after a pause.
- One hot run went over budget in its slowest 1% (17.3 ms). There is little room left on High for more detail.
- Bots cost about 0.04 ms a tick for 16.
- Network: at most 89 kbps per player with 16 fighters and 100 ms delay (limit 256).
- Not measured yet: Performance and Cinematic presets, other Macs, Windows, long sessions.

## Freezes, 2026-12-23
- Slowest 1% between 100 ms and 9.8 s, in the new and in the old version alike. The Mac had 31 to 40 GB in swap; one Chrome tab held 17 GB and a second copy of the game was open. These runs say nothing about the game itself.
- The game needs 5.4 to 8.2 GB, of which about 2.7 GB are textures. `QualityBoot.TextureRoom` caps textures at 15% of the memory; that only takes effect on machines with about 16 GB or less.
- `docs/smoke.sh` now lists every frame over 33 ms with garbage collections, and texture memory.
- Measured again after the 19 GB Chrome tab and the old game were stopped (swap 32 down to 13 GB), newest build, High, 3024x1964, on battery, about 8 s each:

| Run | Median | Slowest 1% | Frames over 33 ms |
|---|---|---|---|
| 1 (Mac still busy, load 72) | 12.5 ms | 32.0 ms | 6, one of 565 ms |
| 2 | 13.4 ms | 19.6 ms | 1 (33 ms) |
| 3 | 12.4 ms | 17.9 ms | 0 |

- So the long freezes came from full memory. Not covered: long matches, and the first seconds after a cold start.
- `SMOKE_BUILD=New docs/smoke.sh` measures `Builds/New`.

## Stutters, 2026-12-23, evening
Causes found with the profiler: the physics step waited up to 85 ms for helper threads macOS had paused, code used for the first time in a fight (first kill 30 to 52 ms), and the first drawing of the score texts. Fixes: physics on one thread, one body per fighter for the hit zones, all game code prepared while a map opens (about 1 s longer), texts prepared early.

`SMOKE_TIME=15 docs/map-smoke.sh`, High, 3024x1964, on battery, Low Power Mode on, other programs using about one core:

| Map | Median | Slowest 1% | Frames over 33 ms after the start |
|---|---|---|---|
| Drydock Nine | 15.4 ms | 25.4 ms | 6, one of 498 ms (others at 240%) |
| Kiln Street | 13.7 ms | 17.4 ms | 2 |
| Line 6 Terminus | 15.2 ms | 19.2 ms | 0 |
| Cold Ledger | 13.1 ms | 15.6 ms | 0 |
| Turbine Hall | 14.1 ms | 21.2 ms | 4 |
| Red Quarry | 11.4 ms | 20.6 ms | 7, one of 506 ms |
| Monsoon Market | 13.9 ms | 17.1 ms | 0 |
| Sanatorium | 13.5 ms | 16.0 ms | 0 |

- The two half-second frames have no known cause yet. No garbage collection in one of them.
- In the first seconds after a map opens there are still a few long frames.
