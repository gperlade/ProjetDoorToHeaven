using System;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// "Porte-monnaie" de points d'action d'un soldat : logique pure, sans Unity, donc testable.
    /// Les points ne descendent jamais sous 0 et ne dépassent jamais le maximum.
    /// </summary>
    public sealed class ActionPoints
    {
        public ActionPoints(int max)
        {
            if (max < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(max), "Le maximum de points d'action ne peut pas être négatif.");
            }

            Max = max;
            Current = max;
        }

        /// <summary>Nombre de points au début de chaque tour.</summary>
        public int Max { get; }

        /// <summary>Points restants pour ce tour.</summary>
        public int Current { get; private set; }

        /// <summary>Vrai si la dépense est possible (au moins 1 point, et pas plus que les points restants).</summary>
        public bool CanSpend(int amount)
        {
            return amount > 0 && amount <= Current;
        }

        /// <summary>Dépense les points si c'est possible ; sinon ne change rien et retourne false.</summary>
        public bool TrySpend(int amount)
        {
            if (!CanSpend(amount))
            {
                return false;
            }

            Current -= amount;
            return true;
        }

        /// <summary>Dépense tous les points restants (pour une action qui termine le tour du soldat). Retourne true si la valeur a changé.</summary>
        public bool SpendAll()
        {
            if (Current == 0)
            {
                return false;
            }

            Current = 0;
            return true;
        }

        /// <summary>Rend des points, sans dépasser le maximum. Retourne le nombre de points réellement rendus.</summary>
        public int Restore(int amount)
        {
            if (amount <= 0)
            {
                return 0;
            }

            int restored = Math.Min(amount, Max - Current);
            Current += restored;
            return restored;
        }

        /// <summary>Remet le nombre de points sauvegardé (étape 55).</summary>
        internal void Set(int amount)
        {
            Current = Math.Max(0, Math.Min(amount, Max));
        }

        /// <summary>Remet les points au maximum. Retourne true si la valeur a changé.</summary>
        public bool Refill()
        {
            if (Current == Max)
            {
                return false;
            }

            Current = Max;
            return true;
        }
    }
}
