using UnityEngine;
using UnityEngine.AI;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    /// <summary>Chooses the authored outfit after the spawner assigns enemy data,
    /// then matches animation to actual movement and the existing combat timing.</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class EnemyCastVisual : MonoBehaviour
    {
        public GameObject guardVisual, casterVisual, wolfVisual, serpentVisual;
        EnemyAI ai;
        Animator animator;
        NavMeshAgent agent;
        string state;
        float windupStart, hurtUntil;
        bool dead;
        Vector3 previousPosition;
        static readonly int SpeedId=Animator.StringToHash("MoveSpeed");

        void Awake() { ai=GetComponent<EnemyAI>(); agent=GetComponent<NavMeshAgent>();previousPosition=transform.position; }
        void OnEnable()
        {
            if(!ai)return;
            ai.OnTelegraph+=Telegraph;ai.OnStrike+=Strike;ai.OnHurt+=Hurt;ai.OnDeath+=Death;
        }
        void OnDisable()
        {
            if(!ai)return;
            ai.OnTelegraph-=Telegraph;ai.OnStrike-=Strike;ai.OnHurt-=Hurt;ai.OnDeath-=Death;
        }
        void Start()
        {
            var prefab=ai&&ai.enemyData&&ai.enemyData.archetype==EnemyArchetype.Ranged?casterVisual:guardVisual;
            if(ai&&ai.enemyData)
            {
                string id=ai.enemyData.name;
                if(id=="StoneSerpent"&&serpentVisual)prefab=serpentVisual;
                else if((id=="AshWolf"||id.StartsWith("SpiritBeast"))&&wolfVisual)prefab=wolfVisual;
            }
            if(!prefab)return;
            var body=transform.Find("Body");if(!body)body=transform;
            var visual=Instantiate(prefab,body,false);visual.name="AuthoredCharacter";
            animator=visual.GetComponentInChildren<Animator>();
            if(animator){animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;}
            if(ai&&ai.enemyData&&ai.enemyData.name=="RealmBoss")visual.transform.localScale=Vector3.one*1.1f;
        }
        void Change(string next,float fade=.12f,float start=0)
        {
            if(!animator||state==next)return;state=next;animator.speed=1;animator.CrossFadeInFixedTime(next,fade,0,start);
        }
        void Telegraph(float duration){windupStart=Time.time;state=null;Change("Attack",.1f);}
        void Strike(bool hit){if(!animator)return;state="Strike";animator.speed=1;animator.Play("Attack",0,.42f);}
        void Hurt(float damage){if(dead)return;hurtUntil=Time.time+.28f;state=null;Change("Hurt",.05f);}
        void Death(){dead=true;state=null;Change("Death",.08f);}
        void Update()
        {
            float speed=Time.deltaTime>0?(transform.position-previousPosition).magnitude/Time.deltaTime:0;previousPosition=transform.position;
            if(!animator||dead)return;
            if(Time.time<hurtUntil)return;
            if(ai&&ai.CurrentAttackPhase==EnemyAI.AttackPhase.Windup)
            {
                float duration=ai.enemyData?ai.enemyData.windupTime:.55f;
                animator.speed=0;animator.Play("Attack",0,Mathf.Lerp(.02f,.40f,Mathf.Clamp01((Time.time-windupStart)/Mathf.Max(.05f,duration))));return;
            }
            if(ai&&(ai.CurrentAttackPhase==EnemyAI.AttackPhase.Strike||ai.CurrentAttackPhase==EnemyAI.AttackPhase.Recover)){animator.speed=1;return;}
            Change("Locomotion");
            if(agent&&agent.enabled&&agent.isOnNavMesh)speed=agent.velocity.magnitude;
            animator.SetFloat(SpeedId,speed,.12f,Time.deltaTime);
        }
    }
}
