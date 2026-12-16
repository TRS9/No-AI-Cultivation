using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Crafting;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Gameplay.Progression;

namespace CultivationGame.Editor
{
    /// <summary>
    /// Scripted end-to-end run of the vertical slice in Play Mode. A bot steers the
    /// real player with keyboard state events (walk, sprint, jump, interact, attack,
    /// dodge, meditate) and uses the same public APIs the UI calls for the few
    /// pointer-driven steps (placement confirm, panel buttons, crafting). It logs the
    /// time each objective took, where it got stuck, damage taken and deaths, and
    /// writes ArtSource/Playtests/VERTICAL_SLICE_RUN.md plus milestone screenshots.
    /// Tools → Cultivation → Playtest → Run Vertical Slice Bot.
    /// </summary>
    [InitializeOnLoad]
    public static class VerticalSlicePlaytest
    {
        private const string Guard = "VerticalSlicePlaytest.SaveGuard";
        private const string RunKey = "VerticalSlicePlaytest.Run";
        private static readonly string Backup = Path.GetFullPath("Library/CharacterPlaytest/sliceSaveBefore.json");
        private static string SavePath => Path.Combine(Application.persistentDataPath, "cultivator_save.json");

        private static bool _active;
        private static float _start, _stepStart, _lastProgressTime;
        private static int _step = -1;
        private static readonly StringBuilder _log = new StringBuilder();
        private static readonly List<(string step, float seconds, string note)> _timings = new();
        private static Vector3 _lastPos;
        private static float _stuckTimer;
        private static int _mineCount, _deaths, _hitsTaken, _attacks, _dodges, _notesStuck;
        private static float _damageTaken;
        private static float _actionTimer;
        private static readonly HashSet<string> _screens = new();
        private static ObjectiveSystem _objectives;
        private static PlayerLocomotion _movement;
        private static PlayerInventory _inventory;
        private static PlayerStats _stats;
        private static PlayerCombatController _combat;
        private static PlayerInteractor _interactor;
        private static BuildModeController _placement;
        private static Transform _player;
        private static Keyboard _keyboard;
        private static readonly List<GameObject> _placed = new();
        private static float _jumpTimer;
        private static float _lastFlush;
        private static float _panelTimer;
        private static int _jumpsQueued;
        private static float _meditateCooldown;
        private static string _phaseNote = "";
        private static readonly Dictionary<Key, float> _taps = new();
        private const float TapHold = 0.14f;

        /// <summary>Holds a key for a few frames so Button actions reliably perform.</summary>
        private static void Tap(Key key) => _taps[key] = Time.time + TapHold;

        static VerticalSlicePlaytest()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Guard, false))
                {
                    if (File.Exists(Backup)) File.Copy(Backup, SavePath, true);
                    else if (!SessionState.GetBool(Guard + ".existed", false) && File.Exists(SavePath)) File.Delete(SavePath);
                    SessionState.SetBool(Guard, false);
                    SessionState.SetString(RunKey, "");
                    Debug.Log("Vertical slice bot: user save restored.");
                }
            };
        }

        [MenuItem("Tools/Cultivation/Playtest/Run Vertical Slice Bot")]
        public static void Begin()
        {
            if (Application.isPlaying) { Debug.LogWarning("Already in Play Mode."); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Backup));
            bool exists = File.Exists(SavePath);
            if (exists) File.Copy(SavePath, Backup, true);
            else if (File.Exists(Backup)) File.Delete(Backup);
            SessionState.SetBool(Guard + ".existed", exists);
            SessionState.SetBool(Guard, true);
            // Fresh player: the slice must be completable from nothing.
            if (exists) File.Delete(SavePath);
            SessionState.SetString(RunKey, "slice");
            _active = false; _step = -1;
            EditorApplication.isPlaying = true;
        }

        private static void Log(string text)
        {
            float t = Application.isPlaying ? Time.time - _start : 0f;
            _log.AppendLine($"[{t,7:F1}s] {text}");
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused) return;
            if (SessionState.GetString(RunKey, "") != "slice") return;
            if (!_active)
            {
                if (Time.time < 1.5f) return;
                _player = GameObject.FindWithTag("Player")?.transform;
                _objectives = UnityEngine.Object.FindFirstObjectByType<ObjectiveSystem>();
                _placement = UnityEngine.Object.FindFirstObjectByType<BuildModeController>();
                _keyboard = Keyboard.current;
                if (_player == null || _objectives == null || _placement == null || _keyboard == null) return;
                _movement = _player.GetComponent<PlayerLocomotion>();
                _inventory = _player.GetComponent<PlayerInventory>();
                _stats = _player.GetComponent<PlayerStats>();
                _combat = _player.GetComponent<PlayerCombatController>();
                _interactor = _player.GetComponent<PlayerInteractor>();
                Application.runInBackground = true;
                _active = true; _start = Time.time; _stepStart = _start; _lastProgressTime = _start; _step = _objectives.CurrentIndex;
                _log.Clear(); _timings.Clear(); _screens.Clear(); _placed.Clear();
                _mineCount = _deaths = _hitsTaken = _attacks = _dodges = _notesStuck = 0; _damageTaken = 0f;
                HookEvents();
                Log($"Bot start at {_player.position}, objective {_objectives.CurrentIndex + 1}/{_objectives.StepCount}: {_objectives.CurrentStep?.title}");
                Screenshot("start");
                return;
            }

            float elapsed = Time.time - _start;
            if (_objectives.IsComplete || elapsed > 900f)
            {
                Finish(_objectives.IsComplete ? "completed" : "timed out");
                return;
            }
            // Stuck detection
            if (Vector3.Distance(_player.position, _lastPos) > 0.5f) { _lastPos = _player.position; _stuckTimer = 0f; }
            else _stuckTimer += Time.deltaTime;
            // Flush the running log so a hung run can still be inspected.
            if (Time.time - _lastFlush > 5f)
            {
                _lastFlush = Time.time;
                Directory.CreateDirectory("ArtSource/Playtests");
                File.WriteAllText("ArtSource/Playtests/slice_bot_live.log", $"objective {_objectives.CurrentIndex + 1}/{_objectives.StepCount} '{_objectives.CurrentStep?.title}' progress={_objectives.CurrentProgress} pos={_player.position}\n" + _log);
            }

            var keys = new List<Key>();
            // A panel (machine inspect, crafting) freezes the player — close it like a player would.
            var gsm = Services.Get<CultivationGame.Core.GameStateMachine>();
            if (gsm != null && (gsm.IsPanelOpen("MachineInspect") || gsm.IsPanelOpen("Crafting") || gsm.IsPanelOpen("Inventory") || gsm.IsPanelOpen("PipeConnection")))
            {
                if (_panelTimer <= 0f) { Log("closing an open panel (Esc)"); _panelTimer = 0.5f; }
                _panelTimer -= Time.deltaTime;
                gsm.CloseAllPanels();
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                return;
            }
            bool combatHandled = HandleCombat(keys);
            if (!combatHandled) RunObjective(keys);
            if (_jumpsQueued > 0 && _jumpTimer <= 0f) { Tap(Key.Space); _jumpsQueued--; _jumpTimer = 0.35f; }
            _jumpTimer -= Time.deltaTime;
            foreach (var kv in new List<KeyValuePair<Key, float>>(_taps))
            {
                if (Time.time <= kv.Value) { if (!keys.Contains(kv.Key)) keys.Add(kv.Key); }
                else _taps.Remove(kv.Key);
            }
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys.ToArray()));
            if (_stuckTimer > 12f)
            {
                _stuckTimer = 0f; _notesStuck++;
                Log($"STUCK near {_player.position} during objective '{_objectives.CurrentStep?.title}' — nudging with a jump");
                _phaseNote += "stuck; ";
                _jumpsQueued = 1;
            }
        }

        // ------------------------------------------------------------------ //
        //  Combat: attack anything hostile in reach, dodge on telegraph
        // ------------------------------------------------------------------ //

        private static readonly Dictionary<EnemyAI, float> _telegraphing = new();

        private static bool HandleCombat(List<Key> keys)
        {
            EnemyAI nearest = null; float best = 6f;
            foreach (var enemy in UnityEngine.Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
            {
                if (enemy.IsDead) continue;
                if (!_telegraphing.ContainsKey(enemy)) { _telegraphing[enemy] = -1f; enemy.OnTelegraph += s => _telegraphing[enemy] = Time.time; }
                float d = Vector3.Distance(enemy.transform.position, _player.position);
                if (d < best) { best = d; nearest = enemy; }
            }
            if (nearest == null) return false;
            // Only fight guards that are actively engaging us; otherwise keep to the objective.
            if (nearest.CurrentState != EnemyState.Chase && nearest.CurrentState != EnemyState.Attack && best > 3f) return false;

            float sinceTelegraph = Time.time - _telegraphing[nearest];
            if (nearest.CurrentAttackPhase == EnemyAI.AttackPhase.Windup && sinceTelegraph > 0.25f && sinceTelegraph < 0.6f && best < 3f && _actionTimer <= 0f)
            {
                Tap(Key.C); _dodges++; _actionTimer = 0.5f; Log($"dodge vs {nearest.name} (tell {sinceTelegraph:F2}s)");
                return true;
            }
            Steer(nearest.transform.position, keys, sprint: best > 3f, stopDistance: 1.4f);
            if (best < 2.1f && _actionTimer <= 0f && !_combat.IsAttacking)
            {
                Tap(Key.Enter); _attacks++; _actionTimer = 0.55f;
            }
            _actionTimer -= Time.deltaTime;
            return true;
        }

        // ------------------------------------------------------------------ //
        //  Objective driver
        // ------------------------------------------------------------------ //

        private static void RunObjective(List<Key> keys)
        {
            _actionTimer -= Time.deltaTime;
            _meditateCooldown -= Time.deltaTime;
            var step = _objectives.CurrentStep;
            if (step == null) return;
            switch (_objectives.CurrentIndex)
            {
                case 0: MineIron(keys, 32); break;              // enough ore for the whole build order
                case 1: Gather<ItemPickup>(keys, p => p.IsAvailable && p.Item != null && p.Item.name == "SpiritHerb"); break;
                case 2: PlaceMachine("QiConduit", TablePos() + new Vector3(-4f, 0f, 2f), keys); break;
                case 3: PlaceMachine("ResourceExtractor", NearestVeinPos() + new Vector3(2f, 0f, 2f), keys); break;
                case 4: PlaceMachine("Crusher", TablePos() + new Vector3(-6f, 0f, 6f), keys); break;
                case 5: PlaceMachine("Furnace", TablePos() + new Vector3(-2f, 0f, 6f), keys); break;
                case 6: ConnectAndPower(keys); break;
                case 7: CollectIngots(keys); break;
                case 8: Craft(keys); break;
                case 9: UsePill(keys); break;
                case 10: Breakthrough(keys); break;
                case 11: PassGate(keys); break;
            }
        }

        private static Vector3 TablePos() => GameObject.Find("Alchemy Table")?.transform.position ?? _player.position;
        /// <summary>Open ground south of the table, away from the machine cluster.</summary>
        private static Vector3 MeditationSpot() => TablePos() + new Vector3(0f, 0f, -4.5f);

        private static Vector3 NearestVeinPos()
        {
            var veins = UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None)
                .Where(v => v.VeinData != null && v.VeinData.name == "IronVein" && !v.IsDepleted).ToList();
            var table = TablePos();
            return veins.Count == 0 ? _player.position : veins.OrderBy(v => Vector3.Distance(v.transform.position, table)).First().transform.position;
        }

        private static void MineIron(List<Key> keys, int target)
        {
            var oreItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/RawMaterials/IronOre.asset");
            _inventory.GetItems().TryGetValue(oreItem, out int have);
            if (have >= target) { _phaseNote += $"mined {have} ore in {_mineCount} interactions; "; return; }
            // An extractor with buffered ore is the quickest source (E → Take all).
            var extractor = UnityEngine.Object.FindObjectsByType<ResourceExtractor>(FindObjectsSortMode.None)
                .FirstOrDefault(e => e.OutputInventory != null && e.OutputInventory.HasItem(oreItem, 3));
            if (extractor != null)
            {
                if (Steer(extractor.transform.position, keys, sprint: true, stopDistance: 3.2f) && _actionTimer <= 0f)
                {
                    int n = extractor.OutputInventory.TryRemove(oreItem, extractor.OutputInventory.Items[oreItem]);
                    _inventory.AddItem(oreItem, n);
                    Log($"took {n} ore from the extractor (Take all)");
                    _actionTimer = 0.8f;
                }
                return;
            }
            var machines = UnityEngine.Object.FindObjectsByType<MachineGuid>(FindObjectsSortMode.None);
            var vein = UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None)
                .Where(v => v.VeinData != null && v.VeinData.name == "IronVein" && !v.IsDepleted)
                .Where(v => machines.All(m => Vector3.Distance(m.transform.position, v.transform.position) > 3.5f))
                .OrderBy(v => Vector3.Distance(v.transform.position, _player.position)).FirstOrDefault();
            if (vein == null) { Log("no iron vein available"); return; }
            if (Steer(vein.transform.position, keys, sprint: true, stopDistance: 2.3f) && _actionTimer <= 0f)
            {
                Tap(Key.E); _actionTimer = 0.45f; _mineCount++;
            }
        }

        private static void Gather<T>(List<Key> keys, Func<T, bool> filter) where T : MonoBehaviour
        {
            var node = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None).Where(filter)
                .OrderBy(n => Vector3.Distance(n.transform.position, _player.position)).FirstOrDefault();
            if (node == null) { Log("nothing left to gather"); return; }
            if (Steer(node.transform.position, keys, sprint: true, stopDistance: 2.0f) && _actionTimer <= 0f)
            {
                Tap(Key.E); _actionTimer = 0.45f;
            }
        }

        private static void PlaceMachine(string dataName, Vector3 target, List<Key> keys)
        {
            var data = AssetDatabase.LoadAssetAtPath<MachineData>($"Assets/_Project/Data/Machines/{dataName}.asset");
            if (data == null) { Log("missing machine data " + dataName); return; }
            // Can't afford it yet → mine the shortfall first (the toast tells the player the same).
            string missing = _placement.DescribeMissingResources(data);
            if (missing != null)
            {
                var ore = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/RawMaterials/IronOre.asset");
                int need = 0; foreach (var c in data.buildCost) if (c.item == ore) need += c.amount;
                _inventory.GetItems().TryGetValue(ore, out int have);
                if (!_phaseNote.Contains("mined more")) { _phaseNote += $"mined more ore for {dataName} ({missing}); "; Log($"need more ore for {dataName}: {missing}"); }
                MineIron(keys, have + Mathf.Max(1, need - have) + 4);
                return;
            }
            // Walk within build range first (the rule the player is bound by).
            if (!Steer(target, keys, sprint: true, stopDistance: 6f)) return;
            if (_actionTimer > 0f) return;
            var grid = UnityEngine.Object.FindFirstObjectByType<BuildGrid>();
            // Search the grid around the target for the first valid cell (the player would sweep the crosshair).
            for (int ring = 0; ring < 4; ring++)
                for (int dx = -ring; dx <= ring; dx++)
                    for (int dz = -ring; dz <= ring; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring) continue;
                        Vector3 snapped = grid.SnapToGrid(target + new Vector3(dx * grid.CellSize, 0f, dz * grid.CellSize));
                        _placement.Evaluate(snapped, data, 0, out var block, out var detail);
                        if (block != PlacementBlock.None) continue;
                        // Ghost prefab pivot offset: real prefabs sit on the ground with pivot at the base.
                        var placed = _placement.TryPlaceAt(data, snapped, 0, Quaternion.identity, false);
                        if (placed != null)
                        {
                            _placed.Add(placed);
                            Log($"placed {dataName} at {snapped} (ring {ring}, player {Vector3.Distance(_player.position, snapped):F1} m away)");
                            _actionTimer = 1f;
                            return;
                        }
                    }
            _placement.Evaluate(grid.SnapToGrid(target), data, 0, out var b2, out var d2);
            Log($"could not place {dataName} near {target}: {b2} {d2}");
            _phaseNote += $"placement blocked: {d2}; ";
            _actionTimer = 2f;
        }

        private static bool _connected;
        private static void ConnectAndPower(List<Key> keys)
        {
            // Mortal has no pipes (they open with Qi Refinement): carry ore and dust by hand, the way
            // Take All + Insert in the machine panel does it.
            HandCarry();
            if (!_connected)
            {
                var extractor = UnityEngine.Object.FindFirstObjectByType<ResourceExtractor>();
                var crusher = UnityEngine.Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None).FirstOrDefault(m => m.MachineData != null && m.MachineData.machineType == MachineType.Crusher);
                var furnace = UnityEngine.Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None).FirstOrDefault(m => m.MachineData != null && m.MachineData.machineType == MachineType.Furnace);
                if (extractor == null || crusher == null || furnace == null) { Log("chain machines missing"); return; }
                var db = AssetDatabase.LoadAssetAtPath<RecipeDatabase>("Assets/_Project/Data/Recipes/RecipeDatabase.asset");
                crusher.SetRecipe(db.allRecipes.First(r => r.name == "CrushIronOre"));
                furnace.SetRecipe(db.allRecipes.First(r => r.name == "SmeltIron"));
                Log($"chain ready for hand carrying; extractor target={extractor.HasTarget}");
                _connected = true;
                _actionTimer = 1f;
            }
            // Stand near the table and meditate so the machines have Qi.
            Meditate(keys, MeditationSpot());
        }


        private static void HandCarry()
        {
            var extractor = UnityEngine.Object.FindFirstObjectByType<ResourceExtractor>();
            var machines = UnityEngine.Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None);
            var crusher = machines.FirstOrDefault(m => m.MachineData != null && m.MachineData.machineType == MachineType.Crusher);
            var furnace = machines.FirstOrDefault(m => m.MachineData != null && m.MachineData.machineType == MachineType.Furnace);
            void Move(CultivationGame.Simulation.Factory.IItemBuffer from, BaseMachine to)
            {
                if (from == null || to == null) return;
                foreach (var pair in from.Items.ToList())
                {
                    if (to.CurrentRecipe == null || to.CurrentRecipe.TotalRequired(pair.Key) <= 0) continue;
                    int moved = to.AddInput(pair.Key, pair.Value);
                    if (moved > 0) from.TryRemove(pair.Key, moved);
                }
            }
            if (extractor != null) Move(extractor.OutputInventory, crusher);
            if (crusher != null) Move(crusher.OutputInventory, furnace);
        }

        private static void Meditate(List<Key> keys, Vector3 spot)
        {
            if (!_stats.isMeditating)
            {
                if (Steer(spot, keys, sprint: true, stopDistance: 1.5f) && _meditateCooldown <= 0f)
                {
                    Tap(Key.G); _meditateCooldown = 1.5f; Log("meditating (G)");
                }
            }
        }

        private static void StopMeditating(List<Key> keys)
        {
            if (_stats.isMeditating && _meditateCooldown <= 0f) { Tap(Key.G); _meditateCooldown = 1.5f; Log("stop meditating (G)"); }
        }

        private static void CollectIngots(List<Key> keys)
        {
            var furnace = UnityEngine.Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None).FirstOrDefault(m => m.MachineData != null && m.MachineData.machineType == MachineType.Furnace);
            if (furnace == null) return;
            var ingot = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/RawMaterials/IronIngot.asset");
            if (furnace.OutputInventory.HasItem(ingot, 1))
            {
                if (_stats.isMeditating) { StopMeditating(keys); return; }
                if (Steer(furnace.transform.position, keys, sprint: true, stopDistance: 3.2f) && _actionTimer <= 0f)
                {
                    // Same transfer the inspect panel's "Take all" performs.
                    int n = furnace.RemoveOutput(ingot, furnace.OutputInventory.Items[ingot]);
                    _inventory.AddItem(ingot, n);
                    Log($"took {n} ingots from the furnace (Take all)");
                    _actionTimer = 1f;
                }
            }
            else Meditate(keys, MeditationSpot()); // keep the chain powered while waiting
        }

        private static void Craft(List<Key> keys)
        {
            var recipeData = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/_Project/Data/Recipes/RefineIronMarrowPill.asset");
            if (_stats.currentQi < recipeData.qiCost + 1)
            {
                if (!_phaseNote.Contains("meditated for the recipe")) { _phaseNote += "meditated for the recipe's Qi cost; "; Log($"crafting needs {recipeData.qiCost} Qi — meditating first (qi {_stats.currentQi:F0})"); }
                Meditate(keys, MeditationSpot());
                return;
            }
            if (_stats.isMeditating) { StopMeditating(keys); return; }
            var table = GameObject.Find("Alchemy Table");
            if (table == null) return;
            if (Steer(table.transform.position, keys, sprint: true, stopDistance: 2.8f) && _actionTimer <= 0f)
            {
                var recipe = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/_Project/Data/Recipes/RefineIronMarrowPill.asset");
                bool can = Services.Get<CraftingSystem>() != null && Services.Get<CraftingSystem>().CanCraft(recipe);
                Log($"craft attempt: canCraft={can} qi={_stats.currentQi:F0}");
                if (can) Services.Get<CraftingSystem>().TryCraft(recipe);
                _actionTimer = 7f;
            }
        }

        private static void UsePill(List<Key> keys)
        {
            var pill = AssetDatabase.LoadAssetAtPath<PillData>("Assets/_Project/Data/Items/Pills/IronMarrowPill.asset");
            if (_actionTimer <= 0f && _inventory.HasItem(pill))
            {
                _inventory.UsePill(pill);
                Log($"used pill → qi {_stats.currentQi:F0}/{_stats.MaxQi:F0}");
                _actionTimer = 1f;
            }
        }

        private static void Breakthrough(List<Key> keys)
        {
            var bath = UnityEngine.Object.FindFirstObjectByType<CultivationGame.Gameplay.Factory.MedicineBath>();
            if (bath != null && _stats.AtRealmCeiling)
            {
                if (_actionTimer <= 0f)
                {
                    bath.DepositFrom(_inventory);
                    Log($"medicine bath from {_stats.RealmName}: {bath.DeliveredCount}/{bath.RequiredCount}");
                    bath.TryStepIn(_stats);
                    _actionTimer = 2f;
                }
                return;
            }
            Meditate(keys, MeditationSpot());
        }

        private static void PassGate(List<Key> keys)
        {
            if (_stats.isMeditating) { StopMeditating(keys); return; }
            var gate = GameObject.Find("Spirit Gate");
            var terrace = GameObject.Find("Terrace");
            var step = GameObject.Find("TerraceStep");
            if (gate == null || terrace == null || step == null) return;
            var gateComp = gate.GetComponent<RealmGate>();
            Vector3 g = gate.transform.position;
            if (!gateComp.IsOpen)
            {
                Steer(g + new Vector3(0f, 0f, -3f), keys, sprint: true, stopDistance: 1.5f);
                return;
            }
            float stepFront = step.GetComponent<Collider>().bounds.min.z;
            float stepTop = step.GetComponent<Collider>().bounds.max.y;
            float terraceFront = terrace.GetComponent<Collider>().bounds.min.z;
            float terraceTop = terrace.GetComponent<Collider>().bounds.max.y;
            float feet = _player.position.y - 1f;
            Vector3 goal = new Vector3(g.x, 0f, terrace.transform.position.z);
            // Phase 3: on the terrace → walk in to the trigger.
            if (feet > terraceTop - 0.3f) { Steer(goal, keys, sprint: false, stopDistance: 0.5f); return; }
            // Phase 2: on the step → run at the terrace face and jump + Qi Leap.
            if (feet > stepTop - 0.3f)
            {
                keys.Add(Key.W); // face/run north (camera looks north from the gate)
                if (_player.position.z > terraceFront - 1.6f && _movement.IsGrounded() && _jumpsQueued == 0 && _actionTimer <= 0f)
                {
                    _jumpsQueued = 2; _actionTimer = 1.6f;
                    Log($"jump + Qi Leap onto the terrace at z={_player.position.z:F1} (leap unlocked={_movement.HasQiLeap})");
                }
                return;
            }
            // Phase 1: ground → walk through the gate to the step and hop onto it.
            if (_player.position.z < stepFront - 1.3f) { Steer(new Vector3(g.x, 0f, stepFront - 0.5f), keys, sprint: true, stopDistance: 0.6f); return; }
            keys.Add(Key.W);
            if (_movement.IsGrounded() && _jumpsQueued == 0 && _actionTimer <= 0f)
            {
                _jumpsQueued = 1; _actionTimer = 1.2f;
                Log($"hop onto the 1.2 m step at z={_player.position.z:F1}");
            }
        }

        private static readonly UnityEngine.AI.NavMeshPath _path = new UnityEngine.AI.NavMeshPath();
        private static float _repathTimer;
        private static Vector3 _pathTarget, _waypoint;
        private static bool _hasWaypoint;
        private static float _blockedTimer;
        private static Vector3 _blockedLastPos;
        private static float _blockedMoved;

        /// <summary>
        /// Steers with WASD relative to the camera; returns true once within stopDistance.
        /// Follows a NavMesh path (the baked guard NavMesh, carved by placed machines) so
        /// the bot walks around machines, the table and walls like a player would.
        /// </summary>
        private static bool Steer(Vector3 target, List<Key> keys, bool sprint, float stopDistance)
        {
            Vector3 to = target - _player.position; to.y = 0f;
            if (to.magnitude <= stopDistance) { _hasWaypoint = false; return true; }
            var cam = Camera.main; if (cam == null) return false;

            _repathTimer -= Time.deltaTime;
            if (!_hasWaypoint || _repathTimer <= 0f || Vector3.Distance(target, _pathTarget) > 0.5f)
            {
                _repathTimer = 0.5f; _pathTarget = target; _hasWaypoint = false;
                if (UnityEngine.AI.NavMesh.SamplePosition(_player.position, out var from, 3f, UnityEngine.AI.NavMesh.AllAreas) &&
                    UnityEngine.AI.NavMesh.SamplePosition(target, out var dest, 4f, UnityEngine.AI.NavMesh.AllAreas) &&
                    UnityEngine.AI.NavMesh.CalculatePath(from.position, dest.position, UnityEngine.AI.NavMesh.AllAreas, _path) && _path.corners.Length > 1)
                {
                    // First corner that is meaningfully ahead of us.
                    for (int i = 1; i < _path.corners.Length; i++)
                    {
                        Vector3 c = _path.corners[i]; c.y = _player.position.y;
                        if (Vector3.Distance(c, _player.position) > 0.7f || i == _path.corners.Length - 1) { _waypoint = c; _hasWaypoint = true; break; }
                    }
                }
            }
            Vector3 aim = _hasWaypoint ? _waypoint : target;
            Vector3 dir = aim - _player.position; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = to;
            dir.Normalize();

            // Last resort when physically wedged (no path or a machine placed after the bake): hop.
            // Judged over a 2 s window: less than 0.4 m of movement while steering = stuck.
            _blockedMoved += Vector3.Distance(_player.position, _blockedLastPos);
            _blockedLastPos = _player.position;
            _blockedTimer += Time.deltaTime;
            if (_blockedTimer > 2f && _blockedMoved >= 0.4f) { _blockedTimer = 0f; _blockedMoved = 0f; }
            if (_blockedTimer > 2f)
            {
                _blockedTimer = 0f; _blockedMoved = 0f; _jumpsQueued = 1; _repathTimer = 0f;
                var rb = _player.GetComponent<Rigidbody>();
                var cam2 = Camera.main;
                Log($"wedged on the way to {target} (path={_hasWaypoint}) — hopping | pos={_player.position} vel={(rb != null ? rb.linearVelocity : Vector3.zero)} aim={aim} dir={dir} camFwd={(cam2 != null ? cam2.transform.forward : Vector3.zero)} facing={_player.forward} grounded={_movement.IsGrounded()} turnStanding={_movement.IsTurnStanding} controlBlocked={_movement.IsControlBlocked} landingLocked={_movement.IsLandingLocked} step='{_movement.StepDebug}' target={_movement.TargetMoveVector} meditating={_stats.isMeditating} attacking={_combat.IsAttacking}");
            }

            Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = cam.transform.right; r.y = 0f; r.Normalize();
            float fwd = Vector3.Dot(dir, f), side = Vector3.Dot(dir, r);
            if (fwd > 0.35f) keys.Add(Key.W); else if (fwd < -0.35f) keys.Add(Key.S);
            if (side > 0.35f) keys.Add(Key.D); else if (side < -0.35f) keys.Add(Key.A);
            if (sprint && to.magnitude > 3f) keys.Add(Key.LeftShift);
            return false;
        }

        private static void Screenshot(string name)
        {
            if (!_screens.Add(name)) return;
            Directory.CreateDirectory("ArtSource/Playtests/slice");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath($"ArtSource/Playtests/slice/{name}.png"));
        }

        /// <summary>
        /// Named handlers, not lambdas: these hang off static events that outlive play
        /// mode, and an anonymous delegate cannot be detached — so every extra bot run
        /// in one Editor session used to stack another copy and double-count.
        /// </summary>
        private static void HookEvents()
        {
            UnhookEvents();
            EventBus<PlayerDamagedEvent>.Subscribe(ReceivePlayerDamaged);
            EventBus<PlayerDiedEvent>.Subscribe(OnBotPlayerDied);
            EventBus<ObjectiveCompletedEvent>.Subscribe(ReceiveObjectiveCompleted);
            EventBus<NotificationEvent>.Subscribe(ReceiveNotification);
        }

        private static void UnhookEvents()
        {
            EventBus<PlayerDamagedEvent>.Unsubscribe(ReceivePlayerDamaged);
            EventBus<PlayerDiedEvent>.Unsubscribe(OnBotPlayerDied);
            EventBus<ObjectiveCompletedEvent>.Unsubscribe(ReceiveObjectiveCompleted);
            EventBus<NotificationEvent>.Unsubscribe(ReceiveNotification);
        }

        private static void ReceivePlayerDamaged(PlayerDamagedEvent value) => OnBotPlayerDamaged(value.Damage, value.SourcePosition);

        private static void OnBotPlayerDamaged(float damage, Vector3 source)
        {
            _damageTaken += damage; _hitsTaken++;
        }

        private static void OnBotPlayerDied(PlayerDiedEvent _)
        {
            _deaths++; Log("DIED");
        }

        private static void ReceiveObjectiveCompleted(ObjectiveCompletedEvent value) => OnBotObjectiveCompleted(value.Title, value.Index);

        private static void OnBotObjectiveCompleted(string title, int index)
        {
            float took = Time.time - _stepStart; _timings.Add((title, took, _phaseNote)); _phaseNote = "";
            Log($"OBJECTIVE DONE: {title} ({took:F1}s)"); _stepStart = Time.time; _lastProgressTime = Time.time;
            Screenshot($"objective_{index + 1:00}");
        }

        private static void ReceiveNotification(NotificationEvent value) => OnBotNotification(value.Message, value.Kind);

        private static void OnBotNotification(string message, NotificationKind kind)
            => Log($"toast[{kind}]: {message}");

        private static void Finish(string outcome)
        {
            UnhookEvents();
            _active = false;
            SessionState.SetString(RunKey, "");
            float total = Time.time - _start;
            Log($"FINISHED: {outcome} after {total:F1}s; objectives {_objectives.CurrentIndex}/{_objectives.StepCount}");
            var sb = new StringBuilder();
            sb.AppendLine("# Vertical slice bot run — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine();
            sb.AppendLine($"Outcome: **{outcome}** in **{total / 60f:F1} min** ({_objectives.CurrentIndex}/{_objectives.StepCount} objectives).");
            sb.AppendLine($"Mining interactions: {_mineCount}. Attacks: {_attacks}. Dodges: {_dodges}. Hits taken: {_hitsTaken} ({_damageTaken:F0} damage). Deaths: {_deaths}. Stuck events: {_notesStuck}.");
            sb.AppendLine($"Final realm: {_stats.RealmName}, Qi {_stats.currentQi:F0}/{_stats.MaxQi:F0}, HP {_player.GetComponent<HealthSystem>()?.CurrentHealth:F0}.");
            sb.AppendLine();
            sb.AppendLine("| # | Objective | Seconds | Notes |");
            sb.AppendLine("|---|---|---:|---|");
            for (int i = 0; i < _timings.Count; i++) sb.AppendLine($"| {i + 1} | {_timings[i].step} | {_timings[i].seconds:F1} | {_timings[i].note} |");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine("```");
            sb.Append(_log);
            sb.AppendLine("```");
            Directory.CreateDirectory("ArtSource/Playtests");
            File.WriteAllText("ArtSource/Playtests/VERTICAL_SLICE_RUN.md", sb.ToString());
            Screenshot("end");
            Debug.Log($"Vertical slice bot {outcome}: {total:F0}s. Report: ArtSource/Playtests/VERTICAL_SLICE_RUN.md");
            EditorApplication.delayCall += () => { if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; };
        }
    }
}
