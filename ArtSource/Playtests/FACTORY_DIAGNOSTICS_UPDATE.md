# Factory diagnostics — 12 September 2026

The Unity CLI and Pipeline connection are working against this project's live Unity 6000.3.8f1 Editor. Auto-tick, compilation, test execution, preview scripts and screenshots were exercised through the CLI.

## Changes

- The Spirit Sense dashboard counts only running batches in its production estimate. It uses the paid-for batch's recipe and duration, so selecting a different recipe does not change the displayed output before that batch finishes. Waiting, unpowered and output-blocked machines contribute no production estimate.
- Dashboard, inspection panel and machine lamps share production-state evaluation. Output blockage is detected before starting a batch as well as after completion. Ingredient checks combine repeated rows for the same item.
- Unpowered machines distinguish missing network coverage from an insufficient Qi supply. Messages suggest the relevant remedy rather than always asking for another conduit.
- The dashboard shows stored Qi, passive regeneration, current machine consumption, and exploring/meditating balances. Values describe current consumption and change as machines start or stop; they are not a guarantee that every configured machine can run simultaneously.
- The card has a bounded, scrollable body, wrapped text, readable colors and machine coordinates in its warnings. Production estimates are explicitly labeled as capacity rather than measured throughput. Extractors and transport are excluded from those figures.
- Removed unsupported status-symbol decorations from the machine inspector.

## Verification

- Compilation completed without C# errors through `unity command recompile`.
- **38/38 Play Mode tests passed**, including two new factory diagnostics regressions and the existing travel, save, inventory, alchemy and movement checks. Evidence: `Factory-Diagnostics-PlayMode.xml` (12:39:24–12:42:04 UTC).
- A protected live preview placed six objects using the normal placement validator: one conduit and five crushers. Two supplied crushers ran without opening their inspectors. The dashboard showed 90 Iron Powder/min capacity, 1.2 Qi/s consumption, and a neutral exploring balance at Qi Refinement I.
- After the supplied batches finished, the dashboard changed to zero production and identified the empty inputs. Full-output and disconnected machines had distinct warnings. The bottom warning remained within the card after scrolling.
- Screenshots: `Factory-Dashboard-Running.png`, `Factory-Dashboard-Overview.png`, `Factory-Dashboard-Bottlenecks.png`.
- The original save was restored byte-for-byte after the preview (SHA-256 `155A87025FF3D6154C3AF593D90B197CAD001BFA16E26D2CC3E22CE46259D1BB`). Test placement and resources were not retained.
- Windows standalone build succeeded: `Builds/FactoryUpdate/PrisonRealm.exe`, 602,753,388 bytes total build size, 80.3 seconds, zero errors and 12 warnings. The warnings concern existing shaders and the intentionally unconfigured Pipeline runtime server; Editor CLI control works. This executable was built but not separately playtested; gameplay and visual checks above ran in the Editor. Keep the executable with its accompanying build files.

## Next development priorities

1. Make the Grotto a purposeful workshop destination: a short arrival objective, a clearly marked return portal and a small production goal that rewards the trip. Its travel recovery is tested; the destination still needs authored gameplay.
2. Run a timed fresh-game route through extraction, crushing, smelting, pill crafting and breakthrough. Tune costs and waiting times from that run, including the vein-versus-extractor interaction.
3. Profile a larger connected factory before changing tree density or factory update rates. Current production estimates are not a performance benchmark.
4. Add an animated guard and a readable second attack pattern after the core resource loop is paced well.

The scene-reload EventSystem/control-scheme warnings from the previous pass remain a separate cleanup item. This pass does not claim to resolve them.
