using CultivationGame.Core;
using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Gameplay.Effects;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>Rounded jade transport tube with fitted bronze unions and length-correct flow UVs.</summary>
    public class SpiritPipeVisual : MonoBehaviour
    {
        public const float Radius=.115f, AnchorHeight=.95f;
        const int Sides=16;
        static Material tubeMaterial,bronzeMaterial,ironMaterial;
        static readonly int LengthId=Shader.PropertyToID("_PipeLength"),FlowId=Shader.PropertyToID("_FlowAmount");
        Mesh mesh;
        MeshRenderer surface;
        MaterialPropertyBlock block;
        readonly List<CapsuleCollider> colliders=new();
        readonly List<Vector3> pickingPoints=new();
        readonly List<Vector3> vertices=new(),normals=new();
        readonly List<Vector2> uv=new();
        readonly List<int> triangles = new();
        readonly List<Color> colors = new();
        readonly List<Vector3> finish = new();
        int ringMaterial;
        readonly Color[] tints = new Color[3];
        readonly Vector3[] finishes = new Vector3[3];
        List<Vector3> route;
        Material previewValid,previewInvalid;
        bool preview,stripped,valid=true;
        float pulse;
        uint fittingVersion;
        int fittingMask;
        public Vector3 PointA=>route!=null?route[0]:transform.position;
        public Vector3 PointB=>route!=null?route[^1]:transform.position;
        public float Length {get;private set;}
        public bool IsLaidOut=>mesh!=null;
        public IReadOnlyList<Vector3> Route=>route;

        public static Vector3 AnchorFor(MonoBehaviour machine,Vector3 towards)=>SpiritPipeRoute.Endpoint(machine,towards,true).point;
        public static Bounds MachineBounds(MonoBehaviour machine)
        {
            bool first=true;var bounds=new Bounds(machine.transform.position,Vector3.one);
            foreach(var r in machine.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled||r is ParticleSystemRenderer||r is LineRenderer||r.GetComponentInParent<SpiritPipeVisual>()!=null)continue;
                if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);
            }
            if(first)foreach(var c in machine.GetComponentsInChildren<Collider>())
            {
                if(!c.enabled||c.isTrigger)continue;
                if(first){bounds=c.bounds;first=false;}else bounds.Encapsulate(c.bounds);
            }
            return bounds;
        }
        public void SetPreviewMaterials(Material good, Material bad)
        {
            preview = true;
            valid = true;
            route = null;
            previewValid = good;
            previewInvalid = bad;
            if (surface) ApplyMaterials();
        }
        public void SetPreviewValid(bool value){if(valid==value&&surface)return;valid=value;ApplyMaterials();}
        public void Layout(MonoBehaviour source,MonoBehaviour destination)
            => Layout(source, destination, PipeRoutingMode.Rounded);

        public void Layout(MonoBehaviour source,MonoBehaviour destination,PipeRoutingMode mode)
        {
            if(source&&destination)Layout(SpiritPipeRoute.Between(source,destination,mode));
        }
        public void Layout(Vector3 a,Vector3 b)=>Layout(new List<Vector3>{a,a==b?b+Vector3.up*.01f:b});
        /// <summary>Lays a run from a machine's output socket to a free-standing end, the shape the
        /// build preview draws, so an open-ended pipe looks exactly like the preview that placed it.</summary>
        public void LayoutToPoint(MonoBehaviour source,Vector3 endPoint)
            => LayoutToPoint(source, endPoint, PipeRoutingMode.Rounded);

        public void LayoutToPoint(MonoBehaviour source,Vector3 endPoint,PipeRoutingMode mode)
        {
            if(!source)return;
            var socket=SpiritPipeRoute.Endpoint(source,endPoint,true);
            var end=new SpiritPipeRoute.Socket(endPoint,(socket.point-endPoint).normalized);
            Layout(SpiritPipeRoute.Build(socket,end,MachineBounds(source),null,mode));
        }
        public void Layout(List<Vector3> points)
        {
            if(points==null||points.Count<2)return;
            bool same=route!=null&&route.Count==points.Count;
            if(same)for(int i=0;i<points.Count;i++)if((route[i]-points[i]).sqrMagnitude>.000001f){same=false;break;}
            if(same)return;
            EnsureMesh();if(!preview)StripPlaceholder();
            route=new List<Vector3>(points);Length=SpiritPipeRoute.Length(route);
            if(!preview)SpiritPipe.InvalidateLayout();
            transform.SetPositionAndRotation((PointA+PointB)*.5f,Quaternion.identity);transform.localScale=Vector3.one;
            vertices.Clear();
            normals.Clear();
            uv.Clear();
            triangles.Clear();
            colors.Clear();
            finish.Clear();
            ringMaterial = 0;
            var local=new List<Vector3>();foreach(var p in route)local.Add(p-transform.position);
            Tube(local, Radius);
            fittingMask=FittingMask();
            fittingVersion=SpiritPipe.LayoutVersion;
            if((fittingMask&1)!=0)Union(local[0],(local[1]-local[0]).normalized);
            if((fittingMask&2)!=0)Union(local[^1],(local[^2]-local[^1]).normalized);
            float distance=0,nextBand=1.6f;
            for(int i=1;i<local.Count;i++)
            {
                var direction=local[i]-local[i-1];float span=direction.magnitude;
                while(nextBand<distance+span)
                {
                    if(nextBand<Length-.65f)Collar(local[i-1]+direction.normalized*(nextBand-distance),direction.normalized,.148f,.055f,1);
                    nextBand+=1.8f;
                }
                distance+=span;
            }
            mesh.Clear();
            mesh.indexFormat = vertices.Count > ushort.MaxValue
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetUVs(3, finish);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            block ??= new MaterialPropertyBlock();
            surface.GetPropertyBlock(block);
            block.SetFloat(LengthId, Length);
            block.SetFloat(FlowId, pulse);
            surface.SetPropertyBlock(block);
            if(!preview)FitColliders(local);
        }
        public void Pulse()=>pulse=1;
        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            FactoryTicker.Ensure();
            SceneRegistry<SpiritPipeVisual>.Register(this);
        }

        private void OnDisable() => SceneRegistry<SpiritPipeVisual>.Unregister(this);

        internal void RefreshFlow(float delta)
        {
            if(preview||!surface)return;
            if(fittingVersion!=SpiritPipe.LayoutVersion)
            {
                fittingVersion=SpiritPipe.LayoutVersion;
                if(fittingMask!=FittingMask()) { var points=route;route=null;Layout(points); }
            }
            if(pulse<=0)return;
            pulse=Mathf.Max(0,pulse-delta*.8f);
            block??=new MaterialPropertyBlock();
            surface.GetPropertyBlock(block);
            block.SetFloat(FlowId,pulse);
            surface.SetPropertyBlock(block);
        }
        int FittingMask()
        {
            int result=3;if(preview||route==null)return result;
            foreach(var pipe in SpiritPipe.All)
            {
                if(pipe.gameObject==gameObject)break;
                if(!pipe.IsConnected)continue;
                var other=pipe.GetComponent<SpiritPipeVisual>();if(!other||!other.IsLaidOut)continue;
                if((PointA-other.PointA).sqrMagnitude<.0001f||(PointA-other.PointB).sqrMagnitude<.0001f)result&=~1;
                if((PointB-other.PointA).sqrMagnitude<.0001f||(PointB-other.PointB).sqrMagnitude<.0001f)result&=~2;
            }
            return result;
        }
        void EnsureMesh()
        {
            if(mesh)return;
            var child=new GameObject("Pipe_Run");child.layer=gameObject.layer;child.transform.SetParent(transform,false);
            mesh=new Mesh{name="Spirit pipe fitted geometry"};mesh.MarkDynamic();child.AddComponent<MeshFilter>().sharedMesh=mesh;
            surface=child.AddComponent<MeshRenderer>();ApplyMaterials();
        }
        void ApplyMaterials()
        {
            if(!surface)return;
            if (preview) surface.sharedMaterial = valid ? previewValid : previewInvalid;
            else
            {
                tubeMaterial=tubeMaterial?tubeMaterial:VisualLibrary.Current.QiFlow;
                bronzeMaterial=bronzeMaterial?bronzeMaterial:VisualLibrary.Current.Bronze;
                ironMaterial=ironMaterial?ironMaterial:VisualLibrary.Current.Iron;
                if(!tubeMaterial)tubeMaterial=Fallback("Pipe jade",new Color(.06f,.25f,.18f),.3f);
                if(!bronzeMaterial)bronzeMaterial=Fallback("Pipe bronze",new Color(.5f,.28f,.1f),.7f);
                if(!ironMaterial)ironMaterial=Fallback("Pipe gasket",new Color(.025f,.04f,.038f),.3f);
                surface.sharedMaterial = tubeMaterial;
                // UV3.z masks flow on the two non-emissive metal fittings.
                tints[0] = Color.white;
                finishes[0] = Vector3.forward;
                CacheFitting(1, bronzeMaterial);
                CacheFitting(2, ironMaterial);
            }
        }
        private void CacheFitting(int index, Material material)
        {
            tints[index] = material.GetColor(ShaderIds.BaseColor).linear;
            finishes[index] = new Vector3(material.GetFloat(ShaderIds.Metallic), material.GetFloat(ShaderIds.Smoothness), 0);
        }

        static Material Fallback(string name,Color color,float metal)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
            material.SetColor(ShaderIds.BaseColor,color);
            material.SetFloat(ShaderIds.Metallic,metal);
            material.SetFloat(ShaderIds.Smoothness,.6f);
            return material;
        }
        void StripPlaceholder()
        {
            if(stripped)return;stripped=true;
            foreach(var r in GetComponentsInChildren<Renderer>(true))if(r!=surface)r.enabled=false;
            foreach(var c in GetComponentsInChildren<Collider>(true))c.enabled=false;
            var obstacle=GetComponent<UnityEngine.AI.NavMeshObstacle>();if(obstacle)Destroy(obstacle);
        }
        void FitColliders(List<Vector3> points)
        {
            PipePickingPath.Simplify(points,pickingPoints);
            points=pickingPoints;
            for(int i=0;i<points.Count-1;i++)
            {
                if(i==colliders.Count)
                {
                    var go=new GameObject("Pipe_PickSegment");
                    go.layer=CultivationGame.Core.PhysicsLayers.Interactable;
                    go.transform.SetParent(transform,false);
                    var col=go.AddComponent<CapsuleCollider>();col.isTrigger=true;col.direction=1;colliders.Add(col);
                }
                var c=colliders[i];var direction=points[i+1]-points[i];
                c.transform.localPosition=(points[i+1]+points[i])*.5f;
                c.transform.localRotation=Quaternion.FromToRotation(Vector3.up,direction.normalized);
                c.radius=.18f;c.height=direction.magnitude+c.radius*2;c.enabled=true;
            }
            for(int i=points.Count-1;i<colliders.Count;i++)colliders[i].enabled=false;
        }
        static void Frame(Vector3 tangent,out Vector3 x,out Vector3 z)
        {
            x=Vector3.Cross(Mathf.Abs(tangent.y)>.95f?Vector3.forward:Vector3.up,tangent).normalized;z=Vector3.Cross(tangent,x).normalized;
        }
        void Tube(List<Vector3> points,float radius)
        {
            int begin=vertices.Count;float distance=0;Vector3 previousX=Vector3.zero;
            for(int i=0;i<points.Count;i++)
            {
                if(i>0)distance+=Vector3.Distance(points[i-1],points[i]);
                Vector3 tangent=(i==0?points[1]-points[0]:i==points.Count-1?points[i]-points[i-1]
                    :(points[i]-points[i-1]).normalized+(points[i+1]-points[i]).normalized).normalized;
                Frame(tangent,out var x,out var z);
                if(i>0)
                {
                    var projected=Vector3.ProjectOnPlane(previousX,tangent);
                    if(projected.sqrMagnitude>.001f)
                    {
                        x=projected.normalized;
                        z=Vector3.Cross(tangent,x).normalized;
                    }
                }
                previousX=x;Ring(points[i],x,z,radius,distance/Mathf.Max(.001f,Length));
                if(i>0)Join(begin+(i-1)*(Sides+1),begin+i*(Sides+1));
            }
        }
        void Ring(Vector3 point,Vector3 x,Vector3 z,float radius,float v)
        {
            for(int i=0;i<=Sides;i++)
            {
                float angle=i*Mathf.PI*2/Sides;var normal=x*Mathf.Cos(angle)+z*Mathf.Sin(angle);
                colors.Add(tints[ringMaterial]);
                finish.Add(finishes[ringMaterial]);
                vertices.Add(point+normal*radius);normals.Add(normal);uv.Add(new Vector2(i/(float)Sides,v));
            }
        }
        void Join(int a,int b)
        {
            for(int i=0;i<Sides;i++){var t=triangles;t.Add(a+i);t.Add(a+i+1);t.Add(b+i);t.Add(a+i+1);t.Add(b+i+1);t.Add(b+i);}
        }
        void Collar(Vector3 point,Vector3 axis,float radius,float half,int material)
        {
            ringMaterial = material;
            Frame(axis,out var x,out var z);int start=vertices.Count;
            Ring(point-axis*half,x,z,radius*.88f,0);Ring(point-axis*(half*.6f),x,z,radius,0);
            Ring(point+axis*(half*.6f),x,z,radius,0);Ring(point+axis*half,x,z,radius*.88f,0);
            for(int i=0;i<3;i++)Join(start+i*(Sides+1),start+(i+1)*(Sides+1));
        }
        void Union(Vector3 point,Vector3 axis)
        {
            Collar(point+axis*.025f,axis,.235f,.045f,1);Collar(point+axis*.09f,axis,.19f,.027f,2);
            Collar(point+axis*.15f,axis,.18f,.055f,1);Collar(point+axis*.22f,axis,.14f,.025f,1);
            Frame(axis,out var x,out var z);
            for(int i=0;i<6;i++){float a=i*Mathf.PI/3;Collar(point+axis*.08f+(x*Mathf.Cos(a)+z*Mathf.Sin(a))*.193f,axis,.025f,.017f,2);}
        }
        void OnDestroy()
        {
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}
