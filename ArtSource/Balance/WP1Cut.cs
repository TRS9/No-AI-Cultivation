using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;
using System.Linq;
using UnityEngine.Rendering;
using CultivationGame.Data;
using CultivationGame.Persistence;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Presentation.UI.Title;
using System.Collections.Generic;

using System.Text;


// Historical one-off Unity editor script. Executed outside Assets via the Unity editor pipeline.
// Requires the intermediate schema with both the original PillData.requiredRealm and the
// new RealmDefinition fields. It is intentionally excluded from the final Unity assemblies.
// Prepare() rewired the assets. The saved GUIDs were checked separately before calling Retire().
// No save files are read or written.
public static class WP1Cut
{
    const string Data = "Assets/_Project/Data/";
    const string Folder = Data + "Realms/";
    const string Log = "ArtSource/Balance/WP1-RealmMap.tsv";
    static readonly string[] Majors = { "Mortal", "Qi Refinement", "Foundation Establishment",
        "Golden Core", "Nascent Soul", "Soul Transformation", "Ascension" };
    static readonly string[] Stages = { "Initial", "Middle", "Late", "Peak" };
    static readonly int[] Source = { 0,1,3,5,9,10,11,-1,12,16,17,-1,18,19,20,-1,21,-1,-1,-1,-1,-1,-1,-1,-1 };
    static readonly double[] Entry = {100,400,3000,15000,60000,240000,960000,3840000};
    static readonly StringBuilder LogText = new("Kind\tOwner\tPrevious\tTarget\n");
    static readonly Dictionary<RealmDefinition,RealmDefinition> Map = new();
    static readonly RealmDefinition[] Steps = new RealmDefinition[25];
    static RealmDefinition[] old;
    static int Major(int i) => (i+3)/4;
    static int Stage(int i) => i == 0 ? 0 : (i-1)%4+1;
    static string Name(int i) => i == 0 ? "Mortal" : Majors[Major(i)].Replace(" ","")+"_"+Stages[Stage(i)-1];
    static int Target(int i) => i switch {
        0 => 0, <= 2 => 1, <= 4 => 2, <= 6 => 3, <= 9 => 4,
        10 => 5, 11 => 6, <= 15 => 8, 16 => 9, 17 => 10, 18 => 12,
        19 => 13, 20 => 14, <= 24 => 16, <= 30 => 17, <= 36 => 18, <= 42 => 19,
        <= 48 => 20, <= 54 => 21, <= 60 => 22, <= 72 => 23, <= 78 => 24,
        _ => throw new Exception("Unmapped index "+i)
    };
    static T[] All<T>() where T:UnityEngine.Object => AssetDatabase.FindAssets("t:"+typeof(T).Name, new[]{"Assets/_Project"})
        .Select(g=>AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(x=>x.name).ToArray();
    static void Check(bool success, string detail) { if (!success) throw new Exception(detail); }
    static void Save(UnityEngine.Object asset) { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }
    static void Guard()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling, "Busy");
        Check(!EditorSceneManager.GetSceneManagerSetup().Any(x => string.IsNullOrEmpty(x.path) ||
            SceneManager.GetSceneByPath(x.path).isDirty), "Dirty scene");
    }
    static void RequireMapped(UnityEngine.Object owner, RealmDefinition source)
    {
        if(source && !Map.ContainsKey(source)) throw new Exception("Unmapped "+owner.name+" -> "+source.name);
    }
    static void Remap(UnityEngine.Object owner, RealmDefinition source, Action<RealmDefinition> assign)
    {
        if (!source) return;
        RequireMapped(owner, source);
        var target = Map[source];
        LogText.AppendLine($"{owner.GetType().Name}\t{owner.name}\t{Array.IndexOf(old,source)}\t{target.name}");
        assign(target);
        Save(owner);
    }
    static void Catalog(UnityEngine.Object owner, string key)
    {
        using var so = new SerializedObject(owner);
        var list = so.FindProperty(key);
        Check(list.arraySize == old.Length, owner.name+" catalogue");
        var entries = Enumerable.Range(0,list.arraySize).Select(i=>list.GetArrayElementAtIndex(i).objectReferenceValue as RealmDefinition);
        Check(entries.ToHashSet().SetEquals(old), owner.name+" realm list");
        list.arraySize = Steps.Length;
        for(int i=0;i<Steps.Length;i++) list.GetArrayElementAtIndex(i).objectReferenceValue = Steps[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        LogText.AppendLine($"Catalogue\t{owner.name}.{key}\t79\t25");
    }
    static void Scenes()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach(var name in new[]{"Universe","TitleScreen"})
            {
                var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/"+name+".unity");
                T One<T>() where T:Component => scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).Single();
                if (name=="Universe")
                {
                    var save = One<SaveService>();
                    Check(save.playerStats.currentRealm==Steps[0], "Unexpected starting realm");
                    Catalog(save, "_allRealms");
                    using var so = new SerializedObject(One<RealmGate>());
                    var gate = so.FindProperty("requiredRealm");
                    Check(gate.objectReferenceValue && Map[(RealmDefinition)gate.objectReferenceValue] == Steps[1], "Gate");
                    gate.objectReferenceValue = Steps[1];
                    so.ApplyModifiedPropertiesWithoutUndo();
                    LogText.AppendLine("RealmGate\tSpirit Gate\tQiRefinement_I\tQiRefinement_Initial");
                    LogText.AppendLine("Start\tUniverse\tMortal\tMortal");
                }
                else Catalog(One<TitleScreenController>(), "realms");
                EditorSceneManager.MarkSceneDirty(scene);
                Check(EditorSceneManager.SaveScene(scene), scene.path);
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }

    public static string Run() => Prepare();
    public static string Prepare()
    {
        Guard();
        old = All<RealmDefinition>().OrderBy(x=>x.realmIndex).ToArray();
        Check(old.Length==79 && old.Select(x=>x.realmIndex).SequenceEqual(Enumerable.Range(0,79)), "Original ladder required");
        var recipes = All<RecipeData>(); var pills = All<PillData>(); var biomes = All<MinorRealmConfig>();
        var objectives = All<ObjectiveSequence>().SelectMany(o=>o.steps.Select(s=>(o,s))).Where(t=>t.s.realm).ToArray();
        var machines = All<MachineData>().Where(m=>m.requiredCultivationRealm).ToArray();
        var live = All<RecipeDatabase>().Single().allRecipes;
        Check(live.Count==48 && recipes.Length==49 && recipes.Except(live).Single().name=="EssenceTest" && live.Count(r=>r.requiredRealm)==45 && recipes.Count(r=>r.requiredRealm)==45 && pills.Length==17 &&
            pills.Count(p=>p.requiredRealm)==15 && biomes.Count(b=>b.requiredRealm)==4 &&
            objectives.Length==1 && machines.Length==1, "Original gate counts changed");
        // Resolve every old step first. Preserve existing GUIDs wherever there is an exact counterpart.
        for(int i=0;i<Steps.Length;i++)
        {
            var step = Source[i]<0 ? ScriptableObject.CreateInstance<RealmDefinition>() : old[Source[i]];
            string path=Folder+Name(i)+".asset";
            if(Source[i]<0) AssetDatabase.CreateAsset(step,path);
            else if(AssetDatabase.GetAssetPath(step)!=path)
            {
                string error=AssetDatabase.MoveAsset(AssetDatabase.GetAssetPath(step),path);
                Check(string.IsNullOrEmpty(error),error);
            }
            Steps[i]=step;
        }
        for(int i=0;i<old.Length;i++)
        {
            var target=Steps[Target(i)];
            Check(target, "Unmapped "+old[i].name);
            Map.Add(old[i],target);
            LogText.AppendLine($"Realm\t{i}\t{old[i].realmName}\t{target.name}");
        }
        for(int i=0;i<Steps.Length;i++)
        {
            int m=Major(i), s=Stage(i);
            var r=Steps[i];
            r.majorRealm=(MajorRealm)m;
            r.subStage=s; r.realmIndex=i;
            r.realmName=Majors[m]+(i==0?"":" "+Stages[s-1]);
            r.nextRealm=i+1<Steps.Length ? Steps[i+1] : null;
            r.qiThreshold=i==0 ? Entry[0] : Entry[m]+(s-1)*(Entry[m+1]-Entry[m])/4;
            r.qiCeiling=i==0||s==4 ? Entry[m+1] : 0;
            r.qiCapacity=r.qiThreshold;
            r.baseQiRate=r.qiThreshold*.01;
            if(Source[i]<0)
            {
                var a=Steps[i-1];
                var b=s==3 && Source[i+1]>=0 ? Steps[i+1] : null;
                r.baseDamage=b?(a.baseDamage+b.baseDamage)*.5f:a.baseDamage+5;
                r.baseDefense=b?(a.baseDefense+b.baseDefense)*.5f:a.baseDefense+2;
                r.spiritSenseRange=b?(a.spiritSenseRange+b.spiritSenseRange)*.5f:a.spiritSenseRange+2;
                r.staminaBonus=b?(a.staminaBonus+b.staminaBonus)*.5f:a.staminaBonus+4;
                r.description= m==5?"Refine the spirit beyond the body.":m==6?"Reach the limits of the prison realm.":a.description;
            }
            r.grantsQiLeap=i>0;
            Save(r);
        }
        foreach(var r in recipes) Remap(r,r.requiredRealm,x=>r.requiredRealm=x);
        foreach(var p in pills) Remap(p,p.requiredRealm,x=>p.requiredRealm=x);
        foreach(var b in biomes) Remap(b,b.requiredRealm,x=>b.requiredRealm=x);
        foreach(var m in machines) Remap(m,m.requiredCultivationRealm,x=>{
            m.requiredCultivationRealm=x; m.description=m.description.Replace("Qi Refinement I",x.realmName);
        });
        foreach(var pair in objectives) Remap(pair.o,pair.s.realm,x=>{
            pair.s.realm=x; pair.s.title="Break through to "+x.realmName;
        });
        Scenes();
        File.WriteAllText(Log,LogText.ToString());
        return $"Prepared {Map.Count} old steps. {All<RealmDefinition>().Length-25} assets await separate verification.";
    }

    public static string Retire()
    {
        Guard();
        var rows=File.ReadAllLines(Log).Skip(1).Select(l=>l.Split('\t')).ToArray();
        var active=Enumerable.Range(0,25).Select(i=>AssetDatabase.LoadAssetAtPath<RealmDefinition>(Folder+Name(i)+".asset")).ToArray();
        Check(active.All(x=>x),"Incomplete chain");
        for(int i=0;i<active.Length;i++)
            Check(active[i].realmIndex==i && active[i].nextRealm==(i==24?null:active[i+1]),Name(i));
        var obsolete=All<RealmDefinition>().Except(active).Select(x=>AssetDatabase.GetAssetPath(x)).ToHashSet();
        Check(obsolete.Count==65 && obsolete.All(p=>p.StartsWith(Folder)), "Unexpected retirement set");
        void Verify<T>(Func<T,RealmDefinition> gate,int count) where T:UnityEngine.Object
        {
            var entries=rows.Where(row=>row[0]==typeof(T).Name).ToArray();
            var assets=All<T>();
            Check(entries.Length==count && assets.Count(x=>gate(x))==count,typeof(T).Name);
            foreach(var row in entries)
            {
                var target=gate(assets.Single(x=>x.name==row[1]));
                Check(target==active[Target(int.Parse(row[2]))] && target.name==row[3],"Unmapped "+row[1]);
            }
        }
        Verify<RecipeData>(x=>x.requiredRealm,45);
        Verify<PillData>(x=>x.requiredRealm,15);
        Verify<MachineData>(x=>x.requiredCultivationRealm,1);
        Verify<MinorRealmConfig>(x=>x.requiredRealm,4);
        Verify<ObjectiveSequence>(x=>x.steps.Single(s=>s.condition==ObjectiveConditionType.Breakthrough).realm,1);
        var live=All<RecipeDatabase>().Single().allRecipes;
        var start=live.Where(x=>x.IsUnlockedAt(active[0])).Select(x=>x.name).ToHashSet();
        Check(start.SetEquals(new[]{"CrushIronOre","SmeltIron","SmeltCopper","RefineIronMarrowPill","RefineSpiritPill"}),"Starting recipes");
        // Also cover indirect references and fields that are not in the known data types.
        var candidates=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/")&&!obsolete.Contains(p)&&
            (p.EndsWith(".asset")||p.EndsWith(".prefab")||p.EndsWith(".unity"))).ToArray();
        var bad=AssetDatabase.GetDependencies(candidates,true).Where(obsolete.Contains).ToArray();
        if (bad.Length>0) throw new Exception("Unmapped references: "+string.Join(", ",bad));
        var failed=new List<string>();
        Check(AssetDatabase.DeleteAssets(obsolete.ToArray(),failed),"Failed: "+string.Join(" ",failed));
        Check(All<RealmDefinition>().Length==25,"Unexpected remaining count");
        return "Verified 45 recipe, 15 pill, 4 biome, 1 machine and 1 objective targets. Dependencies checked for "+
            candidates.Length+" assets. Retired 65 obsolete steps.";
    }
}
