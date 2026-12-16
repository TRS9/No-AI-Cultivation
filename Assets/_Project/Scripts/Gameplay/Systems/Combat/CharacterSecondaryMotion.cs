using System;
using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Systems
{
    /// <summary>Bounded, length-preserving spring chains for the Blender-authored cloth and hair bones.</summary>
    [DefaultExecutionOrder(350)]
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterSecondaryMotion : MonoBehaviour
    {
        private sealed class Joint
        {
            public Transform bone;
            public Quaternion rest;
            public float length;
            public Vector3 tip, velocity;
            public bool cloth;
            public float variation;
            public float phase;
            public float rootSide;
            public int segment;
            public bool fringe;
            public bool apron, front, left, longHair;
        }

        private readonly List<Joint> joints = new List<Joint>();
        private Animator animator;
        private Transform leftThigh, leftShin, rightThigh, rightShin, leftFoot, rightFoot, hips, chest;
        private Vector3 previousAnchor;
        private Vector3 previousRootVelocity;
        private Vector3 modelForwardLocal = Vector3.forward;
        private bool initialized;
        private float simulationTime;
        public int JointCount => joints.Count;
        public int ResetCount { get; private set; }
        public float MaximumDeflection { get; private set; }
        public float MaximumLegFollow { get; private set; }
        public float MaximumHairDeflection { get; private set; }

        private void Awake() => Configure();

        public void Configure()
        {
            RestoreRest();
            joints.Clear();
            animator = GetComponent<Animator>();
            var skin = GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin != null)
            {
                Vector3 forward = -skin.transform.up;
                forward.y = 0;
                if (forward.sqrMagnitude > .01f) modelForwardLocal = transform.InverseTransformDirection(forward.normalized);
            }
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                if (!bone.name.StartsWith("Spring_", StringComparison.Ordinal)) continue;
                Transform child = null;
                foreach (Transform candidate in bone)
                    if (candidate.name.StartsWith("Spring_", StringComparison.Ordinal)) { child = candidate; break; }
                float length = child != null ? child.localPosition.magnitude : bone.localPosition.magnitude;
                if (length < .001f) continue;
                int hash = 17;
                // Adjacent Blender suffixes previously changed stiffness by only
                // 1/1023. Hash the entire lock once so tips lag their own roots.
                int last = bone.name.LastIndexOf('_');
                string strand = last > 0 ? bone.name.Substring(0, last) : bone.name;
                foreach (char c in strand) hash = unchecked(hash * 31 + c);
                hash = unchecked((hash ^ (hash >> 16)) * 0x45d9f3b);
                hash ^= hash >> 16;
                joints.Add(new Joint { bone = bone, rest = bone.localRotation, length = length,
                    variation = (hash & 1023) / 1023f,
                    phase = ((hash >> 10) & 1023) * .006136f,
                    rootSide = Mathf.Clamp(transform.InverseTransformPoint(bone.position).x / .11f, -1, 1),
                    segment = int.TryParse(bone.name.Substring(bone.name.LastIndexOf('_') + 1), out int segment) ? segment : 0,
                    fringe = bone.name.Contains("Fringe"),
                    apron = bone.name.Contains("Sash"),
                    front = bone.name.Contains("Front") || bone.name.Contains("Sash"),
                    left = bone.name.Contains("L_"),
                    longHair = bone.name.Contains("Lock") || bone.name.Contains("Tail"),
                    cloth = bone.name.Contains("Coat") || bone.name.Contains("Sash") });
            }
            // Parents must be solved before their children, independently of FBX traversal order.
            joints.Sort((a, b) => Depth(a.bone).CompareTo(Depth(b.bone)));
            if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            {
                leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                leftShin = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                rightShin = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            }
            initialized = false;
        }

        private static int Depth(Transform t) { int n = 0; while (t.parent != null) { n++; t = t.parent; } return n; }
        private void OnEnable() => initialized = false;
        private void LateUpdate()
        {
            // Far characters use the static distance silhouette. Restart from rest
            // when they return, avoiding both distant simulation cost and stale tips.
            var camera = Camera.main;
            if (camera != null && (camera.transform.position - transform.position).sqrMagnitude > 3600)
            { RestoreRest(); initialized = false; return; }
            Simulate(Time.deltaTime);
        }
        private void OnDisable() { RestoreRest(); initialized = false; }

        private void RestoreRest()
        {
            foreach (var joint in joints) if (joint.bone != null) joint.bone.localRotation = joint.rest;
        }

        public void ResetSimulation()
        {
            RestoreRest();
            foreach (var joint in joints)
            {
                if (joint.bone == null) continue;
                joint.tip = joint.bone.position + joint.bone.up * WorldLength(joint);
                joint.velocity = Vector3.zero;
            }
            previousAnchor = transform.position;
            previousRootVelocity = Vector3.zero;
            simulationTime = 0;
            MaximumDeflection = 0;
            MaximumLegFollow = 0;
            MaximumHairDeflection = 0;
            initialized = true;
            ResetCount++;
        }

        private static float WorldLength(Joint joint) => joint.length * Mathf.Abs(joint.bone.lossyScale.y);

        /// <summary>Public for deterministic animation review and stability tests; does not move the actor root.</summary>
        public void Simulate(float deltaTime)
        {
            if (joints.Count == 0) return;
            if (!initialized || (transform.position - previousAnchor).sqrMagnitude > 4f || deltaTime > .2f)
            { ResetSimulation(); return; }
            if (deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            // Restore immediately before solving, after animation has updated its
            // parents. Keeping the finished pose through Update also lets other
            // systems observe the real rendered hair pose.
            RestoreRest();
            Vector3 translation = transform.position - previousAnchor;
            Vector3 rootVelocity = translation / deltaTime;
            Vector3 inertia = Vector3.ClampMagnitude((rootVelocity - previousRootVelocity) / deltaTime, 25);
            previousRootVelocity = rootVelocity;
            previousAnchor = transform.position;
            float dt = Mathf.Min(deltaTime, 1f / 15f);
            simulationTime += dt;
            int steps = Mathf.CeilToInt(dt * 120);
            float step = dt / steps;
            MaximumDeflection = 0;
            MaximumLegFollow = 0;
            MaximumHairDeflection = 0;
            foreach (var joint in joints)
            {
                if (joint.bone == null || joint.bone.parent == null) continue;
                // Translate tips with the actor before integrating relative motion.
                // The former 3 m/s world velocity cap could not follow a sprint,
                // forcing every lock against the same angular limit.
                joint.tip += translation;
                Vector3 anchor = joint.bone.position;
                Quaternion restWorld = joint.bone.parent.rotation * joint.rest;
                // The upper cloth follows the advancing thigh before inertial
                // motion is solved. A long robe needs this animation response:
                // tip-only collision cannot prevent a knee crossing its middle.
                if (joint.cloth && hips != null)
                {
                    var thigh = joint.left ? leftThigh : rightThigh;
                    var shin = joint.left ? leftShin : rightShin;
                    if (thigh != null && shin != null)
                    {
                        Vector3 forward = transform.TransformDirection(modelForwardLocal).normalized;
                        Vector3 leg = (shin.position - thigh.position).normalized;
                        float swing = Mathf.Atan2(Vector3.Dot(leg, forward), Mathf.Max(.001f, -Vector3.Dot(leg, transform.up))) * Mathf.Rad2Deg;
                        bool apron = joint.apron;
                        if (apron && leftThigh != null && leftShin != null && rightThigh != null && rightShin != null)
                        {
                            Vector3 other = (leftShin.position - leftThigh.position).normalized;
                            swing = Mathf.Max(swing, Mathf.Atan2(Vector3.Dot(other, forward), Mathf.Max(.001f, -Vector3.Dot(other, transform.up))) * Mathf.Rad2Deg);
                        }
                        // Solve in gravity space. Inheriting every parent angle used to
                        // lift the entire hem horizontally when the knee came forward.
                        Vector3 outward = joint.front ? forward : -forward;
                        float lift = Mathf.Max(0, joint.front ? swing : -swing);
                        float follow = apron ? Mathf.Min(lift * .65f, 35) :
                            joint.segment == 0 ? Mathf.Min(lift * .84f, 46) :
                            joint.segment == 1 ? Mathf.Min(lift * .65f, 33) : 0;
                        var foot = joint.left ? leftFoot : rightFoot;
                        if (!joint.front && foot != null && joint.segment > 0)
                        {
                            Vector3 calf = (foot.position - shin.position).normalized;
                            float bend = Mathf.Atan2(Vector3.Dot(calf, outward), Mathf.Max(.001f, -calf.y)) * Mathf.Rad2Deg;
                            float support = Mathf.InverseLerp(.08f, .32f, Vector3.Dot(foot.position - thigh.position, outward));
                            float sweep = Mathf.Clamp(bend, 0, 80) * support;
                            follow = Mathf.Max(follow, sweep * (joint.segment == 1 ? .68f : .89f));
                        }
                        Vector3 desired = Vector3.RotateTowards(Vector3.down, outward, follow * Mathf.Deg2Rad, 0);
                        restWorld = Quaternion.FromToRotation(restWorld * Vector3.up, desired) * restWorld;
                        MaximumLegFollow = Mathf.Max(MaximumLegFollow, follow);
                    }
                }
                float flexibility = Mathf.Clamp01(joint.segment / 4f);
                float airflow = Mathf.Clamp01(rootVelocity.magnitude / 6.5f);
                if (joint.longHair && chest != null && joint.segment > 0)
                {
                    // Bound accumulated curl, while preserving the original head attachment.
                    Vector3 backward = -transform.TransformDirection(modelForwardLocal);
                    float angle = 12 + airflow * Mathf.Lerp(29, 49, joint.variation);
                    Vector3 guide = Vector3.RotateTowards(Vector3.down, backward, angle * Mathf.Deg2Rad, 0);
                    guide += transform.right * joint.rootSide * (.19f - flexibility * .26f);
                    Vector3 original = restWorld * Vector3.up;
                    Vector3 desired = Vector3.Slerp(original, guide.normalized, .64f);
                    restWorld = Quaternion.FromToRotation(original, desired) * restWorld;
                }
                Vector3 restDirection = restWorld * Vector3.up;
                float length = WorldLength(joint);
                Vector3 target = anchor + restDirection * length;
                float stiffness = joint.cloth ? (joint.segment == 0 ? 230 : 140) : joint.fringe ? 220 :
                    Mathf.Lerp(170, 48, flexibility) * Mathf.Lerp(.78f, 1.26f, joint.variation);
                float phase = simulationTime * (1.3f + joint.variation * 1.55f) + joint.phase - joint.segment * .78f;
                float wave = Mathf.Sin(phase) + airflow * .45f * Mathf.Sin(phase * 2.3f + joint.phase);
                float spread = joint.cloth || joint.fringe ? 0f : joint.rootSide * airflow * (.25f + flexibility * .4f);
                Vector3 breeze = transform.right * (wave * (joint.cloth ? .11f : .15f + flexibility * .32f) + spread);
                breeze += DayNightCycle.Breeze * (joint.cloth ? .08f : joint.fringe ? .02f : .07f + flexibility * .14f);
                Vector3 gravity = Vector3.down * (joint.cloth ? 1.4f : .38f);
                // Limit wind load relative to segment length and restoring force.
                // Long locks used to hit the same hard stop throughout a sprint.
                float dragScale = joint.cloth ? .25f : joint.fringe ? .035f :
                    Mathf.Min(Mathf.Lerp(.12f, .52f, flexibility), stiffness * length * .09f) *
                    Mathf.Lerp(.66f, 1.2f, joint.variation);
                Vector3 drag = -rootVelocity * dragScale;
                for (int i = 0; i < steps; i++)
                {
                    Vector3 before = joint.tip;
                    joint.velocity += ((target - joint.tip) * stiffness + gravity + breeze + drag - inertia * (joint.cloth ? .15f : .12f + flexibility * .25f)) * step;
                    joint.velocity *= Mathf.Exp(-(joint.cloth ? 15 : joint.fringe ? 11 : Mathf.Lerp(8, 3.4f, flexibility)) * step);
                    joint.tip += joint.velocity * step;
                    Vector3 direction = (joint.tip - anchor).normalized;
                    if (direction.sqrMagnitude < .5f) direction = restDirection;
                    float limit = joint.cloth ? (joint.apron ? 9 : 9 + joint.segment * 6) :
                        joint.fringe ? 5 : Mathf.Lerp(9, chest != null ? 25 : 42, flexibility);
                    direction = Vector3.RotateTowards(restDirection, direction, limit * Mathf.Deg2Rad, 0).normalized;
                    joint.tip = anchor + direction * length;
                    if (joint.cloth)
                    {
                        // These capsules follow the animated thighs and torso. They do not participate
                        // in gameplay physics or interact with the player's collision capsule.
                        AvoidClothSegment(anchor, ref joint.tip, leftThigh, leftShin, .105f);
                        AvoidClothSegment(anchor, ref joint.tip, rightThigh, rightShin, .105f);
                        if (!joint.front && joint.segment > 0)
                            AvoidClothSegment(anchor, ref joint.tip, joint.left ? leftShin : rightShin,
                                joint.left ? leftFoot : rightFoot, .09f);
                        AvoidCapsule(ref joint.tip, hips, chest, .116f);
                        direction = Vector3.RotateTowards(restDirection, (joint.tip - anchor).normalized,
                            limit * Mathf.Deg2Rad, 0).normalized;
                        joint.tip = anchor + direction * length;
                    }
                    else if (joint.longHair)
                    {
                        // Independent long locks must remain outside the animated shoulder/torso volume.
                        AvoidClothSegment(anchor, ref joint.tip, hips, chest, .17f);
                        // Keep the rear locks behind the shoulders during the head bob.
                        if (chest != null && joint.segment > 0)
                        {
                            Vector3 forward = transform.TransformDirection(modelForwardLocal);
                            float penetration = Vector3.Dot(joint.tip - chest.position, forward) + .105f;
                            if (penetration > 0) joint.tip -= forward * penetration;
                        }
                        direction = Vector3.RotateTowards(restDirection, (joint.tip - anchor).normalized,
                            limit * Mathf.Deg2Rad, 0).normalized;
                        joint.tip = anchor + direction * length;
                    }
                    joint.velocity = Vector3.ClampMagnitude((joint.tip - before) / step, 6);
                }
                Vector3 finalDirection = (joint.tip - anchor).normalized;
                joint.bone.rotation = Quaternion.FromToRotation(restDirection, finalDirection) * restWorld;
                MaximumDeflection = Mathf.Max(MaximumDeflection, Vector3.Angle(restDirection, finalDirection));
                if (!joint.cloth) MaximumHairDeflection = Mathf.Max(MaximumHairDeflection, Vector3.Angle(restDirection, finalDirection));
            }
        }

        private static void AvoidClothSegment(Vector3 anchor, ref Vector3 tip, Transform start, Transform end, float radius)
        {
            // Sample the cloth span as well as its tip. The final projection in
            // Simulate still enforces the bone length and angular limit.
            for (int sample = 1; sample <= 4; sample++)
            {
                float t = sample * .25f;
                Vector3 point = Vector3.Lerp(anchor, tip, t), before = point;
                AvoidCapsule(ref point, start, end, radius);
                tip += (point - before) / Mathf.Max(t, .5f);
            }
        }

        private static void AvoidCapsule(ref Vector3 point, Transform start, Transform end, float radius)
        {
            if (start == null || end == null) return;
            Vector3 segment = end.position - start.position;
            float t = segment.sqrMagnitude > .00001f ? Mathf.Clamp01(Vector3.Dot(point - start.position, segment) / segment.sqrMagnitude) : 0;
            Vector3 closest = start.position + segment * t;
            Vector3 away = point - closest;
            if (away.sqrMagnitude < radius * radius)
                point = closest + (away.sqrMagnitude > .000001f ? away.normalized : start.forward) * radius;
        }
    }
}
