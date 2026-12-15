using CultivationGame.Core;
using UnityEngine;
using CultivationGame.Gameplay.World;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>Metre-scale deposit art around the existing persistent mining anchor.</summary>
    public sealed class OreDepositVisual : MonoBehaviour
    {
        public Mesh crownMesh, hostMesh;
        public Material crownMaterial, hostMaterial;
        MeshRenderer crown;
        MaterialPropertyBlock block;
        Color tint=Color.white, glow=Color.black;

        void OnEnable()
        {
            if(TryGetComponent<MeshRenderer>(out var placeholder))placeholder.enabled=false;
        }
        void Start()
        {
            Build();
            var vein=GetComponent<OreVein>();
            if(vein&&vein.veinData)
            {
                var color=vein.veinData.veinColor;
                if(vein.IsDepleted)color*=.3f;
                else if(vein.IsUnlimited)color=Color.Lerp(color,Color.white,.35f)*1.25f;
                SetTint(color,vein.IsUnlimited&&!vein.IsDepleted?vein.veinData.veinColor*.45f:Color.black);
            }
        }
        public void Build()
        {
            if(!crownMesh||!hostMesh||!crownMaterial||!hostMaterial)return;
            var group=transform.Find("Anime deposit");
            if(!group)
            {
                group=new GameObject("Anime deposit").transform;
                group.SetPositionAndRotation(transform.position,Quaternion.Euler(0,transform.eulerAngles.y,0));
                group.SetParent(transform,true);
                var clearance=group.gameObject.AddComponent<GroundCoverClearance>();clearance.size=new Vector2(2.2f,1.9f);
            }
            var p=transform.position;
            foreach(var terrain in Terrain.activeTerrains)
            {
                // Prefab contents are authored in their own scene and have no world terrain.
                if(terrain.gameObject.scene!=gameObject.scene)continue;
                var o=terrain.transform.position;var s=terrain.terrainData.size;
                if(p.x>=o.x&&p.z>=o.z&&p.x<=o.x+s.x&&p.z<=o.z+s.z)
                {p.y=terrain.SampleHeight(p)+o.y-.025f;break;}
            }
            group.position=p;
            crown=Part(group,"Mineral crown",crownMesh,crownMaterial);
            var host=Part(group,"Weathered host rock",hostMesh,hostMaterial);
            if(TryGetComponent<MeshRenderer>(out var placeholder))placeholder.enabled=false;
            if(TryGetComponent<BoxCollider>(out var box))
            {
                var bounds=crown.bounds;bounds.Encapsulate(host.bounds);
                var local=new Bounds(transform.InverseTransformPoint(bounds.center),Vector3.zero);
                for(int i=0;i<8;i++)
                    local.Encapsulate(transform.InverseTransformPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1
                    :1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                box.center=local.center;box.size=local.size;
                box.isTrigger = true;
                gameObject.layer = PhysicsLayers.Interactable;
                FitRock(group, hostMesh.bounds, crownMesh.bounds);
            }
            SetTint(tint,glow);
        }

        private static void FitRock(Transform parent, Bounds stone, Bounds mineral)
        {
            // Work in the metre-scale display frame, independent of the imported anchor's axes.
            void Piece(string name, Vector3 center, Vector3 size)
            {
                var part = parent.Find(name);
                if (!part)
                {
                    part = new GameObject(name).transform;
                    part.SetParent(parent, false);
                    part.gameObject.AddComponent<BoxCollider>();
                }
                part.gameObject.layer = PhysicsLayers.Environment;
                part.localPosition = center;
                part.GetComponent<BoxCollider>().size = size;
            }
            Piece("Rock base", stone.center, Vector3.Scale(stone.size, new Vector3(.91f, .9f, .64f)));
            Piece("Rock ridge", stone.center, Vector3.Scale(stone.size, new Vector3(.61f, .79f, .93f)));
            Piece("Mineral cluster", mineral.center, Vector3.Scale(mineral.size, new Vector3(.79f, .96f, .72f)));
        }
        MeshRenderer Part(Transform parent,string name,Mesh mesh,Material material)
        {
            var part=parent.Find(name);
            if(!part)
            {
                part=new GameObject(name).transform;
                part.SetParent(parent,false);
                part.gameObject.AddComponent<MeshFilter>();
                part.gameObject.AddComponent<MeshRenderer>();
            }
            part.gameObject.layer=gameObject.layer;part.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            return renderer;
        }
        public void SetTint(Color color,Color emission)
        {
            tint=color;glow=emission;if(!crown)return;
            if(block==null)block=new MaterialPropertyBlock();
            block.SetColor(ShaderIds.BaseColor,tint);block.SetColor(ShaderIds.EmissionColor,glow);crown.SetPropertyBlock(block);
        }
    }
}
