using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>Un élément du calcul de la chance de toucher, affiché dans le panneau de visée.</summary>
    public readonly struct HitModifier
    {
        public HitModifier(string label, int value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }

        /// <summary>Effet en points de pourcentage (positif = bonus, négatif = malus).</summary>
        public int Value { get; }
    }

    /// <summary>
    /// Calcule la chance de toucher (logique pure, testée). Règles validées (GameDesign, section « Combat ») :
    /// précision du tireur, −20 % derrière une couverture partielle, −40 % derrière une couverture totale,
    /// +10 % si le tireur est au moins un niveau plus haut que la cible, résultat borné entre 5 et 95 %.
    /// </summary>
    public static class HitChanceCalculator
    {
        public const int PartialCoverPenalty = 20;
        public const int FullCoverPenalty = 40;
        public const int HeightBonus = 10;
        public const int MinHitChance = 5;
        public const int MaxHitChance = 95;

        /// <summary>Différence de hauteur (en mètres) à partir de laquelle le tireur est "plus haut" (un niveau, rampe exclue).</summary>
        public const float HeightAdvantageThreshold = 0.75f;

        public const string AimLabel = "Précision";
        public const string PartialCoverLabel = "Couverture partielle";
        public const string FullCoverLabel = "Couverture totale";
        public const string HeightLabel = "Position en hauteur";
        public const string ReactionShotLabel = "Tir de réaction";

        /// <summary>
        /// Retourne la chance de toucher, en pourcentage.
        /// Si modifiers n'est pas null, la liste est vidée puis remplie avec le détail du calcul.
        /// </summary>
        /// <param name="aim">Précision du tireur (70 par défaut).</param>
        /// <param name="targetCover">Couverture de la cible face au tireur.</param>
        /// <param name="heightAboveTarget">Hauteur du sol du tireur moins celle du sol de la cible, en mètres.</param>
        /// <param name="reactionPenalty">Malus du tir de réaction (vigilance), 0 pour un tir normal.</param>
        public static int Calculate(int aim, CoverLevel targetCover, float heightAboveTarget, List<HitModifier> modifiers = null,
            int reactionPenalty = 0)
        {
            modifiers?.Clear();
            int chance = aim;
            modifiers?.Add(new HitModifier(AimLabel, aim));

            if (targetCover == CoverLevel.Partial)
            {
                chance -= PartialCoverPenalty;
                modifiers?.Add(new HitModifier(PartialCoverLabel, -PartialCoverPenalty));
            }
            else if (targetCover == CoverLevel.Full)
            {
                chance -= FullCoverPenalty;
                modifiers?.Add(new HitModifier(FullCoverLabel, -FullCoverPenalty));
            }

            if (heightAboveTarget >= HeightAdvantageThreshold)
            {
                chance += HeightBonus;
                modifiers?.Add(new HitModifier(HeightLabel, HeightBonus));
            }

            if (reactionPenalty > 0)
            {
                chance -= reactionPenalty;
                modifiers?.Add(new HitModifier(ReactionShotLabel, -reactionPenalty));
            }

            return Mathf.Clamp(chance, MinHitChance, MaxHitChance);
        }
    }
}
