using System;
using System.Collections.Generic;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Options avancées choisies au début d'une campagne (étape 113), comme celles de XCOM 2 : elles se cumulent, et ne changent plus ensuite.
    /// Les valeurs sont sauvegardées : ne jamais les renuméroter (la prochaine : 64).
    /// </summary>
    [Flags]
    public enum CampaignOption
    {
        None = 0,
        /// <summary>Plus de points de vie pour tout le monde.</summary>
        LongFights = 1,
        /// <summary>Chaque soldat a ses points forts et ses points faibles.</summary>
        UnequalSoldiers = 2,
        /// <summary>Plus de tours dans les missions à durée limitée.</summary>
        LongTimers = 4,
        /// <summary>Un blessé vise moins bien.</summary>
        RedFog = 8,
        /// <summary>L'invasion se prépare plus lentement.</summary>
        SlowInvasion = 16,
        /// <summary>Un soldat à 0 point de vie meurt aussitôt.</summary>
        NoRescue = 32
    }

    /// <summary>Noms, explications et effets des options avancées.</summary>
    public static class CampaignOptionRules
    {
        /// <summary>Points de vie des Combats longs, en % de la valeur normale.</summary>
        public const int HealthPercent = 150;
        /// <summary>Tours des Chronos allongés, en %.</summary>
        public const int TurnPercent = 150;
        /// <summary>Durée d'un cran des préparatifs de l'Invasion lente, en %.</summary>
        public const int InvasionPercent = 150;
        /// <summary>Brouillard rouge : précision perdue pour chaque quart des points de vie entamé.</summary>
        public const int WoundAimStep = 5;
        public const string RedFogLabel = "Blessures";

        /// <summary>Toutes les options, dans l'ordre de la fenêtre.</summary>
        public static readonly CampaignOption[] All =
        {
            CampaignOption.LongFights, CampaignOption.LongTimers, CampaignOption.SlowInvasion,
            CampaignOption.UnequalSoldiers, CampaignOption.RedFog, CampaignOption.NoRescue
        };

        public static bool Has(CampaignOption options, CampaignOption option) => (options & option) != 0;

        public static string GetName(CampaignOption option)
        {
            switch (option)
            {
                case CampaignOption.LongFights: return "Combats longs";
                case CampaignOption.UnequalSoldiers: return "Soldats inégaux";
                case CampaignOption.LongTimers: return "Chronos allongés";
                case CampaignOption.RedFog: return "Brouillard rouge";
                case CampaignOption.SlowInvasion: return "Invasion lente";
                case CampaignOption.NoRescue: return "Mort immédiate";
                default: return string.Empty;
            }
        }

        public static string GetDescription(CampaignOption option)
        {
            switch (option)
            {
                case CampaignOption.LongFights: return "Tout le monde a 50 % de points de vie en plus, soldats comme ennemis.";
                case CampaignOption.UnequalSoldiers: return "Chaque soldat a ses points forts et ses points faibles : précision, points de vie, déplacement.";
                case CampaignOption.LongTimers: return "Moitié plus de tours pour les missions à durée limitée et pour les caches de matériaux.";
                case CampaignOption.RedFog: return "Un blessé vise moins bien, soldat ou ennemi : jusqu'à −20 quand il est au plus mal.";
                case CampaignOption.SlowInvasion: return "Les préparatifs de l'invasion prennent moitié plus de temps.";
                case CampaignOption.NoRescue: return "Un soldat à 0 point de vie meurt aussitôt : personne ne peut plus le relever.";
                default: return string.Empty;
            }
        }

        public static int Count(CampaignOption options)
        {
            int count = 0;
            foreach (CampaignOption option in All)
            {
                count += Has(options, option) ? 1 : 0;
            }
            return count;
        }

        /// <summary>« Combats longs, Brouillard rouge », ou vide.</summary>
        public static string FormatList(CampaignOption options)
        {
            var names = new List<string>();
            foreach (CampaignOption option in All)
            {
                if (Has(options, option))
                {
                    names.Add(GetName(option));
                }
            }
            return string.Join(", ", names);
        }

        /// <summary>« 2 options », ou vide.</summary>
        public static string FormatCount(CampaignOption options)
        {
            int count = Count(options);
            return count == 0 ? string.Empty : count + " option" + (count > 1 ? "s" : string.Empty);
        }

        /// <summary>Combats longs : maximum de points de vie d'un personnage, arrondi au plus proche.</summary>
        public static int ScaleHealth(CampaignOption options, int health)
        {
            return Has(options, CampaignOption.LongFights) ? DifficultyLevel.Scale(health, HealthPercent) : health;
        }

        /// <summary>Points de vie perdus ramenés à la valeur normale : les Combats longs n'allongent pas les séjours à l'infirmerie.</summary>
        public static int UnscaleWound(CampaignOption options, int missingHealth)
        {
            return Has(options, CampaignOption.LongFights) && missingHealth > 0 ? (missingHealth * 100 + HealthPercent - 1) / HealthPercent : missingHealth;
        }

        /// <summary>Chronos allongés : dernier tour d'une mission ou d'une cache (0 : pas de limite).</summary>
        public static int ScaleTurns(CampaignOption options, int turns)
        {
            return Has(options, CampaignOption.LongTimers) && turns > 0 ? (turns * TurnPercent + 99) / 100 : turns;
        }

        /// <summary>Brouillard rouge : précision perdue par un blessé (5 par quart de ses points de vie entamé, 20 au plus).</summary>
        public static int GetWoundPenalty(CampaignOption options, int current, int max)
        {
            int lost = max - current;
            return !Has(options, CampaignOption.RedFog) || lost <= 0 || max <= 0 ? 0 : Math.Min(4, (lost * 4 + max - 1) / max) * WoundAimStep;
        }
    }
}
