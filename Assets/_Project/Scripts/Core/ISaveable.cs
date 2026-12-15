namespace CultivationGame.Core
{
    /// <summary>A stable key within a session or scene and a deterministic restore order.</summary>
    public interface ISaveable
    {
        string SaveKey { get; }
        int Order { get; }
        object Capture();
        void Restore(object snapshot);
    }
}
