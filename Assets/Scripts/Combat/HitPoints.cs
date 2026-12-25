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
        /// Relève un personnage à 0 point (soldat à terre secouru, étape 33) avec ce nombre de points (au moins 1, au plus le maximum).
        /// Retourne les points rendus (0 si le personnage n'est pas à 0).
        /// </summary>
        public int Revive(int amount)
        {
            if (!IsDead)
            {
                return 0;
            }
            Current = Math.Max(1, Math.Min(amount, Max));
            return Current;
        }

        /// <summary>Remet le nombre de points sauvegardé (étape 55).</summary>
        internal void Set(int amount)
        {
            Current = Math.Max(0, Math.Min(amount, Max));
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
