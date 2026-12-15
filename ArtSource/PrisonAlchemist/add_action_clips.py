"""Adds the action clips that give each gameplay verb its own body language, then
re-exports the FBX. Runs headless:
  blender -b PrisonAlchemist.blend --python add_action_clips.py -- export
  blender -b PrisonAlchemist.blend --python add_action_clips.py -- render [Clip ...]
`render` does not touch the .blend or FBX: it poses each clip at a handful of phases
and writes side + three-quarter contact sheets to Temp/anim_preview for review.

Clips (layer in PlayerAnimator in brackets):
  Attack2      [upper] left palm strike, the second hit of a combo
  HeavyCharge  [upper] looping wind-up while the attack button is held
  HeavyAttack  [upper] two-stage release of a charged blow
  Interact     [upper] reach out and touch / take
  Mine         [upper] two-handed overhead strike at an ore vein
  DrinkPill    [upper] hand to mouth, head tips back
  Cast         [upper] palm pushed out to set down a machine
  Dodge        [base]  replaces the old crouch with a real forward roll
  QiLeap       [base]  tucked front flip for the mid-air Qi Leap
  Breakthrough [base]  gather into a crouch, then burst upright, arms flung wide
  GetUp        [base]  rise from the face-down Death pose on respawn
  IdleFidget   [base]  look around and rub the neck after standing still

Arms are placed with a two-bone solver whose upper-arm roll keeps the elbow a pure
hinge (a humanoid avatar has no sideways elbow muscle, so anything else would be
lost on import). Upper-body clips blend from and back to the relaxed arm pose, so
the action layer fades in and out without a pop.

Coordinates are armature space: +X is the character's left, -Y is forward, +Z up."""
import bpy, math, json, sys
from pathlib import Path
from mathutils import Vector, Quaternion, Matrix

SOURCE = Path(__file__).resolve().parent
ROOT = SOURCE.parent.parent
helper = (SOURCE / 'animate_character.py').read_text().split('rig.animation_data_create()')[0]
exec(compile(helper, 'pose_helpers', 'exec'))
gameplay = (SOURCE / 'animate_gameplay.py').read_text()
exec(compile(gameplay.split('def gameplay_pose')[0].split('base_pose=pose')[1], 'leg_target', 'exec'))

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ['render']
MODE = ARGS[0]
ONLY = set(ARGS[1:])

UPPER, LOWER = .28, .26   # arm bone lengths from the rig


# --------------------------------------------------------------------------- curves
def ss(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def curve(t, pts):
    """Smooth-stepped piecewise interpolation over [(time, value), ...]."""
    if t <= pts[0][0]:
        return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if t <= b:
            u = ss((t - a) / (b - a)) if b > a else 1.0
            if isinstance(va, tuple):
                return tuple(x + (y - x) * u for x, y in zip(va, vb))
            return va + (vb - va) * u
    return pts[-1][1]


# --------------------------------------------------------------------------- pose math
def posed(name):
    """Armature-space matrix of a pose bone from the current channel values (no depsgraph)."""
    pb = rig.pose.bones[name]
    local = pb.bone.matrix_local @ pb.matrix_basis
    if pb.parent is None:
        return local
    return posed(pb.parent.name) @ pb.parent.bone.matrix_local.inverted() @ local


def rest_frame(name):
    """Where the bone would sit with an identity basis under its current parent pose."""
    pb = rig.pose.bones[name]
    if pb.parent is None:
        return pb.bone.matrix_local.copy()
    return posed(pb.parent.name) @ pb.parent.bone.matrix_local.inverted() @ pb.bone.matrix_local


def side_of(label):
    return 1 if label == 'Left' else -1


def torso(pitch=0, yaw=0, roll=0):
    """pitch + bends forward, yaw + turns to the character's left, roll + leans left."""
    for bone, share in (('Spine', .4), ('Chest', .6)):
        turn(bone, (1, 0, 0), pitch * share)
        turn(bone, (0, 0, 1), yaw * share)
        turn(bone, (0, 1, 0), roll * share)


def look(pitch=0, yaw=0):
    """pitch + nods down, yaw + looks to the character's left."""
    for bone, share in (('Neck', .35), ('Head', .65)):
        turn(bone, (1, 0, 0), pitch * share)
        turn(bone, (0, 0, 1), yaw * share)


def grip(label, curl):
    """Finger curl: 1 = relaxed, 0 = open hand, ~1.9 = fist."""
    side = side_of(label)
    for finger in ('Index', 'Middle', 'Ring', 'Little'):
        for suffix, deg in (('Proximal', 12), ('Intermediate', 16), ('Distal', 8)):
            name = label + finger + suffix
            rig.pose.bones[name].rotation_quaternion = (1, 0, 0, 0)
            turn(name, (0, 0, 1), -side * deg * curl)


def hand_flex(label, deg):
    """+ curls the palm in, - bends the hand back (palm strike)."""
    if deg:
        turn(label + 'Hand', (0, 0, 1), -side_of(label) * deg)


def solve_arm(label, target, pole):
    """Places the wrist at `target` with the elbow toward `pole`; elbow stays a hinge."""
    up = rig.pose.bones[label + 'UpperArm']
    lo = rig.pose.bones[label + 'LowerArm']
    up.rotation_quaternion = (1, 0, 0, 0)
    lo.rotation_quaternion = (1, 0, 0, 0)
    frame = rest_frame(label + 'UpperArm')
    S = frame.translation.copy()
    T = Vector(target)
    v = T - S
    d = max(abs(UPPER - LOWER) + .02, min(UPPER + LOWER - .004, v.length))
    x = v.normalized()
    n = Vector(pole)
    n = n - x * n.dot(x)
    n = n.normalized() if n.length > 1e-5 else Vector((0, 0, -1))
    cos_a = (UPPER * UPPER + d * d - LOWER * LOWER) / (2 * UPPER * d)
    sin_a = math.sqrt(max(0.0, 1 - cos_a * cos_a))
    E = S + x * (UPPER * cos_a) + n * (UPPER * sin_a)
    W = S + x * d
    u = (E - S).normalized()
    w = (W - E).normalized()
    f = w - u * w.dot(u)
    f = f.normalized() if f.length > 1e-4 else -n
    to_local = frame.to_3x3().inverted()
    # The rest flexion direction (anatomical forward) expressed in the bone's own frame.
    a0 = Vector((0, 1, 0))
    f0 = up.bone.matrix_local.to_3x3().inverted() @ Vector((0, -1, 0))
    f0 = (f0 - a0 * f0.dot(a0)).normalized()
    a1 = (to_local @ u).normalized()
    f1 = to_local @ f
    f1 = (f1 - a1 * f1.dot(a1)).normalized()
    M0 = Matrix((a0, f0, a0.cross(f0))).transposed()
    M1 = Matrix((a1, f1, a1.cross(f1))).transposed()
    up.rotation_quaternion = (M1 @ M0.transposed()).to_quaternion()
    lower_dir = (rest_frame(label + 'LowerArm').to_3x3().inverted() @ w).normalized()
    lo.rotation_quaternion = Vector((0, 1, 0)).rotation_difference(lower_dir)


def arm(label, weight, target, pole):
    """Blends the current (relaxed) arm toward the solved reach by `weight`."""
    if weight <= 0:
        return
    bones = [rig.pose.bones[label + part] for part in ('UpperArm', 'LowerArm')]
    before = [b.rotation_quaternion.copy() for b in bones]
    solve_arm(label, target, pole)
    for b, q0 in zip(bones, before):
        q1 = b.rotation_quaternion.copy()
        if q0.dot(q1) < 0:
            q1.negate()
        b.rotation_quaternion = q0.slerp(q1, min(1.0, weight))


def shoulder(label):
    return rest_frame(label + 'UpperArm').translation.copy()


def legs_bend(label, flex, knee, foot=None):
    """flex - swings the thigh forward, knee + folds the shin back."""
    turn(label + 'UpperLeg', (1, 0, 0), flex)
    turn(label + 'LowerLeg', (1, 0, 0), knee)
    turn(label + 'Foot', (1, 0, 0), -knee * .4 if foot is None else foot)


REST_WRIST = {'Left': (.33, -.03, .99), 'Right': (-.33, -.03, .99)}


def mirror(p):
    return (-p[0], p[1], p[2])


def solve_leg(label, target, pole):
    """3D planted ankle target with an anatomical knee hinge for Humanoid export."""
    upper = rig.pose.bones[label + 'UpperLeg']
    lower = rig.pose.bones[label + 'LowerLeg']
    upper.rotation_quaternion = lower.rotation_quaternion = Quaternion()
    frame = rest_frame(upper.name)
    start = frame.translation
    a, b = upper.bone.length, lower.bone.length
    v = Vector(target) - start
    d = max(abs(a-b)+.006, min(a+b-.004, v.length))
    direction = v.normalized()
    bend = Vector(pole) - direction * Vector(pole).dot(direction)
    bend.normalize()
    c = (a*a + d*d - b*b)/(2*a*d)
    knee = start + a*c*direction + a*math.sqrt(max(0,1-c*c))*bend
    ankle = start + direction*d
    u, w = (knee-start).normalized(), (ankle-knee).normalized()
    flex = (w-u*w.dot(u)).normalized()
    rest_axis = Vector((0,1,0))
    # Knees flex backward (+Y); using the elbow direction twists the thigh 180 degrees.
    rest_flex = upper.bone.matrix_local.to_3x3().inverted() @ Vector((0,1,0))
    rest_flex = (rest_flex-rest_axis*rest_flex.dot(rest_axis)).normalized()
    local = frame.to_3x3().inverted()
    axis, f = (local@u).normalized(), (local@flex).normalized()
    source = Matrix((rest_axis,rest_flex,rest_axis.cross(rest_flex))).transposed()
    dest = Matrix((axis,f,axis.cross(f))).transposed()
    upper.rotation_quaternion = (dest@source.transposed()).to_quaternion()
    lower.rotation_quaternion = Vector((0,1,0)).rotation_difference((rest_frame(lower.name).to_3x3().inverted()@w).normalized())


def orient_foot(label, heading=0, pitch=0):
    pb = rig.pose.bones[label+'Foot']
    world = Quaternion((0,0,1), math.radians(heading)) @ Quaternion((1,0,0),math.radians(pitch)) @ pb.bone.matrix_local.to_quaternion()
    pb.rotation_quaternion = rest_frame(pb.name).to_quaternion().inverted() @ world


def seated_pose(t):
    breath = math.sin(2*math.pi*t)
    hip_offset(-.74)
    for label in ('Left','Right'):
        s = side_of(label)
        solve_leg(label, (-s*.13,-.35,.17 if s>0 else .12), (s, .15, .1))
        orient_foot(label, -s*78, -3)
    torso(pitch=1.0 + .6*breath)
    look(pitch=7 + .45*breath)
    # Hands rest loosely above the crossed shins; no unsupported arm extension.
    arm('Left', 1, (.12,-.27,.45+.007*breath), (1,.1,-.5))
    arm('Right', 1, (-.12,-.27,.41+.007*breath), (-1,.1,-.5))
    for label in ('Left','Right'):
        grip(label,.35);hand_flex(label,12)


def locomotion_pose(name,t):
    run = name == 'Run'
    phase = 2*math.pi*t
    stance, span = (.42,.92) if run else (.62,.76)
    # Compression after contact; rise over the support leg and at push-off.
    hip_offset(-.14-.032*math.sin(2*phase) if run else -.10+.012*math.cos(2*phase-1.2))
    hips=rig.pose.bones['Hips']
    offset=Vector((.012 if run else .018,0,0))*math.sin(phase)
    hips.location += hips.bone.matrix_local.to_3x3().inverted()@offset
    turn('Hips',(0,0,1),(3 if run else 3.5)*math.sin(phase))
    turn('Hips',(0,1,0),1.5*math.sin(phase))
    torso(pitch=8 if run else 2, yaw=-(6 if run else 5)*math.sin(phase), roll=-math.sin(phase))
    look(pitch=-4 if run else -1, yaw=2*math.sin(phase))
    for s,label in ((1,'Left'),(-1,'Right')):
        p=(t+(0 if s>0 else .5))%1
        if p < stance:
            u=p/stance
            y=-span/2+span*u
            heel=ss((u-.72)/.28)
            z=.135+.045*heel
            pitch=curve(u,[(0,4 if run else -9),(.16,0),(.7,0),(1,18)])
        else:
            u=(p-stance)/(1-stance)
            # Continuous backward foot velocity at lift-off and contact avoids
            # the old abrupt stop at both ends of the swing arc.
            velocity=span/stance*(1-stance)
            y=(2*u**3-3*u*u+1)*span/2+(u**3-2*u*u+u)*velocity+(-2*u**3+3*u*u)*(-span/2)+(u**3-u*u)*velocity
            z=.135+(.31 if run else .13)*math.sin(math.pi*u)**1.2+.045*(1-u)**2
            pitch=curve(u,[(0,18),(.38,4),(.75,-5),(1,4 if run else -9)])
        target=Vector((s*.115,y,z))
        solve_leg(label,target,(0,-1,0))
        # Contact must be reachable by the actual bones, not corrected by stretching
        # or hidden by foot IK in Unity. Check all baked frames on export.
        if p < stance and (posed(label+'Foot').translation-target).length > .012:
            raise RuntimeError(f'{name} {label} ankle cannot reach the planted contact at phase {p:.3f}')
        orient_foot(label, s*3, pitch)
        # A simple anatomical shoulder swing preserves its roll on Humanoid
        # retargeting. Wrist IK near the hip can choose a flipped elbow plane.
        for part in ('UpperArm','LowerArm'):
            rig.pose.bones[label+part].rotation_quaternion=Quaternion()
        turn(label+'UpperArm',(0,1,0),s*82)
        turn(label+'UpperArm',(0,0,1),s*(28 if run else 17)*math.cos(2*math.pi*p))
        turn(label+'LowerArm',(0,0,1),-s*((78+8*math.sin(2*math.pi*p)) if run else (18+5*math.sin(2*math.pi*p))))
        grip(label,1.6 if run else .8)


# --------------------------------------------------------------------------- clips
def action_pose(name, t):
    reset_pose()
    relaxed_arms(0, 12)
    if name == 'Attack':
        # Right palm: chamber, fast release, contact exactly at the gameplay event
        # (45% / 0.18 s), then follow through and settle. No early sine-wave peak.
        yaw = curve(t, [(0, 0), (.22, -16), (.45, 23), (.62, 20), (1, 0)])
        torso(pitch=curve(t, [(0, 0), (.22, -3), (.45, 8), (.65, 6), (1, 0)]), yaw=yaw)
        look(yaw=-.75 * yaw)
        weight = curve(t, [(0, 0), (.16, 1), (.65, 1), (1, 0)])
        arm('Right', weight,
            curve(t, [(0, REST_WRIST['Right']), (.22, (-.23, .08, 1.14)),
                      (.45, (-.08, -.57, 1.36)), (.6, (-.07, -.53, 1.35)),
                      (1, REST_WRIST['Right'])]), (-1, .3, -.7))
        arm('Left', weight, (.18, -.22, 1.24), (1, .3, -1))
        grip('Right', curve(t, [(0, 1), (.22, 1.5), (.42, .12), (.65, .12), (1, 1)]))
        hand_flex('Right', curve(t, [(0, 0), (.22, 0), (.45, 48), (.65, 38), (1, 0)]))
    elif name == 'Meditate':
        seated_pose(t)
    elif name in ('Walk','Run'):
        locomotion_pose(name,t)
    elif name == 'Attack2':
        yaw = curve(t, [(0, 0), (.28, 18), (.45, -26), (.65, -22), (1, 0)])
        torso(pitch=curve(t, [(0, 0), (.45, 8), (1, 0)]), yaw=yaw)
        look(yaw=-.8 * yaw)
        arm('Left', curve(t, [(0, 0), (.15, 1), (.7, 1), (1, 0)]),
            curve(t, [(0, REST_WRIST['Left']), (.28, (.20, .20, 1.10)), (.45, (.06, -.50, 1.36)),
                      (.62, (.08, -.46, 1.34)), (1, REST_WRIST['Left'])]), (.8, .4, -1))
        arm('Right', curve(t, [(0, 0), (.25, .8), (.75, .8), (1, 0)]), (-.15, -.25, 1.28), (-1, .3, -1))
        grip('Left', curve(t, [(0, 1), (.3, 1.4), (.42, .1), (.7, .1), (1, 1)]))
        grip('Right', curve(t, [(0, 1), (.25, 1.6), (.75, 1.6), (1, 1)]))
        hand_flex('Left', curve(t, [(0, 0), (.3, 0), (.45, 48), (.7, 38), (1, 0)]))
    elif name == 'HeavyCharge':
        p = 2 * math.pi * t
        yaw = -32 + 2 * math.sin(p)
        torso(pitch=-5 + 1.5 * math.sin(2 * p), yaw=yaw)
        look(pitch=4, yaw=-.8 * yaw)
        shake = (.006 * math.sin(6 * p), .006 * math.cos(6 * p), .005 * math.sin(9 * p))
        # Right fist chambered at the hip, elbow driven back.
        arm('Right', 1, (-.24 + shake[0], .16 + shake[1], 1.10 + shake[2]), (-.3, 1, -.2))
        arm('Left', 1, (.12 - shake[0], -.52, 1.34 + .01 * math.sin(2 * p)), (1, .2, -1))
        grip('Right', 1.9)
        grip('Left', .2)
        hand_flex('Left', 45)
    elif name == 'HeavyAttack':
        yaw = curve(t, [(0, -32), (.14, -36), (.32, 26), (.55, 22), (1, 0)])
        torso(pitch=curve(t, [(0, -5), (.14, -7), (.32, 14), (.55, 12), (1, 0)]), yaw=yaw)
        look(pitch=curve(t, [(0, 4), (.32, 0)]), yaw=-.8 * yaw)
        weight = curve(t, [(0, 1), (.6, 1), (1, 0)])
        arm('Right', weight, curve(t, [(0, (-.24, .16, 1.10)), (.14, (-.25, .20, 1.08)), (.32, (-.02, -.62, 1.36)),
                                       (.55, (-.03, -.58, 1.34)), (1, REST_WRIST['Right'])]),
            curve(t, [(0, (-.3, 1, -.2)), (.14, (-.3, 1, -.2)), (.3, (-1, .4, -.6))]))
        arm('Left', weight, curve(t, [(0, (.12, -.52, 1.34)), (.14, (.12, -.50, 1.32)), (.32, (.26, .12, 1.12)),
                                      (.55, (.26, .10, 1.12)), (1, REST_WRIST['Left'])]), (1, .3, -1))
        grip('Right', curve(t, [(0, 1.9), (.2, 1.9), (.3, .1), (.6, .1), (1, 1)]))
        grip('Left', curve(t, [(0, .2), (.3, 1.5), (1, 1)]))
        hand_flex('Right', curve(t, [(0, 0), (.2, 0), (.32, 55), (.6, 40), (1, 0)]))
        hand_flex('Left', curve(t, [(0, 45), (.3, 0)]))
    elif name == 'Interact':
        torso(pitch=curve(t, [(0, 0), (.45, 10), (1, 0)]), yaw=curve(t, [(0, 0), (.45, 8), (1, 0)]))
        look(pitch=curve(t, [(0, 0), (.45, 12), (1, 0)]))
        arm('Right', curve(t, [(0, 0), (.2, 1), (.7, 1), (1, 0)]),
            curve(t, [(0, REST_WRIST['Right']), (.42, (-.10, -.52, 1.18)), (.62, (-.10, -.50, 1.18)),
                      (1, REST_WRIST['Right'])]), (-1, .5, -1))
        grip('Right', curve(t, [(0, 1), (.35, .1), (.55, 1.3), (1, 1)]))
        hand_flex('Right', curve(t, [(0, 0), (.42, -20), (.62, 10), (1, 0)]))
    elif name == 'Mine':
        torso(pitch=curve(t, [(0, 0), (.35, -12), (.5, 28), (.62, 26), (1, 0)]))
        look(pitch=curve(t, [(0, 0), (.35, -10), (.5, 12), (1, 0)]))
        weight = curve(t, [(0, 0), (.12, 1), (.75, 1), (1, 0)])
        for label in ('Left', 'Right'):
            s = side_of(label)
            wrist = curve(t, [(0, REST_WRIST['Left']), (.35, (.10, .02, 1.98)), (.5, (.08, -.52, .98)),
                              (.62, (.08, -.50, 1.0)), (1, REST_WRIST['Left'])])
            pole = curve(t, [(0, (1, .3, -1)), (.3, (1, -.3, 0)), (.45, (1, .3, -.3)), (1, (1, .3, -1))])
            arm(label, weight, wrist if s > 0 else mirror(wrist), pole if s > 0 else mirror(pole))
            grip(label, curve(t, [(0, 1), (.2, 1.8), (.75, 1.8), (1, 1)]))
    elif name == 'DrinkPill':
        torso(pitch=curve(t, [(0, 0), (.45, -5), (.7, -5), (1, 0)]))
        look(pitch=curve(t, [(0, 0), (.3, 0), (.45, -22), (.65, -22), (.85, 0)]))
        arm('Right', curve(t, [(0, 0), (.15, 1), (.75, 1), (1, 0)]),
            curve(t, [(0, REST_WRIST['Right']), (.35, (-.04, -.16, 1.70)), (.62, (-.04, -.15, 1.72)),
                      (1, REST_WRIST['Right'])]), (-1, .2, -.6))
        grip('Right', curve(t, [(0, 1), (.2, 1.4), (.8, 1.4), (1, 1)]))
        hand_flex('Right', curve(t, [(0, 0), (.35, 60), (.62, 70), (1, 0)]))
    elif name == 'Cast':
        torso(pitch=curve(t, [(0, 0), (.38, 12), (.6, 10), (1, 0)]))
        look(pitch=curve(t, [(0, 0), (.38, 14), (1, 0)]))
        weight = curve(t, [(0, 0), (.2, 1), (.72, 1), (1, 0)])
        arm('Right', weight, curve(t, [(0, REST_WRIST['Right']), (.38, (-.12, -.56, 1.02)), (.6, (-.12, -.54, 1.0)),
                                       (1, REST_WRIST['Right'])]), (-1, .4, -.8))
        arm('Left', weight, curve(t, [(0, REST_WRIST['Left']), (.38, (.05, -.24, 1.32)), (.6, (.05, -.24, 1.32)),
                                      (1, REST_WRIST['Left'])]), (1, .3, -1))
        hand_flex('Right', curve(t, [(0, 0), (.38, -50), (.6, -45), (1, 0)]))
        hand_flex('Left', curve(t, [(0, 0), (.38, 30), (.6, 30), (1, 0)]))
        grip('Right', curve(t, [(0, 1), (.3, .05), (.65, .05), (1, 1)]))
        grip('Left', curve(t, [(0, 1), (.3, .4), (.65, .4), (1, 1)]))
    elif name == 'Dodge':
        # Forward roll: the hips pitch through a full turn around a tucked body; the
        # floor clamp in the export loop keeps the rolling back on the ground.
        # The spin overshoots a full turn so the chest comes out over the feet, not
        # sitting back on the heels.
        tuck = curve(t, [(0, 0), (.15, 1), (.7, 1), (1, .25)])
        turn('Hips', (1, 0, 0), curve(t, [(0, 0), (.12, 25), (.62, 330), (.82, 385), (1, 368)]))
        for label in ('Left', 'Right'):
            legs_bend(label, -100 * tuck, 125 * tuck, -20 * tuck)
        torso(pitch=35 * tuck)
        look(pitch=35 * tuck)
        reset_arms()
        relaxed_arms(-30 * tuck, 12 + 80 * tuck)
    elif name == 'QiLeap':
        tuck = curve(t, [(0, .1), (.2, 1), (.6, 1), (.85, 0), (1, 0)])
        turn('Hips', (1, 0, 0), curve(t, [(0, 0), (.12, -10), (.75, 360), (1, 360)]))
        hip_offset(.12 * tuck)
        for label in ('Left', 'Right'):
            legs_bend(label, -8 - 92 * tuck, 14 + 106 * tuck)
        torso(pitch=-3 + 33 * tuck)
        look(pitch=25 * tuck)
        reset_arms()
        relaxed_arms(-12 - 30 * tuck, 38 + 60 * tuck)
    elif name == 'Breakthrough':
        hip_offset(curve(t, [(0, 0), (.28, -.20), (.42, -.20), (.52, 0), (1, 0)]))
        for label in ('Left', 'Right'):
            leg_target(label, 0.0, .135)
        torso(pitch=curve(t, [(0, 0), (.28, 22), (.42, 24), (.55, -14), (.8, -12), (1, 0)]))
        look(pitch=curve(t, [(0, 0), (.28, 18), (.42, 18), (.55, -22), (.8, -18), (1, 0)]))
        weight = curve(t, [(0, 0), (.12, 1), (.88, 1), (1, 0)])
        wrist = curve(t, [(0, REST_WRIST['Left']), (.28, (-.06, -.30, 1.06)), (.42, (-.07, -.30, 1.05)),
                          (.55, (.62, -.05, 1.98)), (.8, (.60, -.05, 1.95)), (1, REST_WRIST['Left'])])
        pole = curve(t, [(0, (1, .5, -1)), (.42, (1, .5, -1)), (.55, (1, 0, -.5)), (1, (1, .3, -1))])
        arm('Left', weight, wrist, pole)
        arm('Right', weight, mirror(wrist), mirror(pole))
        for label in ('Left', 'Right'):
            grip(label, curve(t, [(0, 1), (.28, 1.8), (.5, 0), (.8, 0), (1, 1)]))
            hand_flex(label, curve(t, [(0, 0), (.5, 0), (.55, -20), (.8, -20), (1, 0)]))
    elif name == 'GetUp':
        # Starts on Death's last frame (face down) and pushes up through a kneel.
        turn('Hips', (1, 0, 0), curve(t, [(0, 82), (.3, 70), (.55, 40), (.8, 8), (1, 0)]))
        legs_bend('Left', curve(t, [(0, 0), (.3, -75), (.55, -120), (.8, -40), (1, 0)]),
                  curve(t, [(0, 0), (.3, 90), (.55, 95), (.8, 50), (1, 0)]))
        legs_bend('Right', curve(t, [(0, 0), (.3, -75), (.55, -45), (.8, -30), (1, 0)]),
                  curve(t, [(0, 0), (.3, 90), (.55, 90), (.8, 50), (1, 0)]))
        torso(pitch=curve(t, [(0, 15), (.3, 5), (.55, 10), (.8, 5), (1, 0)]))
        look(pitch=curve(t, [(0, 12), (.3, -25), (.55, -8), (1, 0)]))
        reset_arms()
        relaxed_arms(0, curve(t, [(0, 15), (.3, 12), (1, 12)]))
        weight = curve(t, [(0, 0), (.3, 1), (.55, .6), (.8, 0)])
        for label in ('Left', 'Right'):
            s = side_of(label)
            arm(label, weight, shoulder(label) + Vector((s * .06, -.08, -.50)), (s * .3, .6, 0))
    elif name == 'IdleFidget':
        yaw = curve(t, [(0, 0), (.12, 0), (.3, 38), (.42, 38), (.58, -30), (.72, -30), (.9, 0)])
        look(pitch=curve(t, [(0, 0), (.3, -4), (.58, 6), (.72, 14), (.9, 0)]), yaw=yaw)
        torso(pitch=curve(t, [(0, 0), (.6, 3), (1, 0)]), yaw=.3 * yaw)
        rub = curve(t, [(0, 0), (.5, 0), (.62, 1), (.82, 1), (.95, 0)])
        wobble = .03 * math.sin(12 * math.pi * t) * rub
        arm('Right', rub, (-.05 + wobble, .12, 1.62), (-1, -.3, .6))
        grip('Right', curve(t, [(0, 1), (.55, .8), (.85, .8), (1, 1)]))
    else:
        raise ValueError(name)


def reset_arms():
    """Clears arms and fingers so relaxed_arms can be re-applied with other parameters."""
    for pb in rig.pose.bones:
        if pb.name.startswith(('Left', 'Right')) and 'Leg' not in pb.name and 'Foot' not in pb.name \
                and 'Toes' not in pb.name:
            pb.rotation_quaternion = (1, 0, 0, 0)


DEFINITIONS = {
    'Walk': (29, True), 'Run': (23, True),
    'Attack': (13, False), 'Meditate': (121, True),
    'Attack2': (13, False), 'HeavyCharge': (31, True), 'HeavyAttack': (16, False),
    'Interact': (15, False), 'Mine': (21, False), 'DrinkPill': (24, False), 'Cast': (18, False),
    'Dodge': (11, False), 'QiLeap': (18, False), 'Breakthrough': (45, False),
    'GetUp': (31, False), 'IdleFidget': (61, False),
}
FLOOR_CLAMP = {'Dodge', 'GetUp', 'Meditate'}


def clamp_to_floor():
    bpy.context.view_layer.update()
    ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
    floor = min((ev.matrix_world @ v.co).z for v in ev.data.vertices)
    current = (rig.pose.bones['Hips'].bone.matrix_local.to_3x3() @ rig.pose.bones['Hips'].location).z
    hip_offset(current + .002 - floor)


def selected():
    return [n for n in DEFINITIONS if not ONLY or n in ONLY]


# --------------------------------------------------------------------------- render
def render_sheets():
    import numpy as np
    out = ROOT / 'Temp' / 'anim_preview'
    out.mkdir(parents=True, exist_ok=True)
    if rig.animation_data:
        rig.animation_data.action = None
    for name in ('Cube', 'PrisonAlchemist_Medium', 'PrisonAlchemist_Far'):
        ob = bpy.data.objects.get(name)
        if ob:
            ob.hide_render = True
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'MATERIAL'
    scene.display.shading.show_shadows = False
    scene.render.resolution_x, scene.render.resolution_y = 220, 300
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = 'PNG'
    cam = bpy.data.objects.new('PreviewCam', bpy.data.cameras.new('PreviewCam'))
    scene.collection.objects.link(cam)
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 2.5
    scene.camera = cam
    views = [((4.0, 0, 1.0)), ((2.6, -3.2, 1.6))]   # side (facing right of frame), three-quarter front
    tmp = out / '_frame.png'
    for name in selected():
        phases = [i / 7 for i in range(8)]
        rows = []
        for view in views:
            cam.location = Vector(view)
            cam.rotation_euler = (Vector((0, 0, .95)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
            tiles = []
            for t in phases:
                action_pose(name, t)
                if name in FLOOR_CLAMP:
                    clamp_to_floor()
                bpy.context.view_layer.update()
                scene.render.filepath = str(tmp)
                bpy.ops.render.render(write_still=True)
                img = bpy.data.images.load(str(tmp), check_existing=False)
                w, h = img.size
                px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
                bpy.data.images.remove(img)
                tiles.append(px)
            rows.append(np.concatenate(tiles, axis=1))
        sheet = np.concatenate(rows[::-1], axis=0)   # pixel rows are bottom-up
        h, w = sheet.shape[:2]
        image = bpy.data.images.new(name + '_sheet', w, h, alpha=True)
        image.pixels = sheet.ravel().tolist()
        image.filepath_raw = str(out / (name + '.png'))
        image.file_format = 'PNG'
        image.save()
        bpy.data.images.remove(image)
        print('SHEET', name, out / (name + '.png'))


# --------------------------------------------------------------------------- export
def export_clips():
    rig.animation_data_create()
    clips = json.loads((SOURCE / 'clips.json').read_text())
    for name in selected():
        old = bpy.data.actions.get(name)
        if old:
            bpy.data.actions.remove(old)
    for name in selected():
        end, loop = DEFINITIONS[name]
        action = bpy.data.actions.new(name)
        action['prison_alchemist'] = True
        action['loop'] = loop
        action.use_fake_user = True
        rig.animation_data.action = action
        for frame in range(1, end + 1):
            scene.frame_set(frame)
            action_pose(name, (frame - 1) / (end - 1))
            if name in FLOOR_CLAMP:
                clamp_to_floor()
            for pb in rig.pose.bones:
                pb.keyframe_insert(data_path='rotation_quaternion', frame=frame, group=pb.name)
                pb.keyframe_insert(data_path='location', frame=frame, group=pb.name)
        clips[name] = {'start': 1, 'end': end, 'fps': 30, 'loop': loop}
    rig.animation_data.action = bpy.data.actions['Idle']
    scene.frame_set(1)
    (SOURCE / 'clips.json').write_text(json.dumps(clips, indent=2))
    print('ACTION_CLIPS_ADDED', selected())
    exec(compile((SOURCE / 'export_character.py').read_text(), 'export_character', 'exec'), globals())
    print('EXPORT_DONE', RESULT['fbx'], RESULT['bytes'])


if MODE == 'render':
    render_sheets()
elif MODE == 'export':
    export_clips()
else:
    raise SystemExit('mode must be render or export')
