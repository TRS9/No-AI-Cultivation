using CultivationGame.Data;
using UnityEngine;
using UnityEngine.AI;
using Activity = CultivationGame.Data.WorkshopSchedule.Activity;

namespace CultivationGame.Systems
{
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class WorkshopResident : MonoBehaviour
    {
        public WorkshopSchedule schedule;
        [Range(0, 2)] public int resident;
        public Animator visual;
        private NavMeshAgent agent;
        private Activity duty;
        private int waypoint, pose;
        private float retry, waitUntil;
        private bool arrived;
        private Vector3 destination;
        private Vector3 restPosition;
        private ParticleSystem motes;
        private GroundRune seal;
        public bool AtStation => arrived;
        public Activity Duty => duty;
        private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
        private static readonly int Watch = Animator.StringToHash("Base Layer.Watch");
        private static readonly int Prepare = Animator.StringToHash("Base Layer.Prepare");
        private static readonly int Meditate = Animator.StringToHash("Base Layer.Meditate");

        private void Start()
        {
            agent = GetComponent<NavMeshAgent>();
            // NavMeshSurface registers its baked data in OnEnable. Wait until Start
            // before activating agents in the additively loaded hub.
            agent.enabled = true;
            if (!agent.isOnNavMesh || !schedule || !visual)
            {
                enabled = false;
                return;
            }
            visual.applyRootMotion = false;
            restPosition = visual.transform.localPosition;
            duty = schedule.Duty(ValleyJourney.State.daylight, resident);
            SelectDestination();
        }

        private void SelectDestination()
        {
            arrived = false;
            if (seal) seal.SetHeld(false);
            ParticleEffects.Release(ref motes);
            retry = Time.time + 2;
            agent.isStopped = false;
            agent.updateRotation = true;
            if (NavMesh.SamplePosition(schedule.Goal(duty, waypoint), out var target, .85f, agent.areaMask))
            {
                destination = target.position;
                agent.SetDestination(destination);
            }
            else destination = schedule.Goal(duty, waypoint);
        }

        private void Pose(int id)
        {
            if (pose == id) return;
            pose = id;
            visual.CrossFadeInFixedTime(id, id == Meditate ? .55f : .22f);
        }

        private void OnDisable()
        {
            if (seal && gameObject.activeInHierarchy) seal.SetHeld(false);
            ParticleEffects.Release(ref motes);
        }

        private void Update()
        {
            if (!agent.isOnNavMesh || Time.deltaTime <= 0) return;
            var next = schedule.Duty(ValleyJourney.State.daylight, resident);
            if (duty != next)
            {
                duty = next;
                waypoint = 0;
                SelectDestination();
            }
            // The navigation mesh stops at the bench clearance. Only the visual approaches the rim.
            Vector3 offsetPose = restPosition;
            if (arrived && duty == Activity.Prepare) offsetPose += Vector3.forward * .37f;
            if (arrived && duty == Activity.Meditate) offsetPose += Vector3.down * .075f;
            visual.transform.localPosition = Vector3.MoveTowards(visual.transform.localPosition, offsetPose, .86f * Time.deltaTime);
            if (agent.pathPending) return;
            if (!arrived)
            {
                Vector3 offset = destination - transform.position;
                offset.y = 0;
                if (offset.sqrMagnitude > .065f)
                {
                    bool walking = agent.velocity.sqrMagnitude > .02f;
                    Pose(walking ? Walk : Watch);
                    visual.speed = walking ? Mathf.Clamp(agent.velocity.magnitude / 1.6f, .35f, 1.25f) : 1;
                    if (Time.time >= retry && (!walking || agent.pathStatus != NavMeshPathStatus.PathComplete))
                        SelectDestination();
                    return;
                }
                arrived = true;
                agent.isStopped = true;
                agent.updateRotation = false;
                visual.speed = 1;
                waitUntil = Time.time + 2.7f + .5f * waypoint;
            }
            if (duty == Activity.Patrol)
            {
                Pose(Watch);
                if (Time.time >= waitUntil)
                {
                    waypoint = (waypoint + 1) % schedule.rounds.Length;
                    SelectDestination();
                }
                return;
            }

            var facing = Quaternion.Euler(0, duty == Activity.Prepare ? 180 : 120, 0);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, 175 * Time.deltaTime);
            if (Quaternion.Angle(transform.rotation, facing) > 15)
            {
                Pose(Watch);
                return;
            }
            Pose(duty == Activity.Prepare ? Prepare : Meditate);
            if (motes) return;
            if (duty == Activity.Meditate)
            {
                if (!seal) seal = GroundRune.Create("Practice seal", transform, transform.position, new Color(.25f, .94f, .8f), 1.94f);
                if (seal)
                {
                    seal.SetAnchor(transform.position);
                    seal.SetHeld(true);
                }
                motes = ParticleEffects.Attach(transform, Vector3.up * .15f, "MeditationMotes");
            }
            else motes = ParticleEffects.Attach(transform, new Vector3(0, 1.14f, .86f), "InexhaustibleMotes", new Color(.26f, .95f, .74f));
            motes.Play();
        }
    }
}
