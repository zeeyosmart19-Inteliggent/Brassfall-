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
