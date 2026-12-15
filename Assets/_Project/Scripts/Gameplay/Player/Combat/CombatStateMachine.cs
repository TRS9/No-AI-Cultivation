using UnityEngine;
using Swing = CultivationGame.Player.PlayerCombatController.Swing;

namespace CultivationGame.Player
{
    internal sealed class CombatStateMachine
    {
        private float lastSwing = float.NegativeInfinity;
        private bool followUp;

        public void Reset()
        {
            lastSwing = float.NegativeInfinity;
            followUp = false;
        }

        public Swing BeginSwing(float now, float comboWindow, float charge)
        {
            bool chain = now - lastSwing <= comboWindow;
            lastSwing = now;
            if (charge > 1.001f)
            {
                followUp = false;
                return Swing.Charged;
            }
            bool alternate = chain && followUp;
            followUp = !alternate;
            return alternate ? Swing.FollowUp : Swing.Primary;
        }
    }

    internal sealed class MomentumTracker
    {
        public int Stacks { get; private set; }
        private float expires;

        public void Add(float now, int maximum, float duration)
        {
            Stacks = Mathf.Min(Stacks + 1, maximum);
            expires = now + duration;
        }

        public bool Clear()
        {
            if (Stacks == 0) return false;
            Stacks = 0;
            expires = 0;
            return true;
        }

        public bool Expired(float now) => Stacks > 0 && now >= expires;
    }

    internal static class CombatMath
    {
        public static float Strike(float damage, float buff, float charge, float momentum) => damage * buff * charge * momentum;

        public static float Reduction(float defense, float half)
        {
            defense = Mathf.Max(0, defense);
            return defense / (defense + Mathf.Max(1f, half));
        }

        public static float Fall(float height, int realm, float health, float safe, float bonus,
            float perMetre, float limit, float reduction)
        {
            float excess = height - (safe + bonus * Mathf.Max(0, realm));
            if (excess <= 0f || health <= 0f) return 0f;
            return health * Mathf.Min(excess * perMetre, limit) * (1f - reduction);
        }
    }
}
