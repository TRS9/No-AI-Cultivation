# Shader Graph generator

Authors `.shadergraph` files as JSON from node templates taken from the project's own
working graphs, so every node and slot is structurally identical to ones Unity already
imports. Run from the project root:

    py -3 ArtSource/ShaderGraphGen/extract.py    # node + slot templates  -> Temp/sg/templates.json
    py -3 ArtSource/ShaderGraphGen/extract2.py   # block/property/target  -> Temp/sg/templates2.json
    py -3 ArtSource/ShaderGraphGen/gen.py        # writes the graphs into Assets/_Project/Shaders

`gen.py` asserts that every edge lands on a slot that exists on its node. Regenerating keeps
each graph's asset GUID and property names, so materials keep their values.

Generated: Style/OreVeinSurface, Workshop/QiFlow, Style/PlacementHologram.

Trap: a Vector1 property with `m_FloatType: 1` exports as `Range(0,1)` and clamps scale or
length values the moment a material is edited. The generator forces plain floats.

## Layout (batch 2)

- `sglib.py` — shared library: `Graph(path, kind)` with kinds `lit`, `lit_clip`, `unlit`
  (transparent; `alpha_mode=ADDITIVE`, `render_face=FACE_BOTH`), vertex displacement via
  `block('VertexDescription.Position', ...)`, and helpers (`mul`, `add`, `smooth`, `fresnel`, ...).
- `gen.py` — batch 1: OreVeinSurface, QiFlow, PlacementHologram.
- `gen2.py` — batch 2: EnemySurface (rim + dissolve), SpiritOrb, MachineGlow, QiBolt, FlowLine, QiRune.

Run `extract.py` and `extract2.py` once per session first (they write `Temp/sg/templates*.json`).
When capturing previews, set `ShaderUtil.allowAsyncCompilation = false` or freshly imported
shaders can render nothing.
