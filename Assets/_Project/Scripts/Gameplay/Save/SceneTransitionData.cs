using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Save
{
    public static class SceneTransitionData
    {
        // Raised before changing the scene identity or unloading its objects.
        public static event System.Action BeforeSceneTransition;
        public static void CaptureBeforeTransition()
        {
            BeforeSceneTransition?.Invoke();
            RestoringSave = false;
        }
        // Return point — where to go when exiting back to the outer world
        public static string ReturnScene;
        public static Vector3 ReturnPosition;
        public static float ReturnRotationY;
        public static bool HasPendingReturn;

        // Destination spawn — where the player appears in the target scene
        public static Vector3 DestinationPosition;
        public static float DestinationRotationY;
        public static bool HasPendingDestination;
        // Saved positions are applied by SaveService, never by a scene's portal spawn.
        public static bool RestoringSave;

        // Minor Realm — biome and generation seed
        public static BiomeType RealmBiome;
        public static int RealmSeed;
        public static bool IsMinorRealm;

        // Reset static state on every play-mode start (even if Domain Reload is disabled).
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            BeforeSceneTransition = null;
            ResetAll();
        }

        /// <summary>Clears all transition state. Used by play-mode init and New Game.</summary>
        public static void ResetAll()
        {
            HasPendingReturn      = false;
            RestoringSave         = false;
            HasPendingDestination = false;
            IsMinorRealm          = false;
            ReturnScene           = null;
            ReturnPosition        = Vector3.zero;
            ReturnRotationY       = 0f;
            DestinationPosition   = Vector3.zero;
            DestinationRotationY  = 0f;
            RealmBiome            = default;
            RealmSeed             = 0;
        }

        public static void SetRealm(BiomeType biome, int seed)
        {
            RealmBiome   = biome;
            RealmSeed    = seed;
            IsMinorRealm = true;
        }

        public static void SetReturn(string scene, Vector3 pos, float rotY)
        {
            ReturnScene = scene;
            ReturnPosition = pos;
            ReturnRotationY = rotY;
            HasPendingReturn = true;
        }

        public static void SetDestination(Vector3 pos, float rotY = 0f)
        {
            RestoringSave = false;
            DestinationPosition = pos;
            DestinationRotationY = rotY;
            HasPendingDestination = true;
        }

        public static void ClearDestination() => HasPendingDestination = false;
        public static void ClearReturn() => HasPendingReturn = false;
    }
}
