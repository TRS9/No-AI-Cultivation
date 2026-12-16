namespace CultivationGame.Core
{
    /// <summary>
    /// Optional companion to <see cref="IInteractable"/>: supplies the short label shown
    /// next to the interact key ("Iron Vein — Mine (48 left)", "Furnace — Running 43%").
    /// </summary>
    public interface IInteractPrompt
    {
        string InteractPrompt { get; }
    }
}
