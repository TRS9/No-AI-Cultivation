using UnityEngine;

namespace CultivationGame.Core
{
    /// <summary>
    /// Single place that decides whether the mouse cursor is locked (third-person play)
    /// or free. Spirit Sense (meditation) switches to a free cursor so the player can
    /// build by pointing; panels free the cursor while open. Everything that used to
    /// lock the cursor directly calls <see cref="ApplyDefault"/> instead, so closing a
    /// panel in Spirit Sense never re-locks it.
    /// </summary>
    public static class CursorState
    {
        /// <summary>True while the Spirit Sense camera is active — the cursor stays free.</summary>
        public static bool FreeCursorMode { get; private set; }

        /// <summary>True when the cursor is currently free (visible, unlocked).</summary>
        public static bool IsFree => Cursor.lockState == CursorLockMode.None;

        public static void SetFreeCursorMode(bool on)
        {
            FreeCursorMode = on;
            ApplyDefault();
        }

        public static void Free()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        /// <summary>Locks the cursor for gameplay unless a free-cursor mode is active.</summary>
        public static void ApplyDefault()
        {
            if (FreeCursorMode)
            {
                Free();
                return;
            }
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
    }
}
