using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.Systems;
using CultivationGame.Data;

public static class GrottoWorkshopSetup
{
    public static string Build()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Edit Mode required.");
        var hub = SceneManager.GetActiveScene();
        if (hub.name != "Universe" || hub.isDirty) throw new InvalidOperationException("Start from saved Universe scene.");
        var sourcePlacement = UnityEngine.Object.FindFirstObjectByType<PlacementController>();
        var sourceTable = UnityEngine.Object.FindFirstObjectByType<CraftingStation>();
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Grotto.unity", OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            if (scene.GetRootGameObjects().Any(r => r.name == "Grotto Workshop")) return "Workshop already authored; refusing duplicate setup.";
            var terrain = scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>()).First();
            var root = new GameObject("Grotto Workshop");
            var stone = Material("WorkshopStone", new Color(.16f,.21f,.25f));
            var jade = Material("WorkshopJade", new Color(.12f,.64f,.43f));
            var copper = Material("WorkshopCopper", new Color(.58f,.3f,.12f));
            var placement = UnityEngine.Object.Instantiate(sourcePlacement.gameObject);
            placement.name = "Workshop Building Controller";
            placement.transform.SetParent(root.transform);
            Set(placement.GetComponent<PlacementController>(), "buildGrid", placement.GetComponent<BuildGrid>());
            var table = UnityEngine.Object.Instantiate(sourceTable.gameObject);
            table.name = "Grotto Alchemy Table";
            table.transform.SetParent(root.transform);
            table.transform.position = new Vector3(390,0,405);
            var network = new GameObject("Workshop Qi Network").AddComponent<QiNetwork>();
            network.transform.SetParent(root.transform);
            new GameObject("Workshop Crafting System").AddComponent<CraftingSystem>().transform.SetParent(root.transform);
            Set(network, "qiSourcePoint", table.transform);
            Shape(root.transform,"Workshop paving", new Vector3(399,-.12f,398),new Vector3(42,.2f,32),stone,6);
            // Clear only painted decorative rocks in the arrival/workshop area.
            int before = terrain.terrainData.treeInstanceCount;
            terrain.terrainData.treeInstances = terrain.terrainData.treeInstances.Where(t =>
            {
                var p = Vector3.Scale(t.position,terrain.terrainData.size) + terrain.transform.position;
                return p.x < 375 || p.x > 424 || p.z < 378 || p.z > 430;
            }).ToArray();
            EditorUtility.SetDirty(terrain.terrainData);
            var legacyCube = scene.GetRootGameObjects().FirstOrDefault(r=>r.name=="Cube");
            if (legacyCube != null) legacyCube.SetActive(false);
            var ledger = Shape(root.transform,"Workshop Ledger",new Vector3(386,.6f,402),new Vector3(1.6f,1.2f,1.2f),copper,7);
            var quest = ledger.AddComponent<GrottoWorkshop>();
            Set(quest,"ironOre",Item("IronOre")); Set(quest,"spiritHerb",Item("SpiritHerb"));
            Set(quest,"ironIngot",Item("IronIngot")); Set(quest,"copperOre",Item("CopperOre"));
            Set(quest,"pillRecipe",AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/_Project/Data/Crafting/RefineIronMarrowPill.asset"));
            Label(root.transform,"WORKSHOP LEDGER\nE - supplies & commission",new Vector3(386,2.5f,401.3f),.075f);
            Label(root.transform,"ALCHEMY TABLE\nFixed Qi source",new Vector3(390,2.7f,404.3f),.085f);
            Label(root.transform,"GROTTO WORKSHOP",new Vector3(400,4,411),.18f);
            var portal = scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Portal>()).First();
            portal.gameObject.name = "Return Gate to Prison";
            foreach (var renderer in portal.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            foreach (var collider in portal.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var trigger = portal.gameObject.AddComponent<BoxCollider>();
            trigger.center = new Vector3(0,1.5f,0); trigger.size = new Vector3(4,3,1);
            portal.transform.localScale = Vector3.one;
            portal.transform.SetPositionAndRotation(new Vector3(397,0,422),Quaternion.identity);
            Shape(root.transform,"Gate left",new Vector3(394.8f,2,422),new Vector3(.8f,4,.8f),jade,0);
            Shape(root.transform,"Gate right",new Vector3(399.2f,2,422),new Vector3(.8f,4,.8f),jade,0);
            Shape(root.transform,"Gate lintel",new Vector3(397,4.1f,422),new Vector3(5.2f,.65f,.9f),copper,0);
            Label(root.transform,"RETURN TO PRISON\nApproach and press E",new Vector3(397,3.3f,421.4f),.12f);
            for(int i=0;i<6;i++) Shape(root.transform,"Return path",new Vector3(397,-.035f,410+i*2),new Vector3(2,.08f,1.4f),jade,6);
            foreach(var p in new[]{new Vector3(378,0,382),new Vector3(420,0,382),new Vector3(378,0,414),new Vector3(420,0,414)})
            {
                Shape(root.transform,"Workshop lantern",p+Vector3.up*1.5f,new Vector3(.35f,3,.35f),copper,0);
                Shape(root.transform,"Jade lantern cap",p+Vector3.up*3,new Vector3(.7f,.7f,.7f),jade,0);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            return "Workshop, fixed Qi source, ledger commission and return gate authored. Decorative rocks cleared: " + (before-terrain.terrainData.treeInstanceCount);
        }
        finally { EditorSceneManager.CloseScene(scene,true); SceneManager.SetActiveScene(hub); }
    }

    private static ItemData Item(string name) => AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/RawMaterials/"+name+".asset");
    public static string RepairCrafting()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Edit Mode required.");
        var original=SceneManager.GetActiveScene();
        var scene=EditorSceneManager.OpenScene("Assets/_Project/Scenes/Grotto.unity",OpenSceneMode.Additive);
        try
        {
            if(scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<CraftingSystem>()).Any())return "Crafting system already present.";
            SceneManager.SetActiveScene(scene);
            var system=new GameObject("Workshop Crafting System").AddComponent<CraftingSystem>();
            system.transform.SetParent(scene.GetRootGameObjects().First(r=>r.name=="Grotto Workshop").transform);
            EditorSceneManager.SaveScene(scene);return "Added scene-local crafting service; existing workshop and hub content preserved.";
        }
        finally{EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(original);}
    }
    private static void Set(UnityEngine.Object target,string name,UnityEngine.Object value)
    {
        var so=new SerializedObject(target); so.FindProperty(name).objectReferenceValue=value; so.ApplyModifiedPropertiesWithoutUndo();
    }
    private static Material Material(string name,Color color)
    {
        const string folder="Assets/_Project/Materials/GrottoWorkshop";
        System.IO.Directory.CreateDirectory(folder); AssetDatabase.Refresh();
        string path=folder+"/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null) { mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name}; mat.color=color; AssetDatabase.CreateAsset(mat,path); }
        return mat;
    }
    private static GameObject Shape(Transform parent,string name,Vector3 position,Vector3 scale,Material material,int layer)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name; go.layer=layer;
        go.transform.SetParent(parent);go.transform.position=position;go.transform.localScale=scale;
        go.GetComponent<Renderer>().sharedMaterial=material;return go;
    }
    private static void Label(Transform parent,string text,Vector3 position,float size)
    {
        var go=new GameObject(text.Split('\n')[0]); go.transform.SetParent(parent);go.transform.position=position;
        var label=go.AddComponent<TextMesh>(); label.text=text;label.characterSize=size;label.fontSize=80;
        label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;label.color=new Color(.85f,1,.86f);
        label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");go.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
    }

    public static string Audit()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Edit Mode required.");
        var hub = SceneManager.GetActiveScene();
        var sb = new StringBuilder();
        foreach (var component in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (component is BuildGrid || component is PlacementController || component is CraftingStation || component is QiNetwork)
                sb.AppendLine(component.GetType().Name + " GO=" + component.name + " root=" + component.transform.root.name + " pos=" + component.transform.position + "\n" + EditorJsonUtility.ToJson(component));
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Grotto.unity", OpenSceneMode.Additive);
        try
        {
            foreach (var root in scene.GetRootGameObjects())
                sb.AppendLine(root.name + " pos=" + root.transform.position + " layer=" + root.layer + " components=" + string.Join(",", root.GetComponentsInChildren<Component>(true).Where(c=>c!=null).Select(c=>c.GetType().Name).Distinct()));
            var terrain = scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Terrain>()).First();
            sb.AppendLine("Ground400=" + terrain.SampleHeight(new Vector3(400,0,400)) + " TerrainLayer=" + terrain.gameObject.layer);
        }
        finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(hub); }
        return sb.ToString();
    }
}
