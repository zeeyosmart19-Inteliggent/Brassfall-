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
- TO DO: measure again with free memory.
