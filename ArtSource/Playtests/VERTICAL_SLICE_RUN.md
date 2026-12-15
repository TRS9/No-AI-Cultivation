# Vertical slice bot run — 2026-09-11 16:21

Outcome: **completed** in **1,7 min** (12/12 objectives).
Mining interactions: 10. Attacks: 8. Dodges: 0. Hits taken: 2 (20 damage). Deaths: 0. Stuck events: 2.
Final realm: Qi Refinement I, Qi 0/110, HP 80.

| # | Objective | Seconds | Notes |
|---|---|---:|---|
| 1 | Mine 10 Iron Ore | 3,6 |  |
| 2 | Gather 2 Spirit Herbs | 3,9 |  |
| 3 | Build a Qi Conduit | 1,7 |  |
| 4 | Place a Resource Extractor on an Iron Vein | 1,0 |  |
| 5 | Build a Crusher near the conduit | 3,6 | mined more ore for Crusher (8 Iron (have 4));  |
| 6 | Build a Furnace next to the Crusher | 2,8 | mined more ore for Furnace (8 Iron (have 2));  |
| 7 | Connect the chain with Spirit Pipes | 20,1 | stuck;  |
| 8 | Collect 2 Iron Ingots | 5,1 |  |
| 9 | Refine an Iron Marrow Pill | 7,0 |  |
| 10 | Consume the pill | 1,0 |  |
| 11 | Break through to Qi Refinement I | 14,3 | stuck;  |
| 12 | Pass the Spirit Gate to the north | 37,8 |  |

## Log
```
[    0,0s] Bot start at (339.00, 1.00, 270.00), objective 1/12: Mine 10 Iron Ore
[    3,6s] OBJECTIVE DONE: Mine 10 Iron Ore (3,6s)
[    3,6s] toast[Success]: Objective complete: Mine 10 Iron Ore
[    6,7s] toast[Info]: F1 shows the controls again
[    7,5s] OBJECTIVE DONE: Gather 2 Spirit Herbs (3,9s)
[    7,5s] toast[Success]: Objective complete: Gather 2 Spirit Herbs
[    9,2s] OBJECTIVE DONE: Build a Qi Conduit (1,7s)
[    9,2s] toast[Success]: Objective complete: Build a Qi Conduit
[    9,2s] toast[Success]: Qi Conduit linked — machines within 8 m get Qi
[    9,2s] placed QiConduit at (342.00, 0.00, 268.00) (ring 0, player 6,0 m away)
[   10,2s] OBJECTIVE DONE: Place a Resource Extractor on an Iron Vein (1,0s)
[   10,2s] toast[Success]: Objective complete: Place a Resource Extractor on an Iron Vein
[   10,2s] placed ResourceExtractor at (332.00, 0.00, 270.00) (ring 0, player 7,0 m away)
[   10,2s] need more ore for Crusher: 8 Iron (have 4)
[   13,8s] OBJECTIVE DONE: Build a Crusher near the conduit (3,6s)
[   13,8s] toast[Success]: Objective complete: Build a Crusher near the conduit
[   13,8s] placed Crusher at (340.00, 0.00, 272.00) (ring 0, player 6,1 m away)
[   13,8s] need more ore for Furnace: 8 Iron (have 2)
[   16,6s] OBJECTIVE DONE: Build a Furnace next to the Crusher (2,8s)
[   16,6s] toast[Success]: Objective complete: Build a Furnace next to the Crusher
[   16,6s] placed Furnace at (344.00, 0.00, 272.00) (ring 0, player 6,1 m away)
[   18,7s] toast[Success]: Spirit Pipe laid: Resource Extractor → Crusher (4 m, 2 Iron)
[   18,7s] toast[Success]: Spirit Pipe laid: Crusher → Furnace (0 m, 1 Iron)
[   18,7s] pipes laid: extractor→crusher=True (4,4 m, 2 ore), crusher→furnace=True (0,3 m, 1 ore); extractor target=True
[   23,2s] meditating (G)
[   35,2s] STUCK near (344.67, 1.00, 262.11) during objective 'Connect the chain with Spirit Pipes' — nudging with a jump
[   36,7s] OBJECTIVE DONE: Connect the chain with Spirit Pipes (20,1s)
[   36,7s] toast[Success]: Objective complete: Connect the chain with Spirit Pipes
[   36,7s] stop meditating (G)
[   41,8s] took 2 ingots from the furnace (Take all)
[   41,8s] OBJECTIVE DONE: Collect 2 Iron Ingots (5,1s)
[   41,8s] toast[Success]: Objective complete: Collect 2 Iron Ingots
[   42,8s] craft attempt: canCraft=True qi=27
[   48,8s] OBJECTIVE DONE: Refine an Iron Marrow Pill (7,0s)
[   48,8s] toast[Success]: Objective complete: Refine an Iron Marrow Pill
[   49,8s] OBJECTIVE DONE: Consume the pill (1,0s)
[   49,8s] toast[Success]: Objective complete: Consume the pill
[   49,8s] used pill → qi 59/100
[   51,9s] meditating (G)
[   63,7s] STUCK near (345.53, 1.00, 262.89) during objective 'Break through to Qi Refinement I' — nudging with a jump
[   64,1s] breakthrough attempt from Mortal
[   64,1s] toast[Success]: Qi Leap unlocked. Press Jump again in mid-air to leap higher.
[   64,1s] OBJECTIVE DONE: Break through to Qi Refinement I (14,3s)
[   64,1s] toast[Success]: Objective complete: Break through to Qi Refinement I
[   64,1s] stop meditating (G)
[   64,3s] toast[Success]: Spirit Gate recognises your cultivation and dissolves.
[   89,6s] toast[Success]: Prison Guard defeated — loot collected
[   94,1s] toast[Success]: Prison Guard defeated — loot collected
[   98,0s] hop onto the 1.2 m step at z=320,8
[   99,2s] hop onto the 1.2 m step at z=321,6
[  100,5s] jump + Qi Leap onto the terrace at z=323,4 (leap unlocked=True)
[  101,8s] OBJECTIVE DONE: Pass the Spirit Gate to the north (37,8s)
[  101,8s] toast[Success]: Objective complete: Pass the Spirit Gate to the north
[  101,8s] toast[Success]: You reached the Jade Terrace.
[  101,8s] FINISHED: completed after 101,8s; objectives 12/12
```
