"""Batch 2: enemy dissolve, spirit orbs, machine glow, qi bolts, flowing lines, ground runes."""
from sglib import *


def world_noise(g, space, scale):
    """Simple Noise over a position folded into 2D (x+y, z+y) so vertical faces vary too."""
    pos = g.node('PositionNode', m_Space=space)
    sp = g.node('SplitNode', {0: (pos, 0)})
    uvw = g.node('CombineNode', {0: g.add((sp, 1), (sp, 2)), 1: g.add((sp, 3), (sp, 2))})
    return (g.node('NoiseNode', {0: (uvw, 6), 1: scale}), 2)


# ---------- Enemy surface: rim silhouette + dissolve on spawn and death ----------
g = Graph('Cultivation/Style', 'lit_clip')
tex = g.prop(X, 'Base Map', '_BaseMap', TEX_EMPTY, isMainTexture=True, useTilingAndOffset=False)
base = g.prop(C, 'Base Colour', '_BaseColor', rgba(1, 1, 1), isMainColor=True, m_ColorMode=0)
smooth = g.prop(F, 'Smoothness', '_Smoothness', 0.4)
metal = g.prop(F, 'Metallic', '_Metallic', 0.0)
emis = g.prop(C, 'Emission', '_EmissionColor', rgba(0, 0, 0), m_ColorMode=1)
rimC = g.prop(C, 'Rim Colour', '_RimColor', rgba(0.22, 0.12, 0.3), m_ColorMode=1)
rimP = g.prop(F, 'Rim Power', '_RimPower', 3.0)
diss = g.prop(F, 'Dissolve', '_Dissolve', 0.0)
dscale = g.prop(F, 'Dissolve Scale', '_DissolveScale', 18.0)
dedge = g.prop(F, 'Dissolve Edge', '_DissolveEdge', 0.08)
ecol = g.prop(C, 'Edge Colour', '_EdgeColor', rgba(2.4, 1.3, 3.4), m_ColorMode=1)
s = g.node('SampleTexture2DNode', {1: tex})
albedo = g.mul((s, 0), base)
noise = world_noise(g, 0, dscale)                     # object space: pattern rides with the body
band = g.smooth(diss, g.add(diss, dedge), noise)      # 0 just past the burn line, 1 well inside
active = g.sat(g.mul(diss, 40.0))                     # no glowing edge while fully solid
edge = g.mul(g.mul(g.sub(1.0, band), active), ecol)
rim = g.mul(g.fresnel(rimP), rimC)
em = g.add(g.add(emis, rim), edge)
g.block('SurfaceDescription.BaseColor', albedo)
g.block('SurfaceDescription.NormalTS')
g.block('SurfaceDescription.Metallic', metal)
g.block('SurfaceDescription.Smoothness', smooth)
g.block('SurfaceDescription.Emission', em)
g.block('SurfaceDescription.Occlusion')
g.block('SurfaceDescription.Alpha', noise)
g.block('SurfaceDescription.AlphaClipThreshold', diss)
g.write('Assets/_Project/Art/Shaders/Style/EnemySurface.shadergraph')

# ---------- Spirit orb: pulsing core, bright rim, gently breathing surface ----------
g = Graph('Cultivation/Style', 'unlit', alpha_mode=ADDITIVE)
base = g.prop(C, 'Essence Colour', '_BaseColor', rgba(0.5, 1.0, 0.8), isMainColor=True, m_ColorMode=0)
coreB = g.prop(F, 'Core Boost', '_CoreBoost', 1.8)
rimB = g.prop(F, 'Rim Boost', '_RimBoost', 3.0)
rimP = g.prop(F, 'Rim Power', '_RimPower', 2.0)
pspd = g.prop(F, 'Pulse Speed', '_PulseSpeed', 2.2)
wamt = g.prop(F, 'Wobble Amount', '_WobbleAmount', 0.04)
wspd = g.prop(F, 'Wobble Speed', '_WobbleSpeed', 3.0)
time = g.time()
posO = g.node('PositionNode', m_Space=0)
nrmO = g.node('NormalVectorNode', m_Space=0)
spo = g.node('SplitNode', {0: (posO, 0)})
wob = g.mul(g.sine(g.add(g.mul(time, wspd), g.mul((spo, 2), 6.0))), wamt)
g.block('VertexDescription.Position', g.add((posO, 0), g.mul((nrmO, 0), wob)))
fres = g.fresnel(rimP)
pulse = g.add(g.mul(g.sine(g.mul(time, pspd)), 0.25), 0.75)
glow = g.add(g.mul(fres, rimB), g.mul(pulse, coreB))
g.block('SurfaceDescription.BaseColor', g.mul(base, glow))
# Additive output is colour x alpha: a 0.35 floor left the orb reading as a dim brown box.
g.block('SurfaceDescription.Alpha', g.sat(g.add(g.mul(fres, 0.6), 0.75)))
g.write('Assets/_Project/Art/Shaders/Style/SpiritOrb.shadergraph')

# ---------- Machine glow: dim at rest, breathing while the machine works ----------
g = Graph('Cultivation/Workshop', 'lit')
base = g.prop(C, 'Base Colour', '_BaseColor', rgba(0.35, 0.9, 0.65), isMainColor=True, m_ColorMode=0)
emis = g.prop(C, 'Emission', '_EmissionColor', rgba(0.35, 1.26, 0.77), m_ColorMode=1)
smooth = g.prop(F, 'Smoothness', '_Smoothness', 0.7)
metal = g.prop(F, 'Metallic', '_Metallic', 0.0)
act = g.prop(F, 'Production Activity', '_Activity', 0.0)
idle = g.prop(F, 'Idle Glow', '_IdleGlow', 0.45)
pspd = g.prop(F, 'Pulse Speed', '_PulseSpeed', 3.2)
pdep = g.prop(F, 'Pulse Depth', '_PulseDepth', 0.35)
rimP = g.prop(F, 'Rim Power', '_RimPower', 2.5)
running = g.add(g.mul(g.sine(g.mul(g.time(), pspd)), pdep), 1.2)
level = g.lerp(idle, running, act)
level = g.add(level, g.mul(g.mul(g.fresnel(rimP), 0.6), act))
g.block('SurfaceDescription.BaseColor', base)
g.block('SurfaceDescription.NormalTS')
g.block('SurfaceDescription.Metallic', metal)
g.block('SurfaceDescription.Smoothness', smooth)
g.block('SurfaceDescription.Emission', g.mul(emis, level))
g.block('SurfaceDescription.Occlusion')
g.write('Assets/_Project/Art/Shaders/Workshop/MachineGlow.shadergraph')

# ---------- Qi bolt: hot core fading to a flickering halo ----------
g = Graph('Cultivation/Effects', 'unlit', alpha_mode=ADDITIVE)
base = g.prop(C, 'Bolt Colour', '_BaseColor', rgba(1.6, 0.6, 2.2), isMainColor=True, m_ColorMode=1)
cpow = g.prop(F, 'Core Power', '_CorePower', 1.6)
fspd = g.prop(F, 'Flicker Speed', '_FlickerSpeed', 28.0)
fres = g.fresnel(1.0)
core = g.power(g.sub(1.0, fres), cpow)
flick = g.add(g.mul(g.sine(g.mul(g.time(), fspd)), 0.15), 1.0)
glow = g.add(g.mul(core, flick), g.mul(fres, 0.4))
g.block('SurfaceDescription.BaseColor', g.mul(base, glow))  # C# already pushes the colour into HDR
g.block('SurfaceDescription.Alpha', g.sat(glow))
g.write('Assets/_Project/Art/Shaders/Effects/QiBolt.shadergraph')

# ---------- Flow line: dashes travelling along a LineRenderer, tinted by vertex colour ----------
g = Graph('Cultivation/Effects', 'unlit', alpha_mode=ALPHA, render_face=FACE_BOTH)
tint = g.prop(C, 'Tint', '_BaseColor', rgba(1, 1, 1), isMainColor=True, m_ColorMode=1)
dcount = g.prop(F, 'Dash Count', '_DashCount', 18.0)
dspd = g.prop(F, 'Dash Speed', '_DashSpeed', 1.5)
minA = g.prop(F, 'Min Alpha', '_MinAlpha', 0.35)
vc = (g.node('VertexColorNode'), 0)
vcs = g.node('SplitNode', {0: vc})
uvs = g.node('SplitNode', {0: (g.node('UVNode'), 0)})
wave = g.sine(g.mul(g.sub(g.mul((uvs, 1), dcount), g.mul(g.time(), dspd)), TWO_PI))
dash = g.smooth(-0.1, 0.5, wave)
col = g.mul(g.mul(vc, tint), g.add(g.mul(dash, 0.6), 1.0))
g.block('SurfaceDescription.BaseColor', col)
g.block('SurfaceDescription.Alpha', g.mul((vcs, 4), g.lerp(minA, 1.0, dash)))
g.write('Assets/_Project/Art/Shaders/Effects/FlowLine.shadergraph')

# QiRune is authored through the live Editor's native node API now. Preserve it
# when regenerating this batch. Rebuild with:
# unity command run_script --file AgentScripts/StyleGraphs.cs --entry StyleGraphs.CreateRune
