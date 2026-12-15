namespace CultivationGame.Data
{
    public static class SaveIdentity
    {
#if UNITY_EDITOR
        /// <summary>Gives a persisted asset a stable save id (its GUID) the first time it is validated.</summary>
        public static void Assign(UnityEngine.Object asset, ref string id)
        {
            string path = UnityEditor.AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(path)) return; // transient tests/previews have no persisted identity
            if (string.IsNullOrEmpty(id)) id = UnityEditor.AssetDatabase.AssetPathToGUID(path);
        }
#endif
    }
}
