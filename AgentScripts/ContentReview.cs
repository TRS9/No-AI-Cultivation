using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CultivationGame.Data;
using CultivationGame.UI;

public static class ContentReview
{
    public static string Audit()
    {
        var save=UnityEngine.Object.FindFirstObjectByType<SaveManager>();
        if(save==null)throw new InvalidOperationException("Open Universe in Edit Mode.");
        var issues=new List<string>();
        var recipes=save.recipeDatabase.allRecipes.Where(r=>r!=null).ToList();
        foreach(var recipe in recipes)
        {
            if(!recipe.IsValid)issues.Add("Invalid recipe: "+recipe.name);
            foreach(var item in recipe.inputs.Concat(recipe.outputs).Where(i=>i.item!=null).Select(i=>i.item).Distinct())
                if(!save.allItems.Contains(item))issues.Add("Save catalogue missing: "+item.name+" used by "+recipe.name);
            if(recipe.requiredMachine!=CultivationGame.Core.MachineType.None && !save.allMachines.Any(m=>m!=null && m.machineType==recipe.requiredMachine))
                issues.Add("No machine for "+recipe.name+": "+recipe.requiredMachine);
        }
        foreach(var group in save.allItems.Where(i=>i!=null).GroupBy(i=>i.ItemId).Where(g=>g.Count()>1))issues.Add("Duplicate item ID: "+group.Key);
        foreach(var machine in save.allMachines.Where(m=>m!=null && recipes.Any(r=>r.requiredMachine==m.machineType)))
            if(machine.defaultRecipe==null)issues.Add("Default recipe missing: "+machine.name);
        return "Items="+save.allItems.Count+" machines="+save.allMachines.Count+" recipes="+recipes.Count+"\n"+string.Join("\n",issues);
    }

    public static string CompleteNewAssetSetup()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Edit Mode required.");
        var save=UnityEngine.Object.FindFirstObjectByType<SaveManager>();
        int identities=0,defaults=0;
        foreach(var asset in save.allItems.Cast<UnityEngine.Object>().Concat(save.recipeDatabase.allRecipes).Concat(save.allMachines).Where(a=>a!=null).Distinct())
        {
            var so=new SerializedObject(asset);
            var id=so.FindProperty(asset is ItemData ? "itemId" : asset is RecipeData ? "recipeId" : "machineId");
            var legacy=so.FindProperty("legacySaveName");
            if(id==null || !string.IsNullOrEmpty(id.stringValue))continue;
            id.stringValue=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
            if(legacy!=null && string.IsNullOrEmpty(legacy.stringValue))legacy.stringValue=asset.name;
            so.ApplyModifiedPropertiesWithoutUndo();identities++;
        }
        foreach(var machine in save.allMachines.Where(m=>m!=null && m.defaultRecipe==null))
        {
            var recipe=save.recipeDatabase.allRecipes.Where(r=>r!=null && r.IsValid && !r.hideFromPlayerMenu && r.requiredMachine==machine.machineType)
                .OrderBy(r=>r.requiredRealm!=null ? r.requiredRealm.realmIndex : 0).FirstOrDefault();
            if(recipe==null)continue;
            machine.defaultRecipe=recipe;EditorUtility.SetDirty(machine);defaults++;
        }
        AssetDatabase.SaveAssets();
        return "Assigned stable identities="+identities+"; default production recipes="+defaults+"\n"+Audit();
    }
}
