using System;
using System.Collections.Generic;
using DoorToHeaven.Skills;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Hôte de la Tok'ra (étape 162), logique pure et testable. Quand l'alliance est assez forte, un symbiote tok'ra qui a perdu son hôte
    /// cherche un volontaire : un de nos soldats partage alors son corps avec lui, pour toujours. La proposition est une décision du
    /// commandant (Decision_Host) ; un seul hôte par campagne.
    /// </summary>
    public static class CampaignHosts
    {
        public const string HostColor = "#9CD0FF";
        /// <summary>Points de vie en plus, et points de vie récupérés à chaque tour.</summary>
        public const int Health = 2;
        public const int Regeneration = 1;
        /// <summary>Vitesse de soins en plus à la base, en % : 100, deux fois plus vite.</summary>
        public const int HealingSpeed = 100;
        /// <summary>Points d'alliance perdus avec la Tok'ra si l'hôte meurt : le symbiote meurt avec lui.</summary>
        public const int LossPoints = -2;

        private static readonly string[] Names = { "Oshek", "Nuriel", "Ishtael", "Varesh", "Tal'mar", "Sennuth" };

        private static readonly SkillModifier[] Modifiers =
        {
            new SkillModifier(PerkType.Health, Health), new SkillModifier(PerkType.Regeneration, Regeneration), new SkillModifier(PerkType.ClearMind, 1),
            new SkillModifier(PerkType.SymbioteSense, 1)
        };

        public static bool IsHost(SoldierRecord soldier) => soldier != null && !string.IsNullOrEmpty(soldier.symbiote);

        /// <summary>L'hôte de cette campagne, vivant ou mort ; null s'il n'y en a pas encore eu.</summary>
        public static SoldierRecord Find(CampaignState state) => state?.soldiers?.Find(IsHost);

        internal static void Join(SoldierRecord soldier, Random random)
        {
            if (soldier != null && !IsHost(soldier))
            {
                soldier.symbiote = Names[random.Next(Names.Length)];
            }
        }

        /// <summary>Effets permanents au combat, avec ceux des compétences et des décorations.</summary>
        public static void CollectModifiers(SoldierRecord soldier, List<SkillModifier> modifiers)
        {
            if (IsHost(soldier))
            {
                modifiers.AddRange(Modifiers);
            }
        }

        /// <summary>Points perdus avec la Tok'ra pendant cette mission (0 : l'hôte n'y est pas mort).</summary>
        internal static int GetLoss(CampaignState state, MissionReport report)
        {
            SoldierRecord host = Find(state);
            return host != null && report?.deadSoldierIds != null && report.deadSoldierIds.Contains(host.id) ? LossPoints : 0;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Ce que le joueur lit avant de choisir.</summary>
        public static string FormatEffects()
        {
            return $"hôte de la Tok'ra pour toujours : {SkillTreeText.FormatSummary(Modifiers)}, blessures soignées deux fois plus vite";
        }

        /// <summary>Ligne de la fiche du soldat ; vide pour les autres.</summary>
        public static string FormatSheet(SoldierRecord soldier)
        {
            return IsHost(soldier) ? $"<color={HostColor}>Hôte de la Tok'ra : partage son corps avec {soldier.symbiote}</color>" : string.Empty;
        }

        /// <summary>Marque dans la liste du personnel ; vide pour les autres.</summary>
        public static string FormatMark(SoldierRecord soldier) => IsHost(soldier) ? $"<color={HostColor}>hôte tok'ra</color>" : string.Empty;
    }
}
