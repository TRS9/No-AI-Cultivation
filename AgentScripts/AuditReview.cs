using System;
using System.IO;
using System.Linq;
using System.Text;
using CultivationGame.Systems;
using UnityEditor;
using UnityEngine;

public static class AuditReview
{
    const string Folder = "ArtSource/Audit/2026-09-20";

    public static string Begin()
    {
        if (Application.isPlaying || SessionState.GetBool("CharacterPlaytest.SaveGuard", false))
            throw new InvalidOperationException("Expected edit mode with no stale save guard.");
        CultivationGame.Editor.CharacterPlaytest.Begin("");
        return "Protected preview started.";
    }

    public static string Inspect()
    {
        if (!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard", false))
            throw new InvalidOperationException("Protected preview required.");
        UnityEngine.Object.FindFirstObjectByType<CultivationGame.UI.ControlsOverlayUI>()?.SetVisible(false);
        CultivationGame.UI.GameStateManager.Instance.CloseAllPanels();
        CultivationGame.UI.GameStateManager.Instance.Resume();
        EditorApplication.isPaused = false;
        Application.runInBackground = true;
        var report = new StringBuilder();
        int oldSegments = 0, colliders = 0, pipes = 0;
        foreach (var pipe in SpiritPipe.All.Where(p => p.IsConnected))
        {
            var visual = pipe.GetComponent<SpiritPipeVisual>();
            if (!visual || !visual.IsLaidOut) throw new Exception("Missing pipe geometry: " + pipe.name);
            oldSegments += visual.Route.Count - 1;
            colliders += pipe.GetComponentsInChildren<CapsuleCollider>().Count(c => c.enabled);
            var a = SpiritPipeRoute.Endpoint((MonoBehaviour)pipe.Source, ((MonoBehaviour)pipe.Destination).transform.position, true);
            var b = SpiritPipeRoute.Endpoint((MonoBehaviour)pipe.Destination, a.point, false);
            if (Vector3.Distance(a.point, visual.PointA) > .002f || Vector3.Distance(b.point, visual.PointB) > .002f)
                throw new Exception("Pipe detached from port: " + pipe.name);
            pipes++;
        }
        report.AppendLine($"Live saved pipes: {pipes}; old picking segments: {oldSegments}; current picking colliders: {colliders}.");
        if (oldSegments > 0) report.AppendLine($"Picking collider reduction: {(1f - colliders/(float)oldSegments):P1}.");
        int missing = 0;
        foreach (var transform in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject);
        report.AppendLine("Missing scripts in loaded scene objects: " + missing);
        var errors = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
            .Where(r => r.enabled && r.sharedMaterials.Any(m => m && (!m.shader || m.shader.name == "Hidden/InternalErrorShader")))
            .Select(r => r.name).ToArray();
        report.AppendLine("Renderers using error shaders: " + string.Join(", ", errors));
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[]{"Assets/_Project/Prefab/Machines"}))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            int count = prefab.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (count > 0) report.AppendLine($"Missing script in prefab {path}: {count}");
        }
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder + "/live-review.txt", report.ToString());
        Shot();
        return report.ToString();
    }

    static void Shot()
    {
        var reference = Camera.main;
        if (!reference) throw new Exception("No gameplay camera.");
        var go = new GameObject("Audit screenshot camera");
        var camera = go.AddComponent<Camera>();
        camera.CopyFrom(reference); camera.enabled = false;
        var center = UnityEngine.Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None).First().transform.position;
        camera.transform.position = center + new Vector3(-12, 13, -15);
        camera.transform.LookAt(center + Vector3.up);
        var target = new RenderTexture(1280, 900, 24);
        var texture = new Texture2D(1280, 900, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            texture.ReadPixels(new Rect(0,0,1280,900),0,0); texture.Apply();
            File.WriteAllBytes(Folder + "/factory-review.png", texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous; camera.targetTexture = null; target.Release();
            UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
