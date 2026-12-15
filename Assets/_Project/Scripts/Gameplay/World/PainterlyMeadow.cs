using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using CultivationGame.Core;
using CultivationGame.Gameplay.Effects;
using CultivationGame.Gameplay.Realm;
using CultivationGame.Gameplay.Save;
using CultivationGame.Gameplay.World;

namespace CultivationGame.Systems
{
    /// <summary>Deterministic, visual-only ground cover streamed around the camera.
    /// Chunk meshes are owned here; no colliders, global random state or save data.</summary>
    public sealed class PainterlyMeadow : MonoBehaviour
    {
        const float ChunkSize = 20f;
        readonly Dictionary<Vector2Int, GameObject> chunks = new Dictionary<Vector2Int, GameObject>();
        readonly List<Vector2Int> retired = new List<Vector2Int>();
        readonly HashSet<Mesh> ownedMeshes = new HashSet<Mesh>();
        Terrain terrain;
        RealmTrailNetwork trails;
        AuthoredTrailNetwork authoredTrails;
        MinorRealmGenerator generator;
        Material material;
        Camera view;
        int seed;
        float water = -1000f;
        float nextRefresh;
        static readonly Dictionary<Transform, Bounds> workshopFootprints = new Dictionary<Transform, Bounds>();
        static readonly List<PainterlyMeadow> liveMeadows = new List<PainterlyMeadow>();

        public static void RegisterWorkshop(Transform owner)
        {
            if (!owner || !owner.TryGetComponent<Collider>(out var collider) || !collider.enabled) return;
            var bounds = collider.bounds; bounds.Expand(.5f);
            RegisterFootprint(owner, bounds);
        }

        public static void RegisterFootprint(Transform owner, Bounds bounds)
        {
            workshopFootprints[owner] = bounds;
            foreach (var meadow in liveMeadows) if (meadow) meadow.RefreshArea(bounds);
        }

        public static void RemoveWorkshop(Transform owner)
        {
            if (!workshopFootprints.TryGetValue(owner, out var bounds)) return;
            workshopFootprints.Remove(owner);
            foreach (var meadow in liveMeadows) if (meadow) meadow.RefreshArea(bounds);
        }

        void RefreshArea(Bounds area)
        {
            for (int z = Mathf.FloorToInt(area.min.z / ChunkSize); z <= Mathf.FloorToInt(area.max.z / ChunkSize); z++)
                for (int x = Mathf.FloorToInt(area.min.x / ChunkSize); x <= Mathf.FloorToInt(area.max.x / ChunkSize); x++)
                {
                    var key = new Vector2Int(x,z);
                    if (chunks.TryGetValue(key, out var chunk)) { Release(chunk); chunks.Remove(key); }
                }
            nextRefresh = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            workshopFootprints.Clear(); liveMeadows.Clear();
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
        }

        static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Universe" && scene.name != "MinorRealm") return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Terrain>())
                    if (!t.GetComponent<PainterlyMeadow>()) t.gameObject.AddComponent<PainterlyMeadow>();
        }

        void Start()
        {
            liveMeadows.Add(this);
            terrain = GetComponent<Terrain>();
            authoredTrails = GetComponent<AuthoredTrailNetwork>();
            material = VisualLibrary.Current.Meadow;
            generator = GetComponentInParent<MinorRealmGenerator>();
            trails = generator ? generator.Trails : null;
            seed = generator ? SceneTransitionData.RealmSeed : 7319;
            // Existing terrain detail objects are replaced by a single consistent grass style.
            terrain.detailObjectDensity = 0;
            foreach (var r in terrain.transform.root.GetComponentsInChildren<Renderer>())
                if (r.gameObject.layer == 4) water = Mathf.Max(water, r.bounds.center.y + .18f);
            enabled = material != null;
        }

        void Update()
        {
            if (!view) view = Camera.main;
            if (!view || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .025f;
            var center = view.transform.position;
            var key = new Vector2Int(Mathf.FloorToInt(center.x / ChunkSize), Mathf.FloorToInt(center.z / ChunkSize));
            // Build nearest missing cells first, at most two per frame.
            int made = 0;
            for (int ring = 0; ring <= 5 && made < 2; ring++)
                for (int z = -ring; z <= ring && made < 2; z++)
                    for (int x = -ring; x <= ring && made < 2; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring || x*x+z*z > 30) continue;
                        var cell = key + new Vector2Int(x,z);
                        if (chunks.ContainsKey(cell)) continue;
                        chunks[cell] = Build(cell);
                        made++;
                    }
            retired.Clear();
            foreach (var entry in chunks)
                if (Mathf.Abs(entry.Key.x-key.x)>7 || Mathf.Abs(entry.Key.y-key.y)>7) retired.Add(entry.Key);
            foreach (var cell in retired)
            {
                Release(chunks[cell]); chunks.Remove(cell);
            }
        }

        GameObject Build(Vector2Int cell)
        {
            var data = terrain.terrainData;
            var origin = terrain.transform.position;
            float startX=cell.x*ChunkSize, startZ=cell.y*ChunkSize;
            if(startX+ChunkSize<origin.x || startZ+ChunkSize<origin.z || startX>origin.x+data.size.x || startZ>origin.z+data.size.z)
                return null;
            var random = new System.Random(unchecked(seed ^ cell.x*73856093 ^ cell.y*19349663));
            float R() => (float)random.NextDouble();
            var vertices = new List<Vector3>(8000);
            var colors = new List<Color>(8000);
            var uv = new List<Vector2>(8000);
            var indices = new List<int>(14000);
            Vector3 chunkOrigin = new Vector3(startX,origin.y,startZ);
            // Only nearby placement footprints participate; no physics query per blade.
            var clearings = new List<Bounds>();
            foreach (var area in workshopFootprints.Values)
                if (area.max.x >= startX && area.min.x <= startX+ChunkSize && area.max.z >= startZ && area.min.z <= startZ+ChunkSize)
                    clearings.Add(area);
            // Sample biome weights at the cell corners and interpolate across it.
            // This follows the generator's soft biome boundaries without a costly
            // Voronoi query for every individual blade.
            Vector4 Weights(BiomeType biome)
            {
                if (!generator) return Vector4.zero;
                return new Vector4(generator.BiomeWeightAt(biome,new Vector2(startX,startZ)),
                    generator.BiomeWeightAt(biome,new Vector2(startX+ChunkSize,startZ)),
                    generator.BiomeWeightAt(biome,new Vector2(startX,startZ+ChunkSize)),
                    generator.BiomeWeightAt(biome,new Vector2(startX+ChunkSize,startZ+ChunkSize)));
            }
            var dryCorners=Weights(BiomeType.BarrenWastes);
            var coldCorners=Weights(BiomeType.CelestialPeak);
            float Blend(Vector4 weights,float x,float z) => Mathf.Lerp(Mathf.Lerp(weights.x,weights.y,x),Mathf.Lerp(weights.z,weights.w,x),
                z);
            void Add(Vector3 p,Color color,float height,float bend)
            { vertices.Add(p-chunkOrigin);colors.Add(color);uv.Add(new Vector2(height,bend)); }
            for (float z=startZ; z<startZ+ChunkSize; z+=.46f)
                for (float x=startX; x<startX+ChunkSize; x+=.46f)
                {
                    float px=x+R()*.44f,pz=z+R()*.44f;
                    float nx=(px-origin.x)/data.size.x,nz=(pz-origin.z)/data.size.z;
                    if(nx<0 || nz<0 || nx>1 || nz>1 || data.GetSteepness(nx,nz)>34)continue;
                    float path = trails == null ? 20f : trails.DistanceAt(new Vector2(px,pz));
                    if(authoredTrails && authoredTrails.WithinShoulder(new Vector2(px,pz), .3f + Mathf.PerlinNoise(px*.3f,pz*.3f)*.5f))
                        continue;
                    if(path<2.5f+Mathf.PerlinNoise(px*.3f,pz*.3f)*1.3f)continue;
                    float patch = Mathf.PerlinNoise(px*.045f+13,pz*.045f+31);
                    float dry=Blend(dryCorners,(px-startX)/ChunkSize,(pz-startZ)/ChunkSize);
                    float cold=Blend(coldCorners,(px-startX)/ChunkSize,(pz-startZ)/ChunkSize);
                    float density=Mathf.Lerp(1,.16f,dry)*Mathf.Lerp(1,.42f,cold);
                    if(R()>Mathf.Lerp(.22f,.95f,patch)*density)continue;
                    var pos = new Vector3(px,terrain.SampleHeight(new Vector3(px,0,pz))+origin.y-.025f,pz);
                    if(pos.y<water || WaterVolume.TryGetSurface(pos, out _))continue;
                    bool workshop = false;
                    foreach (var area in clearings) if (area.Contains(pos)) { workshop=true;break; }
                    if (workshop) continue;
                    float h=Mathf.Lerp(.22f,.56f,R())*Mathf.Lerp(.7f,1.15f,patch);
                    h*=Mathf.Lerp(1,.7f,Mathf.Max(dry,cold));
                    Color bottom = Color.Lerp(new Color(.055f,.14f,.025f),new Color(.11f,.21f,.05f),patch);
                    Color tip = Color.Lerp(new Color(.17f,.31f,.075f),new Color(.31f,.41f,.14f),R());
                    bottom=Color.Lerp(Color.Lerp(bottom,new Color(.20f,.13f,.035f),dry),new Color(.10f,.18f,.13f),cold);
                    tip=Color.Lerp(Color.Lerp(tip,new Color(.42f,.30f,.095f),dry),new Color(.28f,.40f,.30f),cold);
                    for(int blade=0;blade<2;blade++)
                    {
                        float a=R()*Mathf.PI*2;
                        // Slender tapered blades keep the same mesh budget as the
                        // original meadow and read softly instead of broad paper strips.
                        var side=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(.014f+R()*.013f);
                        var lean=new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a))*h*.35f;
                        int n=vertices.Count;
                        Add(pos-side,bottom,0,0);Add(pos+side,bottom,0,0);
                        Add(pos+Vector3.up*h*.60f-side*.48f+lean*.3f,Color.Lerp(bottom,tip,.62f),h*.60f,.60f);
                        Add(pos+Vector3.up*h*.60f+side*.48f+lean*.3f,Color.Lerp(bottom,tip,.62f),h*.60f,.60f);
                        Add(pos+Vector3.up*h+lean,tip,h,1);
                        indices.Add(n); indices.Add(n+2); indices.Add(n+1);
                        indices.Add(n+1); indices.Add(n+2); indices.Add(n+3);
                        indices.Add(n+2); indices.Add(n+4); indices.Add(n+3);
                    }
                    if(R()<.045f*(1-dry) && patch>.45f)
                    {
                        Color flower=R()<.6f?new Color(.78f,.75f,.95f):new Color(1f,.83f,.31f);
                        var top=pos+Vector3.up*(h*.85f);
                        for(int petal=0;petal<5;petal++)
                        {
                            float a=petal*Mathf.PI*.4f;
                            var axis=new Vector3(Mathf.Cos(a),.1f,Mathf.Sin(a));
                            var side=new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a))*.045f;
                            int n=vertices.Count;
                            Add(top,new Color(.96f,.66f,.13f),h*.85f,.85f);
                            Add(top+axis*.11f-side,flower,h*.85f,.85f);
                            Add(top+axis*.16f,flower,h*.85f,.85f);
                            Add(top+axis*.11f+side,flower,h*.85f,.85f);
                            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
                        }
                    }
                }
            if(vertices.Count==0)return null;
            var mesh=new Mesh {name="Meadow "+cell};
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(1);mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            ownedMeshes.Add(mesh);
            var go=new GameObject(mesh.name);go.transform.SetParent(transform);go.transform.position=chunkOrigin;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.lightProbeUsage=LightProbeUsage.Off;
            return go;
        }

        void Release(GameObject go)
        {
            if(!go)return;
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;
            ownedMeshes.Remove(mesh);Destroy(mesh);Destroy(go);
        }
        void OnDestroy()
        {
            liveMeadows.Remove(this);
            // Own meshes independently of child objects: Unity may destroy children
            // before this callback when their terrain/scene is unloaded.
            foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);
            ownedMeshes.Clear();
            foreach(var go in chunks.Values)if(go)Destroy(go);
            chunks.Clear();
        }
    }
}
