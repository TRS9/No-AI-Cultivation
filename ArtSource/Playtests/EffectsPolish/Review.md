# Effects and animation review — 14 September 2026

Claude's native Shader Graphs import without compiler errors. The existing combo,
heavy charge, interaction gestures, flip, roll, fidget and recovery clips remain
connected to the Humanoid controller. Machine motion remains driven by production
state and the Blender-authored pivots.

## Refined in this pass

- Rebuilt **Attack** in Blender with anticipation, contact at 45% / 0.18 seconds,
  follow-through and recovery. The previous sine motion peaked at 22.5% and was
  already returning by the damage event.
- Rebuilt **Meditate** as a four-second breathing loop with softened knees and
  cupped hands. Refined the wrist direction in Attack2, HeavyCharge and HeavyAttack.
- Preserved the rest rig, mesh, collider scale, root-motion settings, all other
  clips, existing state parameters and the imported contact/footstep events.
- Combat now gives imported contact events time to arrive through the entry blend;
  the timer is a fallback. Upper-body overrides yield to rolls, leaps, death,
  recovery, meditation and breakthroughs.
- Rebuilt **QiRune.shadergraph** using native nodes: jade strokes, gold radial
  marks, a slowly rotating petal motif, a local-time ripple, derivative filtering,
  and a fade that does not inadvertently square visibility.
- Replaced the flat rune quad with an 81-vertex surface mesh. It follows nearby
  ground, ignores the owning player, has no collider, and releases its mesh on
  destruction. Terrain sampling is throttled while expansion stays smooth.
- Meditation uses the capsule's actual floor instead of a fixed height offset.
  Reduced mote size/density and corrected upward cone emission (Unity cones emit
  along local Z by default).
- Breakthrough gathers during the crouch, then releases particles and two smaller
  shockwaves with the arm extension. Delayed bursts cancel if the effect owner is
  disabled or dead.

## Reproduction

Blender source: `ArtSource/PrisonAlchemist/add_action_clips.py`. Run on the existing
`PrisonAlchemist.blend` with `-- export Attack Meditate Attack2 HeavyCharge HeavyAttack`.
The export helper retains all other actions and LODs. `-- render` writes pose sheets
without saving or exporting.

Rune source: `AgentScripts/StyleGraphs.cs`, entry `StyleGraphs.CreateRune` through
Unity CLI. The older Python graph batch deliberately preserves this graph now.

Unity review: `AgentScripts/EffectsAnimationReview.cs`. Use the existing protected
`FactoryReview.Begin` entry before its Play Mode captures, then exit Play Mode to
restore the user's save. `Audit` and `RefreshEvents` run in Edit Mode.

## Evidence

- Blender mesh QA: finite sampled poses, no unweighted vertices, at most two bone
  influences, weight-sum error below 0.000001, no horizontal rig translation.
- Unity: eight action clips sampled through Humanoid retargeting; six finite
  deformed poses per clip. PNG sheets are in this folder.
- Final live combo: first and second contact events arrived at approximately 0.20
  seconds, while their animation states were around 46–47% through the clip.
- Live breakthrough captures cover gather/release and verify transient rune cleanup.
- Automated checks cover animator wiring/contact events, full-body layer ownership,
  slope projection, held-rune fading and mesh cleanup. See the final test result
  files for the latest run counts.
- PlayerMovementTests: all 11 passed (12.79 seconds), including heavy attack,
  perfect dodge, backstab/momentum, movement, jump and landing behavior.
- EffectsPolish: both tests passed (9.53 seconds). Live release capture also
  verified cleanup after the later smooth-expansion refinement.

`Meditation-After.png` and `Breakthrough-Live-2.png` show the effects in current game
lighting. This pass validates the Editor; it does not claim a new standalone build.
