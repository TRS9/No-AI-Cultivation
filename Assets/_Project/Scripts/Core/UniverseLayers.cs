using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CultivationGame.Core
{
    /// <summary>Separate authoring files with one play lifetime and one save key.</summary>
    [DefaultExecutionOrder(-950)]
    public sealed class UniverseLayers : MonoBehaviour
    {
        public static readonly string[] Names =
        {
            "Universe_Terrain", "Universe_Workshop", "Universe_Outpost", "Universe_Decoration", "Universe_Gameplay"
        };

        public static bool IsLayer(Scene scene) => System.Array.IndexOf(Names, scene.name) >= 0;
        public static bool Loading => Services.Get<UniverseLayers>() is { Ready: false };
        public bool Ready { get; private set; }
        public event System.Action Loaded;

        private void Awake() => Services.Register(this);
        private void OnDestroy() => Services.Unregister(this);

        private IEnumerator Start()
        {
            var pending = new AsyncOperation[Names.Length];
            for (int i = 0; i < Names.Length; i++)
                if (!SceneManager.GetSceneByName(Names[i]).isLoaded)
                    pending[i] = SceneManager.LoadSceneAsync(Names[i], LoadSceneMode.Additive);

            foreach (var operation in pending)
                if (operation != null && !operation.isDone) yield return operation;

            var destination = gameObject.scene;
            if (!destination.isLoaded) yield break;
            foreach (var layer in Names)
            {
                var scene = SceneManager.GetSceneByName(layer);
                if (!destination.isLoaded) yield break;
                if (!scene.isLoaded)
                {
                    Debug.LogError($"Missing valley layer {layer}");
                    yield break;
                }
                SceneManager.MergeScenes(scene, destination);
            }
            Ready = true;
            Loaded?.Invoke();
            Loaded = null;
        }
    }
}
