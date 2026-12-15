using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.UI;

namespace CultivationGame.Core
{
    /// <summary>Keeps the bootstrap scene alive and replaces only the active content scene.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class SceneLoader : MonoBehaviour
    {
        [SerializeField] private string _firstScene = "TitleScreen";
        private string _destination;
        private Transform _session;
        public bool IsLoading => UniverseLayers.Loading || !string.IsNullOrEmpty(_destination);

        private void Awake()
        {
            Services.Register(this);
            SceneManager.sceneLoaded += ActivateContent;
        }

        private void Start()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(ValleyStartKey, false))
            {
                UnityEditor.SessionState.EraseBool(ValleyStartKey);
                Load("Universe");
                return;
            }
#endif
            Load(_firstScene);
        }

#if UNITY_EDITOR
        public const string ValleyStartKey = "CultivationGame.StartValleyThroughBoot";
#endif

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= ActivateContent;
            Services.Unregister(this);
        }

        public static void Load(string destination)
        {
            if (string.IsNullOrEmpty(destination) || !Application.CanStreamedLevelBeLoaded(destination))
                throw new System.ArgumentException("Unknown content scene " + destination);
            if (UniverseLayers.Loading) return;
            var loader = Services.Get<SceneLoader>();
            if (loader == null)
            {
                // A developer can still enter an individual content scene directly.
                SceneManager.LoadScene(destination);
                return;
            }
            if (!loader.IsLoading) loader.StartCoroutine(loader.Change(destination));
        }

        private IEnumerator Change(string destination)
        {
            _destination = destination;
            GameStateMachine.BeginLoading();
            var previous = SceneManager.GetActiveScene();
            if (previous != gameObject.scene && previous.isLoaded)
            {
                SceneManager.SetActiveScene(gameObject.scene);
                yield return SceneManager.UnloadSceneAsync(previous);
            }
            yield return SceneManager.LoadSceneAsync(destination, LoadSceneMode.Additive);
        }

        private void ActivateContent(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || scene.name != _destination) return;
            SceneManager.SetActiveScene(scene);
            _destination = null;
        }

        private static readonly System.Collections.Generic.List<GameObject> DirectSession = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => DirectSession.Clear();

        public static void Keep(GameObject root, bool global = false)
        {
            var loader = Services.Get<SceneLoader>();
            if (loader == null)
            {
                if (!global)
                {
                    DirectSession.RemoveAll(item => item == null);
                    DirectSession.Add(root);
                }
                DontDestroyOnLoad(root);
                return;
            }
            if (root == loader.gameObject) return;
            if (!global && loader._session == null)
            {
                var session = new GameObject("Session");
                SceneManager.MoveGameObjectToScene(session, loader.gameObject.scene);
                session.transform.SetParent(loader.transform, false);
                loader._session = session.transform;
            }
            if (root.scene != loader.gameObject.scene)
                SceneManager.MoveGameObjectToScene(root, loader.gameObject.scene);
            root.transform.SetParent(global ? loader.transform : loader._session, true);
        }

        public static void EndSession()
        {
            var loader = Services.Get<SceneLoader>();
            foreach (var root in DirectSession)
            {
                if (root == null) continue;
                root.SetActive(false);
                Destroy(root);
            }
            DirectSession.Clear();
            if (loader != null && loader._session != null)
            {
                loader._session.gameObject.SetActive(false);
                Destroy(loader._session.gameObject);
                loader._session = null;
            }
        }
    }
}
