using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Systems
{
    /// <summary>Animates authored Blender pivots using the placed machine's production state.</summary>
    [DisallowMultipleComponent]
    public sealed class WorkshopMachineVisual : MonoBehaviour
    {
        struct Part
        {
            public Transform transform;
            public Quaternion rotation;
            public Vector3 position, axis;
            public bool piston, orbit;
            public float direction;
        }
        [Tooltip("Turns every spinning and orbiting part the other way. Meshing pairs stay " +
                 "meshed because each part's own .001 counter-rotation is preserved.")]
        [SerializeField] bool reverseSpin;

        readonly List<Part> parts = new List<Part>();
        Renderer[] surfaces;
        MachineFeedback feedback;
        MaterialPropertyBlock block;
        float phase, previousActivity = -1, motionSpeed;
        static readonly int ActivityId = Shader.PropertyToID("_Activity");
        public int AnimatedPartCount => parts.Count;
        public float MotionPhase => phase;
        Transform footprintOwner;

        void Start()
        {
            feedback = GetComponentInParent<MachineFeedback>();
            if (feedback != null) { footprintOwner=feedback.transform; PainterlyMeadow.RegisterWorkshop(footprintOwner); }
        }

        void OnDestroy()
        {
            if (!ReferenceEquals(footprintOwner, null)) PainterlyMeadow.RemoveWorkshop(footprintOwner);
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            surfaces = GetComponentsInChildren<Renderer>();
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                bool piston = t.name.StartsWith("Piston_"), orbit = t.name.StartsWith("Orbit_");
                if (!piston && !orbit && !t.name.StartsWith("Spin_")) continue;
                string[] tokens = t.name.Split('_');
                // FBX preserves each source pivot's orientation: these are Blender local axes.
                Vector3 axis = tokens[1] == "X" ? Vector3.right : tokens[1] == "Y" ? Vector3.up : Vector3.forward;
                // Armillary rings turn across their plane; rotating around a circular
                // ring's own normal would be visually indistinguishable from standing still.
                if (orbit && tokens[1] == "X") axis = Vector3.forward;
                else if (orbit && tokens[1] == "Y") axis = Vector3.right;
                parts.Add(new Part { transform=t, rotation=t.localRotation, position=t.localPosition,
                    axis=axis, piston=piston, orbit=orbit, direction=t.name.EndsWith(".001")?-1:1 });
            }
        }

        void LateUpdate()
        {
            if (feedback == null) feedback = GetComponentInParent<MachineFeedback>();
            bool working = feedback != null && feedback.CurrentStatus == MachineFeedback.Status.Running;
            bool connected = feedback != null && feedback.CurrentStatus == MachineFeedback.Status.Passive;
            float activity = working ? 1 : connected ? .35f : 0;
            if (activity != previousActivity)
            {
                // A script reload during Play Mode keeps the component but not these
                // non-serialized fields, and Awake does not run again.
                block ??= new MaterialPropertyBlock();
                surfaces ??= GetComponentsInChildren<Renderer>();
                foreach (var surface in surfaces)
                {
                    if(surface == null) continue;
                    surface.GetPropertyBlock(block); block.SetFloat(ActivityId,activity); surface.SetPropertyBlock(block);
                }
                previousActivity = activity;
            }
            // Freeze immediately when starved, blocked, paused, or put on standby.
            if (!working && !connected) { motionSpeed = 0f; return; }
            // Ease into motion after a batch starts. Blocking or standby still stops
            // immediately, so the moving parts truthfully represent production.
            motionSpeed = Mathf.Lerp(motionSpeed, working ? 100f : 28f, 1f - Mathf.Exp(-6f * Time.deltaTime));
            phase = Mathf.Repeat(phase + Time.deltaTime * motionSpeed, 360f);
            // Pistons are driven by cos(phase), which is symmetric, so only rotations care.
            float spin = reverseSpin ? -1f : 1f;
            foreach (var part in parts)
            {
                if (!working && !part.orbit) continue;
                if (part.piston)
                    part.transform.localPosition = part.position - part.rotation * part.axis * (.14f * (1f-Mathf.Cos(phase*Mathf.Deg2Rad)));
                else
                    part.transform.localRotation = part.rotation * Quaternion.AngleAxis(phase*part.direction*spin,part.axis);
            }
        }

        void OnDisable()
        {
            foreach(var part in parts)
                if(part.transform != null) { part.transform.localPosition=part.position;part.transform.localRotation=part.rotation; }
            phase=0;previousActivity=-1;motionSpeed=0;
        }
    }
}
