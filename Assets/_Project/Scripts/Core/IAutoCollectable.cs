namespace CultivationGame.Core
{
    /// <summary>
    /// Marks a pickup as safe to collect by walking over it.
    ///
    /// Opt-in rather than automatic for everything interactable: mining a vein, opening a
    /// chest or dismantling a machine are all decisions, and auto-firing them by proximity
    /// would take those choices away from the player.
    /// </summary>
    public interface IAutoCollectable : IInteractable
    {
    }
}
