using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using CultivationGame.Systems;

public static class LevelDesignReview
{
    const string Folder = "ArtSource/LevelDesign/Sep29";
    public static string Inventory()
    {
        var s = new StringBuilder();
        s.AppendLine("Scene: " + SceneManager.GetActiveScene().path);
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            s.AppendLine(root.name + " @ " + root.transform.position + " children=" + root.transform.childCount + " active=" + root.activeSelf);
            if (root.name.Contains("Slice") || root.name.Contains("Traversal") || root.name.Contains("Dressing"))
                foreach (Transform child in root.transform)
                    s.AppendLine("  " + child.name + " @ " + child.position + " scale=" + child.lossyScale);
        }
        foreach (var terrain in Terrain.activeTerrains)
            s.AppendLine("Terrain " + terrain.name + " " + terrain.transform.position + " size=" + terrain.terrainData.size + " asset=" + AssetDatabase.GetAssetPath(terrain.terrainData));
        foreach (var component in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (component is RealmGate || component is CraftingStation || component is EnemySpawner || component is OreVein || component.GetType().Name.Contains("Portal"))
                s.AppendLine(component.GetType().Name + " " + component.name + " @ " + component.transform.position);
        Directory.CreateDirectory(Folder); File.WriteAllText(Folder + "/scene-current.txt",s.ToString()); return s.ToString();
    }

    public static string Capture(string label)
    {
        if (!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard",false)) throw new Exception("Protected preview required.");
        UnityEngine.Object.FindFirstObjectByType<CultivationGame.UI.ControlsOverlayUI>()?.SetVisible(false);
        CultivationGame.UI.GameStateManager.Instance.CloseAllPanels(); CultivationGame.UI.GameStateManager.Instance.Resume();
        Application.runInBackground = true; EditorApplication.isPaused = false;
        var go = new GameObject("Level review camera"); var camera = go.AddComponent<Camera>();
        camera.CopyFrom(Camera.main); camera.enabled = false; camera.fieldOfView = 58;
        Directory.CreateDirectory(Folder);
        try
        {
            Shot(camera, new Vector3(316,29,246), new Vector3(339,0,294), label + "-overview");
            Shot(camera, new Vector3(340,2.6f,264), new Vector3(339,2,309), label + "-arrival");
            Shot(camera, new Vector3(340,2.6f,295), new Vector3(339,5,330), label + "-gate");
        }
        finally { UnityEngine.Object.Destroy(go); }
        return Folder;
    }
    static void Shot(Camera camera, Vector3 eye, Vector3 target, string label)
    {
        camera.transform.position = eye; camera.transform.LookAt(target);
        var rt = new RenderTexture(1280,800,24); var previous = RenderTexture.active; var texture = new Texture2D(1280,800,TextureFormat.RGB24,false);
        try { camera.targetTexture=rt; camera.Render(); RenderTexture.active=rt; texture.ReadPixels(new Rect(0,0,1280,800),0,0);texture.Apply();File.WriteAllBytes(Folder+"/"+label+".png",texture.EncodeToPNG()); }
        finally { camera.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(rt); }
    }
}
