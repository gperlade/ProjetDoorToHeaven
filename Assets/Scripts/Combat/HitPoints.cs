using System;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Points de vie d'un personnage : logique pure, sans Unity, donc testable.
    /// Les points ne descendent jamais sous 0.
    /// </summary>
    public sealed class HitPoints
    {
        public HitPoints(int max)
        {
            if (max < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(max), "Un personnage doit avoir au moins 1 point de vie.");
            }

            Max = max;
            Current = max;
        }

        public int Max { get; }
        public int Current { get; private set; }
        public bool IsDead => Current <= 0;

        /// <summary>
        /// Rend des points de vie, sans dépasser le maximum. Retourne les points réellement rendus
        /// (0 si le personnage est éliminé ou déjà à son maximum).
        /// </summary>
        public int ApplyHealing(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Les soins ne peuvent pas être négatifs.");
            }
            if (IsDead)
            {
                return 0;
            }

            int healed = Math.Min(amount, Max - Current);
            Current += healed;
            return healed;
        }

        /// <summary>
        /// Retire des points de vie. Retourne les dégâts réellement subis
        /// (jamais plus que les points restants ; 0 si le personnage est déjà éliminé).
        /// </summary>
        public int ApplyDamage(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Les dégâts ne peuvent pas être négatifs.");
            }

            int taken = Math.Min(amount, Current);
            Current -= taken;
            return taken;
        }
    }
}
