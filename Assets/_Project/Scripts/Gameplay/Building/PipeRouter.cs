using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    internal sealed class PipeRouter
    {
        private readonly BuildModeController build;
        internal PipeRouter(BuildModeController build) => this.build = build;

        private static readonly Color HoverTint = new Color(0.55f, 1f, 0.8f);
        private static readonly Color SourceTint = new Color(0.45f, 0.75f, 1f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private IMachineConnectable _pipeSource;
        private MonoBehaviour _pipeSourceMono;
        private IMachineConnectable _pipeHover;
        private MonoBehaviour _pipeHoverMono;
        private SpiritPipeVisual _pipePreview;
        private MonoBehaviour _tinted;
        private readonly List<Renderer> _tintedRenderers = new();
        private MaterialPropertyBlock _tintBlock;
        private float _pipeLength;
        private int _pipeUnits;
        private Vector3 _pipeOpenEnd;
        private bool _pipeOpenEndValid;
        private PipeRoutingMode _pipeRoutingMode = PipeRoutingMode.Rounded;
        public IMachineConnectable PipeSource => _pipeSource;
        public IMachineConnectable PipeHoverTarget => _pipeHover;
        public PipeRoutingMode CurrentPipeRoutingMode => _pipeRoutingMode;
        public string CurrentPipeRoutingModeLabel => SpiritPipeRoute.ModeLabel(_pipeRoutingMode);
        public void CyclePipeRoutingMode()
        {
            if (!build.IsPipeMode) return;
            _pipeRoutingMode = (PipeRoutingMode)(((int)_pipeRoutingMode + 1) % 4);
            NotificationEvent.Publish($"Pipe mode: {CurrentPipeRoutingModeLabel}", NotificationKind.Info);
            UpdatePipeMode();
        }
        internal void StartPipeMode(MachineData pipeData)
        {
            build._selectedMachine = pipeData;
            build.State = BuildModeState.PlacingPipeStart;
            _pipeRoutingMode = build.defaultPipeRoutingMode;
            _pipeSource = null;
            _pipeSourceMono = null;
            build._canPlace = false;
            build._block = PlacementBlock.Warning;
            build._blockDetail = "";
            build._lastRaisedValid = true;
            build._lastRaisedBlock = PlacementBlock.None;
            build._lastRaisedDetail = null;

            _pipePreview = CultivationGame.Core.PoolService.Rent<SpiritPipeVisual>(
                () => new GameObject("PipePreview", typeof(SpiritPipeVisual)), Vector3.zero);
            var go = _pipePreview.gameObject;
            go.name = "PipePreview";
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            _pipePreview.SetPreviewMaterials(build.ghostValidMaterial, build.ghostInvalidMaterial);
            go.SetActive(false);

            BuildModeGhostStartedEvent.Publish(pipeData);
            build.SetValidity(false, PlacementBlock.Warning, "Source required");
        }

        internal void ClearPipeSource()
        {
            _pipeSource = null;
            _pipeSourceMono = null;
            build.State = BuildModeState.PlacingPipeStart;
            if (_pipePreview != null) _pipePreview.gameObject.SetActive(false);
            ClearTint();
        }

        internal void UpdatePipeMode()
        {
            Camera cam = build.AimCamera;
            if (cam == null || _pipePreview == null) return;

            if (build.State == BuildModeState.PlacingPipeEnd && !_pipeSourceMono)
                ClearPipeSource();
            Ray ray = build.AimRay(cam);
            int mask = Physics.DefaultRaycastLayers | build.terrainLayer.value;
            bool hit = PipeTargetPicker.TryPick(ray, mask, build._player, out RaycastHit h, out IMachineConnectable target);
            Vector3 aimPoint = hit ? h.point : ray.GetPoint(25f);

            MonoBehaviour targetMono = null;
            if (hit)
            {
                targetMono = target as MonoBehaviour;
                if (target is QiConduit || targetMono == null) { target = null; targetMono = null; }
            }
            _pipeHover = target;
            _pipeHoverMono = targetMono;
            ApplyTint(targetMono, HoverTint);

            string pipeName = build._selectedMachine != null ? build._selectedMachine.machineName : "Spirit Pipe";

            if (_pipeSource == null)
            {
                _pipePreview.gameObject.SetActive(false);
                if (target == null) { build.SetValidity(false, PlacementBlock.Warning, "Source required"); return; }
                string refusal = DescribeUnusableSource(target);
                if (refusal != null) { build.SetValidity(false, PlacementBlock.Obstructed, refusal); return; }
                build.SetValidity(true, PlacementBlock.None, target is SpiritPipe
                    ? $"Source: open pipe end — carry the run onward · {CurrentPipeRoutingModeLabel}"
                    : $"Source: {Name(target)} · {CurrentPipeRoutingModeLabel} (R cycles)");
                return;
            }

            // Source chosen: preview the run to the aim point / hovered machine.
            Vector3 a = SpiritPipeVisual.AnchorFor(_pipeSourceMono, aimPoint);
            Vector3 b;
            bool hoveringOther = target != null && targetMono != _pipeSourceMono;
            if (hoveringOther) b = SpiritPipeVisual.AnchorFor(targetMono, a);
            else b = new Vector3(aimPoint.x, a.y, aimPoint.z);
            var route = hoveringOther ? SpiritPipeRoute.Between(_pipeSourceMono, targetMono, _pipeRoutingMode) :
                SpiritPipeRoute.Build(SpiritPipeRoute.Endpoint(_pipeSourceMono, b, true),new SpiritPipeRoute.Socket(b,(a-b).normalized),
                    SpiritPipeVisual.MachineBounds(_pipeSourceMono),null,_pipeRoutingMode);
            _pipeLength = SpiritPipeRoute.Length(route);
            _pipeUnits = CostUnitsFor(_pipeLength);
            _pipePreview.gameObject.SetActive(true);
            _pipePreview.Layout(route);
            string cost = BuildCostService.CostText(build._selectedMachine, _pipeUnits);
            string run = $"{_pipeLength:F1} m · {cost}";

            if (target == null)
            {
                // Ending on open ground lays the run to a free end, which the next pipe
                // continues from. That is how a delivery reaches past one run's length
                // without a chest parked in the middle as a relay.
                _pipeOpenEnd = b;
                _pipeOpenEndValid = _pipeLength <= build.EffectivePipeLength;
                _pipePreview.SetPreviewValid(_pipeOpenEndValid);
                if (!_pipeOpenEndValid)
                {
                    build.SetValidity(false, PlacementBlock.TooLong,
                        $"Too long ({_pipeLength:F0} m, max {build.EffectivePipeLength:F0} m)");
                    return;
                }
                string shortfall = build.DescribeMissingResources(build._selectedMachine, _pipeUnits);
                if (shortfall != null)
                {
                    _pipePreview.SetPreviewValid(false);
                    build.SetValidity(false, PlacementBlock.MissingResources, $"Need {shortfall}");
                    return;
                }
                build.SetValidity(true, PlacementBlock.None,
                    $"{CurrentPipeRoutingModeLabel} · {Name(_pipeSource)} → open end · {run} · continue from here or click a machine");
                return;
            }
            _pipeOpenEndValid = false;
            if (!hoveringOther)
            {
                _pipePreview.SetPreviewValid(false);
                build.SetValidity(false, PlacementBlock.Obstructed, "Pick a different machine as the destination");
                return;
            }
            if (target is SpiritPipe)
            {
                _pipePreview.SetPreviewValid(false);
                build.SetValidity(false, PlacementBlock.Obstructed, "Pipes join end to end — start the next run from that pipe's open end");
                return;
            }
            if (target.InputInventory == null)
            {
                _pipePreview.SetPreviewValid(false);
                build.SetValidity(false, PlacementBlock.Obstructed, $"{Name(target)} takes no input — pick a Crusher, Furnace or Storage");
                return;
            }
            if (_pipeLength > build.EffectivePipeLength)
            {
                _pipePreview.SetPreviewValid(false);
                build.SetValidity(false, PlacementBlock.TooLong, $"Too long ({_pipeLength:F0} m, max {build.EffectivePipeLength:F0} m)");
                return;
            }
            if (IsAlreadyConnected(_pipeSource, target))
            {
                _pipePreview.SetPreviewValid(false);
                build.SetValidity(false, PlacementBlock.Obstructed, $"{Name(_pipeSource)} already feeds {Name(target)}");
                return;
            }
            string missing = build.DescribeMissingResources(build._selectedMachine, _pipeUnits);
            if (missing != null)
            {
                _pipePreview.SetPreviewValid(false);
                build.SetValidity(false, PlacementBlock.MissingResources, $"Need {missing}");
                return;
            }

            _pipePreview.SetPreviewValid(true);
            build.SetValidity(true, PlacementBlock.None, $"{CurrentPipeRoutingModeLabel} · {Name(_pipeSource)} → {Name(target)} · {run}");
        }

        internal void PipeClick()
        {
            UpdatePipeMode();
            if (_pipeSource == null)
            {
                if (_pipeHover == null || !build._canPlace)
                {
                    NotificationEvent.Publish(string.IsNullOrEmpty(build._blockDetail) ? "Click a machine or an open pipe end first"
                        : build._blockDetail, NotificationKind.Warning);
                    return;
                }
                build.State = BuildModeState.PlacingPipeEnd;
                _pipeSource = _pipeHover;
                _pipeSourceMono = _pipeHoverMono;
                ApplyTint(_pipeSourceMono, SourceTint);
                return;
            }
            if (!build._canPlace)
            {
                NotificationEvent.Publish(string.IsNullOrEmpty(build._blockDetail) ? "Cannot lay the pipe here"
                    : build._blockDetail, NotificationKind.Warning);
                return;
            }
            var pipe = _pipeHover == null && _pipeOpenEndValid
                ? TryPlacePipeToOpenEnd(build._selectedMachine, _pipeSource, _pipeOpenEnd)
                : TryPlacePipe(build._selectedMachine, _pipeSource, _pipeHover, false);
            if (pipe != null) ClearPipeSource(); // stay in the tool for the next run
        }

        /// <summary>
        /// Lays a Spirit Pipe from <paramref name="source"/>'s output to <paramref name="destination"/>'s
        /// input, charging the build cost per started segment. Shared by the pipe tool and
        /// scripted playtests. Returns the pipe or null (with a toast saying why).
        /// </summary>
        public SpiritPipe TryPlacePipe(MachineData pipeData, IMachineConnectable source, IMachineConnectable destination,
            bool endPlacement = false)
        {
            if (pipeData == null || source == null || destination == null) return null;
            if (!PipeUnlocked(pipeData)) return null;
            var sm = source as MonoBehaviour;
            var dm = destination as MonoBehaviour;
            if (sm == null || dm == null || sm == dm) return null;
            string refusal = DescribeUnusableSource(source);
            if (refusal != null) { NotificationEvent.Publish(refusal, NotificationKind.Warning); return null; }
            if (destination is SpiritPipe)
            {
                NotificationEvent.Publish("Pipes join end to end — start the next run from that pipe's open end", NotificationKind.Warning);
                return null;
            }
            if (destination.InputInventory == null)
            {
                NotificationEvent.Publish($"{Name(destination)} takes no input", NotificationKind.Warning);
                return null;
            }
            if (IsAlreadyConnected(source, destination))
            {
                NotificationEvent.Publish($"{Name(source)} already feeds {Name(destination)}", NotificationKind.Warning);
                return null;
            }

            var route = SpiritPipeRoute.Between(sm, dm, _pipeRoutingMode);
            return BuildPipe(pipeData, source, destination, route, endPlacement);
        }

        /// <summary>
        /// Lays a run from <paramref name="source"/> to a free-standing end. The run carries
        /// nothing yet; the next run starts from this end, and the chain only flows once its
        /// last pipe reaches a machine. This is what carries items past one run's reach.
        /// </summary>
        public SpiritPipe TryPlacePipeToOpenEnd(MachineData pipeData, IMachineConnectable source, Vector3 endPoint)
        {
            if (pipeData == null || source == null) return null;
            if (!PipeUnlocked(pipeData)) return null;
            if (source is not MonoBehaviour sm || sm == null) return null;
            string refusal = DescribeUnusableSource(source);
            if (refusal != null) { NotificationEvent.Publish(refusal, NotificationKind.Warning); return null; }

            var socket = SpiritPipeRoute.Endpoint(sm, endPoint, true);
            var route = SpiritPipeRoute.Build(socket, new SpiritPipeRoute.Socket(endPoint, (socket.point - endPoint).normalized),
                SpiritPipeVisual.MachineBounds(sm), null, _pipeRoutingMode);
            return BuildPipe(pipeData, source, null, route, false);
        }

        /// <summary>Why this endpoint cannot feed a new run, or null when it can.</summary>
        private static string DescribeUnusableSource(IMachineConnectable source)
        {
            if (source == null) return "Source required";
            if (source is SpiritPipe pipe)
            {
                if (pipe.IsOpenEnded) return null;
                return pipe.IsConnected
                    ? $"That pipe already delivers to {Name(pipe.Destination)} — a pipe feeds one destination"
                    : "That pipe has no source yet";
            }
            return source.OutputInventory is null or SealedBuffer
                ? $"{Name(source)} has no output — start from a machine that produces items"
                : null;
        }

        /// <summary>Pipes open with Qi Refinement; Mortal carries by hand (GAME_DESIGN 5.2).</summary>
        private bool PipeUnlocked(MachineData pipeData)
        {
            if (build._playerStats == null || pipeData.IsUnlockedAt(build._playerStats.currentRealm)) return true;
            string realm = pipeData.requiredCultivationRealm.realmName;
            NotificationEvent.Publish($"{pipeData.machineName} requires {realm} — carry by hand until then",
                NotificationKind.Warning);
            return false;
        }

        private SpiritPipe BuildPipe(MachineData pipeData, IMachineConnectable source, IMachineConnectable destination,
            List<Vector3> route, bool endPlacement)
        {
            var sm = source as MonoBehaviour;
            Vector3 a = route[0], b = route[route.Count - 1];
            float length = SpiritPipeRoute.Length(route);
            if (length > build.EffectivePipeLength)
            {
                NotificationEvent.Publish($"Too long ({length:F0} m, max {build.EffectivePipeLength:F0} m)", NotificationKind.Warning);
                return null;
            }
            int units = CostUnitsFor(length);
            string missing = build.DescribeMissingResources(pipeData, units);
            if (missing != null)
            {
                NotificationEvent.Publish($"{pipeData.machineName}: need {missing}", NotificationKind.Warning);
                return null;
            }

            var placed = MachineBehaviour.Spawn(pipeData, (a + b) * .5f, Quaternion.identity);
            if (!placed) return null;
            build.Costs.DeductBuildResources(pipeData, units);

            var pipe = placed.GetComponent<SpiritPipe>();
            pipe.SetCostUnits(units);
            pipe.SetRoutingMode(_pipeRoutingMode);
            if (destination != null) pipe.Connect(source, destination);
            else pipe.OpenEnd(source, b);

            // Continuing from an open end couples the upstream run to this one, which is
            // what turns two runs into a single delivery.
            if (source is SpiritPipe upstream) upstream.Connect(upstream.Source, pipe);

            MachinePlacedEvent.Publish(pipeData, placed.transform.position, Quaternion.identity);
            string ending = destination != null ? Name(destination) : "open end";
            NotificationEvent.Publish(
                $"{pipeData.machineName} laid: {Name(source)} → {ending} ({length:F0} m, {BuildCostService.CostText(pipeData, units)})",
                NotificationKind.Success);

            if (endPlacement) build.CancelPlacement();
            return pipe;
        }

        /// <summary>
        /// Takes a run out of a chain. The run feeding it is left open-ended, so the player can
        /// simply lay a replacement from that end; runs it fed have lost their supply and are
        /// refunded, the same treatment a pipe left dangling by a removed machine gets.
        /// </summary>
        internal void DetachChainNeighbours(SpiritPipe removed)
        {
            var pipes = SpiritPipe.All;
            for (int i = pipes.Count - 1; i >= 0; i--)
            {
                var other = pipes[i];
                if (other == null || other == removed) continue;
                if (ReferenceEquals(other.Destination, removed)) other.OpenEndHere();
                else if (ReferenceEquals(other.Source, removed)) build.Dismantle(null, other);
            }
        }

        public int CostUnitsFor(float length) => Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(0.5f, build.pipeCostSegment) - 0.001f));

        private static bool IsAlreadyConnected(IMachineConnectable source, IMachineConnectable destination)
        {
            var pipes = SpiritPipe.All;
            for (int i = 0; i < pipes.Count; i++)
            {
                var pipe = pipes[i];
                if (pipe.IsConnected && ReferenceEquals(pipe.Source, source) && ReferenceEquals(pipe.Destination, destination))
                    return true;
            }
            return false;
        }

        private static string Name(IMachineConnectable m)
        {
            if (m == null) return "?";
            if (m.MachineData != null && !string.IsNullOrEmpty(m.MachineData.machineName)) return m.MachineData.machineName;
            return m is MonoBehaviour mb ? mb.name : "machine";
        }

        internal void ApplyTint(MonoBehaviour target, Color tint)
        {
            if (target == _tinted && target != null) { return; }
            ClearTint();
            if (target == null) return;
            _tinted = target;
            _tintBlock ??= new MaterialPropertyBlock();
            foreach (var r in target.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r.name == "StatusLamp") continue;
                r.GetPropertyBlock(_tintBlock);
                _tintBlock.SetColor(BaseColorId, tint);
                r.SetPropertyBlock(_tintBlock);
                _tintedRenderers.Add(r);
            }
        }

        internal void ClearTint()
        {
            foreach (var r in _tintedRenderers)
                if (r != null) r.SetPropertyBlock(null);
            _tintedRenderers.Clear();
            _tinted = null;
        }


        internal void Reset()
        {
            if (_pipePreview) CultivationGame.Core.PoolService.Return(_pipePreview.gameObject);
            ClearTint();
            _pipePreview = null;
            _pipeSource = _pipeHover = null;
            _pipeSourceMono = _pipeHoverMono = null;
            _pipeOpenEndValid = false;
        }
    }
}
