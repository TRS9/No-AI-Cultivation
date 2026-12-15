using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using CultivationGame.Core;
using CultivationGame.Player;

namespace CultivationGame.Editor
{
    public static class CharacterGameplaySetup
    {
        [Serializable] private class Swatch { public string name; public float r, g, b; }
        [Serializable] private class Palette { public Swatch[] swatches; }
        private const string Folder = PrisonAlchemistSetup.Folder;

        [MenuItem("Tools/Cultivation/Character/Apply Gameplay Polish")]
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            PrisonAlchemistSetup.ConfigureImport();
            ConfigureClipEvents();
            ConfigurePalette();
            ConfigureBuildingPreview();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerLocomotion>();
            Undo.RecordObject(player, "Tune player locomotion");
            player.moveSpeed = 1.8f; player.sprintSpeed = 4.8f;
            player.acceleration = 22; player.braking = 45; player.airAcceleration = 7;
            player.jumpForce = 6; player.fallGravityMultiplier = 2; player.jumpCutMultiplier = .55f;
            player.stepHeight = .48f; player.groundSnapDistance = .5f; player.walkableSlopeCos = .65f;
            player.hardLandingSpeed = 9f; player.hardLandingLockout = .22f; player.maxLandingSpeed = 14f;
            player.turnInPlaceAngle = 100f; player.pivotAngle = 130f; player.pivotMinSpeed = 2.5f; player.qiLeapForce = 6.5f;
            player.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var health = player.GetComponent<HealthSystem>() ?? Undo.AddComponent<HealthSystem>(player.gameObject);
            var combat = player.GetComponent<PlayerCombatController>() ?? Undo.AddComponent<PlayerCombatController>(player.gameObject);
            combat.healthSystem = health; combat.playerStats = player.GetComponent<PlayerStats>();
            combat.dodgeDistance = 2.8f; combat.dodgeDuration = .33f; combat.dodgeCooldown = .6f; combat.dodgeStaminaCost = 20f;
            combat.dodgeInvulnerableStart = .04f; combat.dodgeInvulnerableEnd = .26f;
            combat.attackRadius = 1.6f; combat.attackForwardOffset = 1.1f; combat.attackCooldown = .5f;
            combat.attackImpactDelay = .18f; combat.attackDuration = .36f; combat.attackArc = 110f;
            combat.hitKnockback = 3f; combat.hitInvulnerability = .35f;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            combat.enemyLayer = enemyLayer >= 0 ? (1 << enemyLayer) : ~0;
            var input = player.GetComponent<PlayerInput>();
            combat.attackAction = ActionReference(input.actions.FindAction("Player/Attack"), "Attack");
            combat.dodgeAction = ActionReference(input.actions.FindAction("Player/Crouch"), "Dodge");
            PrisonAlchemistSetup.InstallVisual();
            var visual = player.animator.gameObject;
            combat.animator = player.animator;
            if (visual.GetComponent<PlayerAnimationDriver>() == null) Undo.AddComponent<PlayerAnimationDriver>(visual);
            ConfigureController((AnimatorController)player.animator.runtimeAnimatorController, player);
            var skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var lod = visual.GetComponent<LODGroup>();
            if (lod == null) lod = Undo.AddComponent<LODGroup>(visual);
            foreach (var skin in skins) { skin.gameObject.SetActive(true); skin.enabled = true; }
            lod.SetLODs(new[] {
                new LOD(.25f, skins.Where(s => s.name.Contains("Body")).Cast<Renderer>().ToArray()),
                new LOD(.10f, skins.Where(s => s.name.Contains("Medium")).Cast<Renderer>().ToArray()),
                new LOD(.015f, skins.Where(s => s.name.Contains("Far")).Cast<Renderer>().ToArray())
            });
            lod.RecalculateBounds();
            var palette = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Materials/AlchemistPalette.mat");
            foreach (var skin in skins) skin.sharedMaterial = palette;
            // A readable lower silhouette without clearing the terrain's detail map.
            foreach (var terrain in Terrain.activeTerrains)
            {
                var data = terrain.terrainData; var details = data.detailPrototypes;
                Undo.RecordObject(data, "Lower grass for character visibility");
                foreach (var detail in details)
                    if (!detail.usePrototypeMesh || (detail.prototype != null && detail.prototype.name.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0))
                    { detail.minHeight = Mathf.Min(detail.minHeight, .22f); detail.maxHeight = Mathf.Min(detail.maxHeight, .45f); }
                data.detailPrototypes = details; EditorUtility.SetDirty(data);
                Undo.RecordObject(terrain, "Reduce grass draw density");
                terrain.detailObjectDensity = Mathf.Min(terrain.detailObjectDensity, .65f);
            }
            EditorUtility.SetDirty(player); EditorUtility.SetDirty(combat);
            PrefabUtility.SaveAsPrefabAsset(visual, Folder + "/PrisonAlchemistVisual.prefab");
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            EditorSceneManager.SaveScene(player.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Gameplay polish applied: phased jumping, gameplay actions, palette atlas, three LODs and shorter grass.");
        }

        /// <summary>
        /// After re-exporting clips only: reimport, author clip events and rebuild the animator
        /// states, without Apply's player tuning, LOD, terrain or scene-save side effects.
        /// </summary>
        [MenuItem("Tools/Cultivation/Character/Apply Animation Clips Only")]
        public static void ApplyAnimationClips()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            PrisonAlchemistSetup.ConfigureImport();
            ConfigureClipEvents();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerLocomotion>();
            if (player == null || player.animator == null) throw new InvalidOperationException("Open the scene with the player first.");
            var controller = (AnimatorController)player.animator.runtimeAnimatorController;
            ConfigureController(controller, player);
            AssetDatabase.SaveAssets();
            Debug.Log($"Animation clips applied: {controller.parameters.Length} parameters, " +
                      string.Join(", ", controller.layers.Select(l => $"{l.name} {l.stateMachine.states.Length} states")));
        }

        private static InputActionReference ActionReference(InputAction action, string name)
        {
            string path = Folder + "/" + name + "Input.asset";
            var reference = AssetDatabase.LoadAssetAtPath<InputActionReference>(path);
            if (reference == null) { reference = InputActionReference.Create(action); AssetDatabase.CreateAsset(reference, path); }
            else reference.Set(action);
            reference.name = name + "Input";
            EditorUtility.SetDirty(reference);
            return reference;
        }

        /// <summary>
        /// Authors animation events on the imported clips: the attack's contact frame
        /// (damage is applied there, not at input time) and footsteps on Walk/Run.
        /// </summary>
        [MenuItem("Tools/Cultivation/Character/Configure Clip Events")]
        public static void ConfigureClipEvents()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(PrisonAlchemistSetup.ModelPath);
            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                string name = clip.name.Split('|').Last();
                switch (name)
                {
                    case "Attack":
                        // The rebuilt palm contacts at 45 % of 0.4 s (add_action_clips.py).
                        clip.events = new[] { new AnimationEvent { functionName = "OnAttackImpact", time = .45f } };
                        break;
                    case "Attack2":
                        // Left palm strike contacts at the same beat as the punch (add_action_clips.py).
                        clip.events = new[] { new AnimationEvent { functionName = "OnAttackImpact", time = .45f } };
                        break;
                    case "HeavyAttack":
                        // The charged palm is fully extended at 32 % of the 0.5 s release.
                        clip.events = new[] { new AnimationEvent { functionName = "OnAttackImpact", time = .32f } };
                        break;
                    case "Walk":
                    case "Run":
                        clip.events = new[] {
                            new AnimationEvent { functionName = "OnFootstep", time = .02f },
                            new AnimationEvent { functionName = "OnFootstep", time = .52f } };
                        break;
                }
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static void ConfigureBuildingPreview()
        {
            var placement = UnityEngine.Object.FindFirstObjectByType<CultivationGame.Systems.PlacementController>();
            if (placement == null) return;
            var settings = new SerializedObject(placement);
            foreach (bool valid in new[] { true, false })
            {
                string path = Folder + "/Materials/BuildPreview" + (valid ? "Valid" : "Invalid") + ".mat";
                // The placement ghost is a hologram (rim glow + scanlines). Re-running this setup
                // must not quietly revert it to a flat URP Unlit tint.
                var hologram = Shader.Find("Cultivation/Style/PlacementHologram");
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(hologram != null ? hologram : Shader.Find("Universal Render Pipeline/Unlit"));
                    AssetDatabase.CreateAsset(material, path);
                }
                else if (hologram != null && material.shader != hologram)
                {
                    material.shader = hologram;
                    material.shaderKeywords = new string[0];
                }
                material.SetColor("_BaseColor", valid ? new Color(.08f, .85f, .45f, .5f) : new Color(1, .12f, .08f, .5f));
                if (material.shader != hologram)
                {
                    // URP Unlit fallback has to be switched to transparent by hand; the graph already is.
                    material.SetFloat("_Surface", 1);
                    material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite", 0);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.SetOverrideTag("RenderType", "Transparent");
                    material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                EditorUtility.SetDirty(material);
                settings.FindProperty(valid ? "ghostValidMaterial" : "ghostInvalidMaterial").objectReferenceValue = material;
            }
            settings.ApplyModifiedProperties();
        }

        private static void ConfigurePalette()
        {
            var palette = JsonUtility.FromJson<Palette>(File.ReadAllText(Folder + "/palette_swatches.json"));
            var mask = new Texture2D(64, 64, TextureFormat.RGBA32, false, true);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                int index = (y / 16) * 4 + x / 16;
                bool copper = index < palette.swatches.Length && palette.swatches[index].name == "Copper";
                mask.SetPixel(x, y, new Color(copper ? .65f : 0, 0, 0, copper ? .55f : .28f));
            }
            mask.Apply(); File.WriteAllBytes(Folder + "/AlchemistMetallic.png", mask.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(mask);
            AssetDatabase.ImportAsset(Folder + "/AlchemistMetallic.png");
            foreach (string texture in new[] { "AlchemistPalette.png", "AlchemistMetallic.png" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + "/" + texture);
                importer.sRGBTexture = false; importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point; importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Materials/AlchemistPalette.mat");
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/AlchemistPalette.png"));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/AlchemistMetallic.png"));
            material.EnableKeyword("_METALLICSPECGLOSSMAP"); material.SetFloat("_Smoothness", 1);
            material.SetFloat("_Cull", 0); EditorUtility.SetDirty(material);
        }

        private static void ConfigureController(AnimatorController controller, PlayerLocomotion player)
        {
            void Parameter(string name, AnimatorControllerParameterType type, float initial = 0)
            {
                if (!controller.parameters.Any(p => p.name == name))
                    controller.AddParameter(new AnimatorControllerParameter { name = name, type = type, defaultFloat = initial });
            }
            Parameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            Parameter("LocomotionRate", AnimatorControllerParameterType.Float, 1);
            Parameter("TurnDirection", AnimatorControllerParameterType.Float);
            Parameter("LandStrength", AnimatorControllerParameterType.Float);
            Parameter("LandRate", AnimatorControllerParameterType.Float, 1);
            foreach (string name in new[] { "Meditating", "Crafting", "Dead", "Charging", "Ascending" }) Parameter(name, AnimatorControllerParameterType.Bool);
            foreach (string name in new[] { "Attack", "Dodge", "Hurt", "Turn", "Pivot", "QiLeap", "Attack2", "HeavyAttack",
                                            "Interact", "Mine", "DrinkPill", "Cast", "Breakthrough", "Fidget" })
                Parameter(name, AnimatorControllerParameterType.Trigger);
            var clips = AssetDatabase.LoadAllAssetsAtPath(PrisonAlchemistSetup.ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            var sm = controller.layers[0].stateMachine;
            var oldJump = sm.states.FirstOrDefault(s => s.state.name.Contains("Jump")).state;
            if (oldJump != null) oldJump.name = "Jump";
            AnimatorState State(AnimatorStateMachine machine, string name)
            {
                var state = machine.states.FirstOrDefault(s => s.state.name == name).state ?? machine.AddState(name);
                if (clips.TryGetValue(name, out var clip)) state.motion = clip;
                state.writeDefaultValues = false;
                foreach (var transition in state.transitions) state.RemoveTransition(transition);
                return state;
            }
            AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, string condition = null,
                AnimatorConditionMode mode = AnimatorConditionMode.If, float threshold = 0, bool exit = false, float duration = .06f)
            {
                var transition = from.AddTransition(to); transition.hasExitTime = exit; transition.exitTime = .82f;
                transition.hasFixedDuration = true; transition.duration = duration; transition.canTransitionToSelf = false;
                if (condition != null) transition.AddCondition(mode, threshold, condition);
                return transition;
            }
            var movement = State(sm, "Movement");
            movement.speedParameter = "LocomotionRate"; movement.speedParameterActive = true; movement.iKOnFeet = true;
            var tree = (BlendTree)movement.motion; tree.useAutomaticThresholds = false;
            tree.children = new[] {
                new ChildMotion { motion = clips["Idle"], threshold = 0, timeScale = 1, directBlendParameter = "Speed" },
                // Distance covered during each authored stance divided by stance duration.
                new ChildMotion { motion = clips["Walk"], threshold = player.moveSpeed, timeScale = player.moveSpeed / 1.313364f, directBlendParameter = "Speed" },
                new ChildMotion { motion = clips["Run"], threshold = player.sprintSpeed, timeScale = player.sprintSpeed / 2.987013f, directBlendParameter = "Speed" }
            };
            var jump = State(sm, "Jump"); var fall = State(sm, "Fall"); var land = State(sm, "Land");
            var meditate = State(sm, "Meditate"); var death = State(sm, "Death"); var dodge = State(sm, "Dodge");
            foreach (var transition in sm.anyStateTransitions) sm.RemoveAnyStateTransition(transition);
            AnimatorStateTransition Any(AnimatorState target, string condition, bool deadGuard = true)
            {
                var transition = sm.AddAnyStateTransition(target); transition.hasExitTime = false;
                transition.hasFixedDuration = true; transition.duration = .05f; transition.canTransitionToSelf = false;
                transition.AddCondition(AnimatorConditionMode.If, 0, condition);
                if (deadGuard) transition.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                return transition;
            }
            Any(death, "Dead", false);
            // A breakthrough can land mid-meditation; let its celebration finish before sitting back down.
            var sit = Any(meditate, "Meditating");
            sit.duration = .65f;
            sit.AddCondition(AnimatorConditionMode.IfNot, 0, "Ascending");
            Any(jump, "Jump"); Any(dodge, "Dodge");
            Transition(movement, fall, "IsGrounded", AnimatorConditionMode.IfNot);
            Transition(jump, fall, "VerticalSpeed", AnimatorConditionMode.Less, 0);
            Transition(jump, land, "IsGrounded"); Transition(fall, land, "IsGrounded");
            Transition(land, movement, "Speed", AnimatorConditionMode.Greater, .15f, duration: .045f);
            Transition(land, movement, exit: true); Transition(land, fall, "IsGrounded", AnimatorConditionMode.IfNot);
            Transition(meditate, movement, "Meditating", AnimatorConditionMode.IfNot, duration: .4f);
            if (clips.ContainsKey("GetUp"))
            {
                // Respawn: push up from the face-down death pose instead of snapping upright.
                var getUp = State(sm, "GetUp");
                Transition(death, getUp, "Dead", AnimatorConditionMode.IfNot, duration: .12f);
                Transition(getUp, movement, exit: true, duration: .15f).exitTime = .9f;
            }
            else Transition(death, movement, "Dead", AnimatorConditionMode.IfNot);
            Transition(dodge, movement, exit: true); sm.defaultState = movement;
            if (clips.ContainsKey("Breakthrough"))
            {
                var breakthrough = State(sm, "Breakthrough");
                Any(breakthrough, "Breakthrough").duration = .12f;
                Transition(breakthrough, movement, exit: true, duration: .2f).exitTime = .92f;
                Transition(breakthrough, fall, "IsGrounded", AnimatorConditionMode.IfNot);
            }
            if (clips.ContainsKey("IdleFidget"))
            {
                // Standing still for a while: look around, rub the neck. Any input cancels it.
                var fidget = State(sm, "IdleFidget");
                var toFidget = Transition(movement, fidget, "Fidget", duration: .25f);
                toFidget.AddCondition(AnimatorConditionMode.Less, .1f, "Speed"); toFidget.AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
                Transition(fidget, movement, "Speed", AnimatorConditionMode.Greater, .15f, duration: .15f);
                Transition(fidget, movement, exit: true, duration: .25f).exitTime = .95f;
                Transition(fidget, fall, "IsGrounded", AnimatorConditionMode.IfNot);
            }
            // Landing strength: soft steps play the Land clip quickly, hard falls linger in the crouch.
            land.speedParameter = "LandRate"; land.speedParameterActive = true;
            // Turn-in-place steps (standing, facing far from the input direction).
            if (clips.ContainsKey("TurnLeft") && clips.ContainsKey("TurnRight"))
            {
                var turnLeft = State(sm, "TurnLeft"); var turnRight = State(sm, "TurnRight");
                var toLeft = Transition(movement, turnLeft, "Turn", duration: .05f);
                toLeft.AddCondition(AnimatorConditionMode.Less, 0, "TurnDirection"); toLeft.AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
                var toRight = Transition(movement, turnRight, "Turn", duration: .05f);
                toRight.AddCondition(AnimatorConditionMode.Greater, 0, "TurnDirection"); toRight.AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
                foreach (var turnState in new[] { turnLeft, turnRight })
                {
                    Transition(turnState, movement, exit: true, duration: .1f);
                    Transition(turnState, fall, "IsGrounded", AnimatorConditionMode.IfNot);
                }
            }
            // Pivot: running and reversing direction plants the feet before accelerating away.
            if (clips.ContainsKey("Pivot"))
            {
                var pivot = State(sm, "Pivot");
                Transition(movement, pivot, "Pivot", duration: .04f).AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
                Transition(pivot, movement, exit: true, duration: .08f);
                Transition(pivot, fall, "IsGrounded", AnimatorConditionMode.IfNot);
            }
            // Qi Leap: a second jump in mid-air plays a tucked front flip (or replays the jump clip).
            var leapTarget = jump;
            if (clips.ContainsKey("QiLeap"))
            {
                leapTarget = State(sm, "QiLeap");
                Transition(leapTarget, land, "IsGrounded", duration: .06f);
                Transition(leapTarget, fall, exit: true, duration: .12f).exitTime = .9f;
            }
            var leap = sm.AddAnyStateTransition(leapTarget); leap.hasExitTime = false; leap.hasFixedDuration = true;
            leap.duration = .05f; leap.canTransitionToSelf = true;
            leap.AddCondition(AnimatorConditionMode.If, 0, "QiLeap"); leap.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            var layers = controller.layers; layers[0].iKPass = true; controller.layers = layers;
            int upperIndex = Array.FindIndex(controller.layers, layer => layer.name == "Upper Body");
            if (upperIndex < 0) { controller.AddLayer("Upper Body"); upperIndex = controller.layers.Length - 1; }
            layers = controller.layers;
            string maskPath = Folder + "/UpperBody.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, maskPath); }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            foreach (var part in new[] { AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers }) mask.SetHumanoidBodyPartActive(part, true);
            layers[upperIndex].avatarMask = mask; layers[upperIndex].defaultWeight = 0; controller.layers = layers;
            var upper = layers[upperIndex].stateMachine; var empty = State(upper, "Empty"); upper.defaultState = empty;
            foreach (var transition in upper.anyStateTransitions) upper.RemoveAnyStateTransition(transition);
            // Action layer states, keyed by the parameter that enters them. Bool-driven states
            // (crafting, holding a charge) last while the bool holds; the rest play once.
            var actions = new[] {
                ("Attack", "Attack"), ("Hurt", "Hurt"), ("Craft", "Crafting"), ("Attack2", "Attack2"),
                ("HeavyCharge", "Charging"), ("HeavyAttack", "HeavyAttack"), ("Interact", "Interact"),
                ("Mine", "Mine"), ("DrinkPill", "DrinkPill"), ("Cast", "Cast") };
            foreach (var (name, parameter) in actions)
            {
                if (!clips.ContainsKey(name)) continue;
                bool held = parameter == "Crafting" || parameter == "Charging";
                var state = State(upper, name); var enter = upper.AddAnyStateTransition(state);
                enter.hasExitTime = false; enter.duration = name == "HeavyCharge" ? .12f : .045f;
                enter.hasFixedDuration = true; enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.If, 0, parameter);
                enter.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead"); enter.AddCondition(AnimatorConditionMode.IfNot, 0, "Meditating");
                if (held) Transition(state, empty, parameter, AnimatorConditionMode.IfNot, duration: .08f);
                else Transition(state, empty, exit: true, duration: name == "Attack" || name == "Attack2" ? .06f : .12f);
                Transition(state, empty, "Dead"); Transition(state, empty, "Meditating");
            }
            EditorUtility.SetDirty(mask); EditorUtility.SetDirty(tree); EditorUtility.SetDirty(controller);
        }
    }
}
