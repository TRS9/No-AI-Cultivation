using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    /// <summary>Gait and head articulation for the authored non-humanoid meshes.</summary>
    public sealed class BeastArticulation : MonoBehaviour
    {
        struct Joint { public Transform transform; public Quaternion rest; public bool alternate,head,tail; }
        readonly List<Joint> joints=new List<Joint>();
        EnemyAI ai;Vector3 previous;float phase;
        void Start()
        {
            ai=GetComponentInParent<EnemyAI>();previous=ai?ai.transform.position:transform.position;
            foreach(var t in GetComponentsInChildren<Transform>())
                if(t.name.StartsWith("Fore")||t.name.StartsWith("Hind")||t.name.StartsWith("BeastHead")||t.name.StartsWith("BeastTail"))
                    joints.Add(new Joint{transform=t,rest=t.localRotation,alternate=t.name.StartsWith("ForeLeft")||t.name.StartsWith("HindRight"),head=t.name.StartsWith("BeastHead"),tail=t.name.StartsWith("BeastTail")});
        }
        void LateUpdate()
        {
            if(!ai||ai.CurrentState==EnemyState.Dead)return;
            float distance=(ai.transform.position-previous).magnitude;previous=ai.transform.position;
            phase+=Mathf.Min(distance,.2f)*7;
            float stride=Time.deltaTime>0?Mathf.Clamp01(distance/Time.deltaTime*.4f):0;
            foreach(var joint in joints)
            {
                float angle=joint.head?(ai.CurrentAttackPhase==EnemyAI.AttackPhase.Windup?-16:ai.CurrentAttackPhase==EnemyAI.AttackPhase.Strike?24:Mathf.Sin(Time.time*1.2f)*3)
                    :joint.tail?Mathf.Sin(Time.time*1.8f)*13:Mathf.Sin(phase+(joint.alternate?Mathf.PI:0))*25*stride;
                // Blender local X is the sagittal hinge; Z is its vertical tail axis.
                joint.transform.localRotation=joint.rest*Quaternion.AngleAxis(angle,joint.tail?Vector3.forward:Vector3.right);
            }
        }
    }
}
