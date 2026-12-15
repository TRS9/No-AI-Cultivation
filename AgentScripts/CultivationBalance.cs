using System;
using System.Linq;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using CultivationGame.Data;
using CultivationGame.UI;
using CultivationGame.Core;
using System.Collections.Generic;
using UnityEditor.SceneManagement;

public static class CultivationBalance
{
    static T[] Assets<T>() where T : UnityEngine.Object => AssetDatabase.FindAssets("t:"+typeof(T).Name, new[]{"Assets/_Project"}).Select(g=>AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(a=>a!=null).ToArray();
    public static string Audit()
    {
        var b=new StringBuilder();
        foreach(var r in Assets<RealmDefinition>().OrderBy(r=>r.realmIndex)) b.AppendLine($"REALM {r.realmIndex} {r.name}: cap={r.qiCapacity} regen={r.baseQiRate} chance={r.breakthroughSuccessRate}");
        foreach(var p in Assets<PillData>()) b.AppendLine($"PILL {p.name}: qi={p.qiBoost} uses={p.maxDailyUses} speed={p.cultivationSpeedMultiplier} bonus={p.breakthroughBonus} time={p.buffDuration}");
        foreach(var r in Assets<RecipeData>()) b.AppendLine($"RECIPE {r.name} [{r.requiredMachine}@{r.requiredRealm?.realmIndex ?? 0}] {r.craftingDuration}s Qi={r.qiCost}: {string.Join(",",r.inputs.Select(i=>$"{i.item?.name}x{i.amount}"))} -> {string.Join(",",r.outputs.Select(i=>$"{i.item?.name}x{i.amount}"))}");
        foreach(var m in Assets<MachineData>()) b.AppendLine($"MACHINE {m.name}: {JsonUtility.ToJson(m)}");
        Directory.CreateDirectory("ArtSource/Balance"); File.WriteAllText("ArtSource/Balance/before.txt",b.ToString());
        return "Wrote ArtSource/Balance/before.txt";
    }

    static T Get<T>(string name) where T : UnityEngine.Object => Assets<T>().First(a=>a.name==name);
    static T Create<T>(string path) where T : ScriptableObject
    {
        var a=AssetDatabase.LoadAssetAtPath<T>(path);
        if(a==null) { a=ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a,path); }
        return a;
    }
    static RealmDefinition Realm(int index) => Assets<RealmDefinition>().First(r=>r.realmIndex==index);
    static RecipeIngredient I(string name,int count) => new RecipeIngredient{item=Get<ItemData>(name),amount=count};
    static RecipeData Recipe(string id, string title, MachineType machine, int realm, float seconds, RecipeIngredient[] inputs, string output, int count=1)
    {
        var r=Create<RecipeData>("Assets/_Project/Data/Crafting/"+id+".asset");
        r.recipeName=title; r.requiredMachine=machine; r.requiredRealm=Realm(realm); r.craftingDuration=seconds;
        r.inputs=inputs.ToList(); r.outputs=new List<RecipeIngredient>{I(output,count)}; r.successRate=1; r.hideFromPlayerMenu=false;
        r.description="Cultivation production: "+title+". Feed this stage from storage or an upstream machine.";
        EditorUtility.SetDirty(r);return r;
    }
    public static string Apply()
    {
        if(Application.isPlaying) throw new InvalidOperationException("Stop play mode before balancing assets.");
        var save=UnityEngine.Object.FindFirstObjectByType<SaveManager>();
        if(save==null) throw new InvalidOperationException("Open the Universe scene first.");
        Undo.RecordObject(save,"Register cultivation production");
        foreach(var r in Assets<RealmDefinition>())
        {
            int n=r.realmIndex;
            r.cultivationRequired=n==0 ? 300 : Math.Round(1200*Math.Pow(1.28,Math.Min(8,n-1))*Math.Pow(1.14,Math.Max(0,n-9))/10)*10;
            r.meditationCultivationRate=n==78 ? 0 : r.cultivationRequired/(n==0 ? 3000 : 3600*(1+n*.35));
            // Long manufacturing chains are the gate; repeated late-game 1% dice rolls add no depth.
            r.breakthroughSuccessRate=n<10 ? 1 : .9f;
            EditorUtility.SetDirty(r);
        }
        void Pill(string name,double gain,int realm,double qi)
        {
            var p=Get<PillData>(name);p.cultivationBoost=gain;p.requiredRealm=Realm(realm);p.qiBoost=qi;
            EditorUtility.SetDirty(p);
        }
        Pill("BasicPill",60,0,15); Pill("IronMarrowPill",240,0,45); Pill("QiGatheringPill",600,3,50);
        // The specialist breakthrough pill prepares bottlenecks instead of replacing cultivation.
        var support=Get<PillData>("BreakthroughPill");support.breakthroughBonus=.30f;support.maxDailyUses=0;support.buffDuration=180;EditorUtility.SetDirty(support);
        var basic=Get<PillData>("BasicPill");basic.breakthroughBonus=0;basic.maxDailyUses=0;EditorUtility.SetDirty(basic);
        Get<PillData>("IronMarrowPill").description="Iron tempered through crushing and smelting strengthens the meridians. Temporary Qi recovery buffs have tolerance; permanent cultivation does not.";
        Get<PillData>("QiGatheringPill").description="Distilled iron essence bound in spirit powder. An efficient cultivation pill for the middle stages of Qi Refinement.";
        // Remove low-cost handcraft shortcuts to the stronger pills. Automation yields better throughput.
        Recipe("Pill","Refine Spirit Pill",MachineType.None,0,12,new[]{I("SpiritGrass",2),I("SpiritHerb",2)},"BasicPill");
        Recipe("BrewBasicPill","Brew Spirit Pill",MachineType.None,1,15,new[]{I("SpiritHerb",2),I("IronDust",3)},"BasicPill");
        Recipe("RefineIronMarrowPill","Refine Iron Marrow Pill",MachineType.None,0,35,new[]{I("IronIngot",3),I("SpiritHerb",2)},"IronMarrowPill");
        Recipe("PressIronMarrowPill","Press Iron Marrow Pills",MachineType.PillPress,1,30,new[]{I("IronIngot",4),I("SpiritHerb",2)},"IronMarrowPill",2);
        Recipe("BrewQiGatheringPill","Brew Qi Gathering Pill",MachineType.None,3,60,new[]{I("SpiritPowder",3),I("IronEssence",2)},"QiGatheringPill");
        var legacy=Get<RecipeData>("BrewQiPill");legacy.requiredRealm=Realm(3);legacy.inputs=new List<RecipeIngredient>{I("SpiritPowder",2),I("IronEssence",1)};EditorUtility.SetDirty(legacy);
        foreach(var pair in new[]{("CrushSpiritStone",4),("CondenseEarthEssence",6),("MixMarrowBase",7)})
        { var r=Get<RecipeData>(pair.Item1);r.requiredRealm=Realm(pair.Item2);EditorUtility.SetDirty(r); }

        string[] names={"Foundation","GoldenCore","SoulNourishing","DivineSea","FourAxis","Saint","Origin","Emperor","Ancient","Celestial","Heavenly","OpenHeaven"};
        string[] titles={"Foundation","Golden Core","Soul Nourishing","Divine Sea","Four Axis","Saint","Origin","Emperor","Ancient","Celestial","Heavenly","Open Heaven"};
        string[] catalysts={"SpiritHerb","RefinedJade","WaterEssence","LightningEssence","EarthEssence","FireEssence","RefinedJade","LightningEssence","EarthEssence","RefinedJade","WaterEssence","LightningEssence"};
        var template=Get<PillData>("QiGatheringPill");
        for(int t=0;t<names.Length;t++)
        {
            int unlock=7+t*6;
            var nectar=Create<RawMaterialData>("Assets/_Project/Data/Items/RawMaterials/"+names[t]+"Nectar.asset");
            nectar.materialName=titles[t]+" Nectar";nectar.itemType=ItemType.RawMaterial;nectar.icon=Get<ItemData>(t==0?"MarrowBase":"RefinedJade").icon;
            nectar.description=$"Purified cultivation medium for {titles[t]} Pills. Preserve part of the output to feed the next refining tier.";
            EditorUtility.SetDirty(nectar);
            var p=Create<PillData>("Assets/_Project/Data/Items/Pills/"+names[t]+"Pill.asset");
            p.pillName=titles[t]+" Pill";p.itemType=ItemType.Pill;p.icon=template.icon;p.grade=t<2?PillGrade.Earth:t<6?PillGrade.Heaven:PillGrade.Divine;
            p.pillTier=t+2;p.requiredRealm=Realm(unlock);p.maxDailyUses=0;p.qiBoost=0;
            p.cultivationBoost=Math.Round(Realm(unlock).cultivationRequired/4/10)*10;
            p.pillColor=Color.HSVToRGB((.33f+t*.057f)%1,.55f,.95f);
            p.description=$"A {titles[t].ToLowerInvariant()} elixir formed from purified nectar. Refine the preceding nectar, add {Get<ItemData>(catalysts[t]).DisplayName.ToLowerInvariant()}, then press with spirit powder and essence. Designed for repeated cultivation doses.";
            EditorUtility.SetDirty(p);
            string previous=t==0?"MarrowBase":names[t-1]+"Nectar";
            var machine=t%3==0?MachineType.Distiller:t%3==1?MachineType.Furnace:MachineType.Condenser;
            Recipe("Refine"+names[t]+"Nectar","Refine "+titles[t]+" Nectar",machine,unlock,30+t*5,
                new[]{I(previous,2),I(catalysts[t],2)},nectar.name,2);
            Recipe("Press"+names[t]+"Pill","Press "+titles[t]+" Pill",MachineType.PillPress,unlock,35+t*5,
                new[]{I(nectar.name,2),I("SpiritPowder",2+t/3),I(t%2==0?"IronEssence":"EarthEssence",1+t/4)},p.name);
        }
        var db=save.recipeDatabase;
        foreach(var recipe in Assets<RecipeData>()) if(!db.allRecipes.Contains(recipe))db.allRecipes.Add(recipe);
        EditorUtility.SetDirty(db);
        foreach(var item in Assets<ItemData>())if(!save.allItems.Contains(item))save.allItems.Add(item);
        EditorUtility.SetDirty(save);EditorSceneManager.MarkSceneDirty(save.gameObject.scene);
        foreach(var sequence in Assets<ObjectiveSequence>())
        {
            foreach(var step in sequence.steps)
            {
                if(step.condition==ObjectiveConditionType.Breakthrough)
                    step.hint="Refine and consume cultivation pills until the cultivation meter is full. Keep 20% of your Qi reserve available, then attempt a breakthrough. Running machines do not consume cultivation.";
                if(step.condition==ObjectiveConditionType.PillConsumed && step.item is PillData dose)
                    step.hint=$"Use {dose.DisplayName} from your inventory for +{dose.cultivationBoost:N0} permanent cultivation. Keep producing pills for the next realm.";
            }
            EditorUtility.SetDirty(sequence);
        }
        AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(save.gameObject.scene);
        return Report();
    }
    public static string Report()
    {
        var b=new StringBuilder("# Cultivation economy\n\nPermanent cultivation and usable Qi are separate. Meditation restores Qi for machines and adds slow cultivation; pills add permanent progress unaffected by buff tolerance. Failures only scatter usable Qi. Success spends the cultivation threshold and 20% of the old realm's Qi capacity. One threshold of overflow is retained.\n\n| Realm | Cultivation needed | Meditation only (minutes) | Best unlocked dose | Doses from zero |\n|---|---:|---:|---|---:|\n");
        foreach(var r in Assets<RealmDefinition>().OrderBy(r=>r.realmIndex).Where(r=>r.nextRealm!=null))
        {
            var pill=Assets<PillData>().Where(p=>p.cultivationBoost>0&&(p.requiredRealm==null||p.requiredRealm.realmIndex<=r.realmIndex)).OrderByDescending(p=>p.cultivationBoost).First();
            b.AppendLine($"| {r.realmName} | {r.cultivationRequired:N0} | {r.cultivationRequired/r.meditationCultivationRate/60:N0} | {pill.DisplayName} (+{pill.cultivationBoost:N0}) | {Math.Ceiling(r.cultivationRequired/pill.cultivationBoost)} |");
        }
        b.AppendLine("\nThese are cultivation-only lower bounds, excluding gathering, construction, machine power, transport and failed attempts. Production throughput depends on parallel machines.\n\n## Production\n");
        foreach(var r in Assets<RecipeData>().Where(r=>!r.hideFromPlayerMenu).OrderBy(r=>r.requiredRealm?.realmIndex??0))
            b.AppendLine($"- {r.recipeName} ({r.requiredMachine}, {r.requiredRealm?.realmName??"Mortal"}, {r.craftingDuration}s): {string.Join(" + ",r.inputs.Select(i=>$"{i.amount} {i.item?.DisplayName}"))} → {string.Join(" + ",r.outputs.Select(i=>$"{i.amount} {i.item?.DisplayName}"))}.");
        Directory.CreateDirectory("ArtSource/Balance");File.WriteAllText("ArtSource/Balance/CULTIVATION.md",b.ToString());
        return "Balanced 79 realms; 12 new cultivation pills, 12 intermediates, 24 production recipes. See ArtSource/Balance/CULTIVATION.md.";
    }
}
