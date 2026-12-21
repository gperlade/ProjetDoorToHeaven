using System.Collections.Generic;

namespace DoorToHeaven.AI
{
    /// <summary>Une cible possible pour un garde, réduite à ce qui compte pour la décision.</summary>
    public readonly struct TargetOption
    {
        public TargetOption(int hitChance, int currentHealth)
        {
            HitChance = hitChance;
            CurrentHealth = currentHealth;
        }

        /// <summary>Chance de toucher cette cible, en pourcentage.</summary>
        public int HitChance { get; }

        /// <summary>Points de vie restants de la cible.</summary>
        public int CurrentHealth { get; }
    }

    /// <summary>
    /// Décisions des gardes (logique pure, testée automatiquement).
    /// Livraison 10a : choix de la cible. Les déplacements (se mettre à couvert) viendront en 10b.
    /// </summary>
    public static class EnemyDecisionMaker
    {
        /// <summary>
        /// Choisit la cible (GameDesign) : la meilleure chance de toucher ; à égalité, celle qui a le moins
        /// de points de vie ; à égalité parfaite, la première de la liste.
        /// Retourne l'indice de la cible choisie, ou -1 si la liste est vide.
        /// </summary>
        public static int ChooseTarget(IReadOnlyList<TargetOption> options)
        {
            int best = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (best < 0 || IsBetter(options[i], options[best]))
                {
                    best = i;
                }
            }
            return best;
        }

        private static bool IsBetter(TargetOption candidate, TargetOption current)
        {
            if (candidate.HitChance != current.HitChance)
            {
                return candidate.HitChance > current.HitChance;
            }
            return candidate.CurrentHealth < current.CurrentHealth;
        }
    }
}
