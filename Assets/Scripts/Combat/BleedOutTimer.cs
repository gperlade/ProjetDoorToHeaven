using System;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Compte à rebours d'un soldat à terre (étape 33, validé le 2026-12-23) : logique pure, testable.
    /// Il tombe avec N tours du joueur pour être secouru ; à la fin de chaque tour du joueur, il en perd un ; à 0, il meurt
    /// (avec 3 : s'il tombe pendant la phase ennemie, le joueur a 3 tours complets pour le secourir).
    /// Secouru (Soins ou STABILISER), le compte s'arrête.
    /// </summary>
    public sealed class BleedOutTimer
    {
        /// <summary>Tours avant la mort, par défaut (validé : 3 tours).</summary>
        public const int DefaultTurns = 3;

        /// <summary>Vrai entre la chute et la mort ou le sauvetage.</summary>
        public bool IsBleeding { get; private set; }

        /// <summary>Tours restants avant la mort (0 hors compte à rebours).</summary>
        public int TurnsLeft { get; private set; }

        public void Start(int turns)
        {
            if (turns < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(turns), "Un soldat à terre survit au moins 1 tour.");
            }
            IsBleeding = true;
            TurnsLeft = turns;
        }

        /// <summary>Fin d'un tour du joueur : un tour de moins. Retourne true si le soldat meurt maintenant.</summary>
        public bool Tick()
        {
            if (!IsBleeding)
            {
                return false;
            }
            TurnsLeft--;
            if (TurnsLeft > 0)
            {
                return false;
            }
            IsBleeding = false;
            TurnsLeft = 0;
            return true;
        }

        /// <summary>Soldat secouru ou mort : le compte s'arrête.</summary>
        public void Stop()
        {
            IsBleeding = false;
            TurnsLeft = 0;
        }
    }
}
