"""Adds TurnLeft / TurnRight (turn-in-place step) and Pivot (plant-and-turn) clips,
then re-exports the FBX. Runs headless:
  blender -b PrisonAlchemist.blend --python add_turn_clips.py
The clips do not rotate the hips: Unity's Rigidbody owns the root yaw, the clip only
sells the weight shift and foot steps that accompany it."""
import bpy, math, json
from pathlib import Path
SOURCE = Path(__file__).resolve().parent
helper = (SOURCE / 'animate_character.py').read_text().split('rig.animation_data_create()')[0]
exec(compile(helper, 'pose_helpers', 'exec'))
gameplay = (SOURCE / 'animate_gameplay.py').read_text()
# Reuse leg_target from the gameplay script without regenerating its actions.
exec(compile(gameplay.split('def gameplay_pose')[0].split('base_pose=pose')[1], 'leg_target', 'exec'))


def turn_pose(name, t):
    reset_pose()
    s = math.sin(math.pi * t)
    if name in ('TurnLeft', 'TurnRight'):
        side = 1 if name == 'TurnLeft' else -1
        inner, outer = ('Left', 'Right') if side > 0 else ('Right', 'Left')
        relaxed_arms(0, 20)
        # Weight goes onto the outer foot; the inner foot lifts, swings and re-plants.
        hip_offset(-.03 * s)
        leg_target(outer, 0.0, .135)
        leg_target(inner, .12 * math.sin(math.pi * t), .135 + .09 * s)
        turn('Chest', (0, 0, 1), side * 16 * s)
        turn('Head', (0, 0, 1), side * 10 * s)
        turn(inner + 'UpperArm', (0, 0, 1), 14 * s)
        turn(outer + 'UpperArm', (0, 0, 1), -10 * s)
    elif name == 'Pivot':
        # Plant both feet, sink, lean back against the old momentum, push off.
        bend = 24 * s
        relaxed_arms(-6, 30)
        for label in ('Left', 'Right'):
            turn(label + 'UpperLeg', (1, 0, 0), -bend * .6)
            turn(label + 'LowerLeg', (1, 0, 0), bend)
            turn(label + 'Foot', (1, 0, 0), -bend * .4)
        turn('LeftUpperLeg', (0, 1, 0), 12 * s)
        turn('RightUpperLeg', (0, 1, 0), -12 * s)
        turn('Chest', (1, 0, 0), 12 * s)
        turn('Chest', (0, 0, 1), 10 * math.sin(2 * math.pi * t))
        hip_offset(-.07 * s)
    else:
        raise ValueError(name)


definitions = {'TurnLeft': (11, False), 'TurnRight': (11, False), 'Pivot': (10, False)}
rig.animation_data_create()
for name in definitions:
    old = bpy.data.actions.get(name)
    if old:
        bpy.data.actions.remove(old)
clips = json.loads((SOURCE / 'clips.json').read_text())
for name, (end, loop) in definitions.items():
    action = bpy.data.actions.new(name)
    action['prison_alchemist'] = True
    action['loop'] = loop
    action.use_fake_user = True
    rig.animation_data.action = action
    for frame in range(1, end + 1):
        scene.frame_set(frame)
        turn_pose(name, (frame - 1) / (end - 1))
        if name == 'Pivot':
            bpy.context.view_layer.update()
            ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
            floor = min((ev.matrix_world @ v.co).z for v in ev.data.vertices)
            current = (rig.pose.bones['Hips'].bone.matrix_local.to_3x3() @ rig.pose.bones['Hips'].location).z
            hip_offset(current + .002 - floor)
        for pb in rig.pose.bones:
            pb.keyframe_insert(data_path='rotation_quaternion', frame=frame, group=pb.name)
            pb.keyframe_insert(data_path='location', frame=frame, group=pb.name)
    clips[name] = {'start': 1, 'end': end, 'fps': 30, 'loop': loop}
rig.animation_data.action = bpy.data.actions['Idle']
scene.frame_set(1)
(SOURCE / 'clips.json').write_text(json.dumps(clips, indent=2))
print('TURN_CLIPS_ADDED', list(definitions))
exec(compile((SOURCE / 'export_character.py').read_text(), 'export_character', 'exec'))
print('EXPORT_DONE', RESULT['fbx'], RESULT['bytes'])
