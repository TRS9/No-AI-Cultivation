"""Batch 1: ore vein glints, qi flowing through pipes, placement hologram."""
from sglib import *

# ---------- Ore vein: tinted base map + twinkling mineral glints ----------
g = Graph('Cultivation/Style', 'lit')
tex = g.prop(X, 'Base Map', '_BaseMap', TEX_EMPTY, isMainTexture=True, useTilingAndOffset=False)
base = g.prop(C, 'Base Colour', '_BaseColor', rgba(1, 1, 1), isMainColor=True, m_ColorMode=0)
smooth = g.prop(F, 'Smoothness', '_Smoothness', 0.35)
metal = g.prop(F, 'Metallic', '_Metallic', 0.15)
gcol = g.prop(C, 'Glint Colour', '_GlintColor', rgba(2.6, 2.05, 1.15), m_ColorMode=1)
gscale = g.prop(F, 'Glint Scale', '_GlintScale', 48.0)
gthr = g.prop(F, 'Glint Threshold', '_GlintThreshold', 0.66)  # Simple Noise rarely exceeds ~0.8
emis = g.prop(C, 'Emission', '_EmissionColor', rgba(0, 0, 0), m_ColorMode=1)
s = g.node('SampleTexture2DNode', {1: tex})
albedo = g.mul((s, 0), base)
pos = g.node('PositionNode')
sp = g.node('SplitNode', {0: (pos, 0)})
uvw = g.node('CombineNode', {0: g.add((sp, 1), (sp, 2)), 1: g.add((sp, 3), (sp, 2))})
noise = (g.node('NoiseNode', {0: (uvw, 6), 1: gscale}), 2)
speck = g.smooth(gthr, 1.0, noise)
twink = g.sat(g.sine(g.add(g.mul(g.time(), 2.6), g.mul(noise, 37.0))))
light = g.add(g.mul(speck, twink), g.mul(g.fresnel(3.0), 0.18))
em = g.add(g.mul(light, gcol), emis)
g.block('SurfaceDescription.BaseColor', albedo)
g.block('SurfaceDescription.NormalTS')
g.block('SurfaceDescription.Metallic', metal)
g.block('SurfaceDescription.Smoothness', smooth)
g.block('SurfaceDescription.Emission', em)
g.block('SurfaceDescription.Occlusion')
g.write('Assets/_Project/Art/Shaders/Style/OreVeinSurface.shadergraph')

# ---------- Qi flow: generated separately by spirit_pipe_flow.py ----------
# The dedicated generator uses arc-length UVs for curved pipes and transfer-driven flow.
exec(compile((__import__('pathlib').Path(__file__).parent / 'spirit_pipe_flow.py').read_text(), 'spirit_pipe_flow.py', 'exec'))

# ---------- Placement hologram: rim glow + rising scanlines + faint flicker ----------
g = Graph('Cultivation/Style', 'unlit')
base = g.prop(C, 'Tint', '_BaseColor', rgba(0.08, 0.85, 0.45, 0.5), isMainColor=True, m_ColorMode=0)
rimP = g.prop(F, 'Rim Power', '_RimPower', 2.2)
rimB = g.prop(F, 'Rim Boost', '_RimBoost', 1.6)
dens = g.prop(F, 'Scan Density', '_ScanDensity', 7.0)
sspd = g.prop(F, 'Scan Speed', '_ScanSpeed', 1.2)
sstr = g.prop(F, 'Scan Strength', '_ScanStrength', 0.35)
flk = g.prop(F, 'Flicker', '_Flicker', 0.05)
bsp = g.node('SplitNode', {0: base})
fres = g.fresnel(rimP)
pos = g.node('PositionNode')
psp = g.node('SplitNode', {0: (pos, 0)})
time = g.time()
scan = g.mul(g.mul(g.add(g.sine(g.mul(g.sub(g.mul((psp, 2), dens), g.mul(time, sspd)), TWO_PI)), 1.0), 0.5), sstr)
glow = g.add(g.add(g.mul(fres, rimB), scan), 0.65)  # dimmer body so rims and scanlines carry the shape
col = g.mul(base, glow)
# Low facing alpha: a machine is many stacked parts, and 0.45 per layer piled up into a solid block.
facing = g.add(g.add(g.mul(fres, 1.1), 0.18), scan)
alpha = g.sat(g.add(g.mul((bsp, 4), facing), g.mul(g.sine(g.mul(time, 23.0)), flk)))
g.block('SurfaceDescription.BaseColor', col)
g.block('SurfaceDescription.Alpha', alpha)
g.write('Assets/_Project/Art/Shaders/Style/PlacementHologram.shadergraph')
