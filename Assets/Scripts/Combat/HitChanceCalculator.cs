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

        /// <summary>Malus supplémentaire par défaut quand la cible est à l'abri et couverte face au tireur (réglable dans HunkerSettings).</summary>
        public const int HunkerBonus = 20;

        /// <summary>Différence de hauteur (en mètres) à partir de laquelle le tireur est "plus haut" (un niveau, rampe exclue).</summary>
        public const float HeightAdvantageThreshold = 0.75f;

        public const string AimLabel = "Précision";
        public const string PartialCoverLabel = "Couverture partielle";
        public const string FullCoverLabel = "Couverture totale";
        public const string HeightLabel = "Position en hauteur";
        public const string ReactionShotLabel = "Tir de réaction";
        public const string HunkerLabel = "À l'abri";

        /// <summary>
        /// Retourne la chance de toucher, en pourcentage.
        /// Si modifiers n'est pas null, la liste est vidée puis remplie avec le détail du calcul.
        /// </summary>
        /// <param name="aim">Précision du tireur (70 par défaut).</param>
        /// <param name="targetCover">Couverture de la cible face au tireur.</param>
        /// <param name="heightAboveTarget">Hauteur du sol du tireur moins celle du sol de la cible, en mètres.</param>
        /// <param name="reactionPenalty">Malus du tir de réaction (vigilance), 0 pour un tir normal.</param>
        /// <param name="targetHunkerBonus">
        /// Malus supplémentaire si la cible s'est mise à l'abri (0 sinon) : il ne compte que si elle est couverte
        /// face au tireur (partielle ou totale).
        /// </param>
        public static int Calculate(int aim, CoverLevel targetCover, float heightAboveTarget, List<HitModifier> modifiers = null,
            int reactionPenalty = 0, int targetHunkerBonus = 0)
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

            if (targetHunkerBonus > 0 && targetCover != CoverLevel.None)
            {
                chance -= targetHunkerBonus;
                modifiers?.Add(new HitModifier(HunkerLabel, -targetHunkerBonus));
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
