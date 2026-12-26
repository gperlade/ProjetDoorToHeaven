using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Ashrak lancé aux trousses de la base (étape 89), sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class AshrakHunt
    {
        /// <summary>Un Ashrak suit nos équipes.</summary>
        public bool active;
        /// <summary>Heures avant que l'ennemi en envoie un (0 : pas encore tiré).</summary>
        public int hoursToNext;
        /// <summary>Missions où il aurait pu venir et n'est pas venu : chacune rend la suivante plus dangereuse.</summary>
        public int quietMissions;
        /// <summary>Ashraks tués ou capturés depuis le début de la campagne.</summary>
        public int beaten;
    }

    /// <summary>Ce que l'Ashrak est devenu dans une mission. L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum AshrakOutcome
    {
        /// <summary>Il n'est pas venu.</summary>
        None = 0,
        Escaped = 1,
        Killed = 2,
        Captured = 3
    }

    /// <summary>Réglages de la traque (étape 89), créés par CampaignSettings.StoryRules.</summary>
    public sealed class AshrakRules
    {
        /// <summary>Premier Ashrak, puis délai après la mort du précédent, en jours (tirés au hasard entre les deux).</summary>
        public int FirstMinDays = 36;
        public int FirstMaxDays = 46;
        public int MinDays = 35;
        public int MaxDays = 55;
        /// <summary>Ashraks envoyés pendant toute la campagne, au plus.</summary>
        public int MaxHunters = 3;
        /// <summary>Chances sur 100 qu'il vienne en mission, et en plus après chaque mission tranquille.</summary>
        public int Chance = 35;
        public int ChancePerQuietMission = 25;
        /// <summary>Ashrak vaincu : confiance gagnée, et crans retirés à l'invasion.</summary>
        public int Confidence = 5;
        public int InvasionReduction = 1;
        /// <summary>Son voile, pris sur lui (étape 118) : nom du fichier de l'objet dans le catalogue de l'armurerie.</summary>
        public string VeilItemId = "Device_Veil";
    }

    /// <summary>
    /// Traque de l'Ashrak (étape 89), logique pure et testable. Comme les Élus de XCOM 2, un assassin unique revient de mission en mission
    /// jusqu'à ce qu'il soit tué ou capturé. Il vise le meilleur soldat de l'équipe. Son comportement au combat est dans EnemyTurnController
    /// (fichier Hunter) et UnitCloak.
    /// </summary>
    public static class CampaignAshrak
    {
        private static readonly Random SharedRandom = new Random();

        public static bool IsActive(CampaignState state) => state?.ashrak != null && state.ashrak.active;

        /// <summary>Le temps passe : l'ennemi envoie un Ashrak, puis un autre quelque temps après la mort du précédent.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, Random random = null)
        {
            AshrakRules rules = story?.Ashrak;
            if (state == null || rules == null || hours <= 0 || !state.storyInitialized || state.IsCampaignOver)
            {
                return;
            }
            state.ashrak ??= new AshrakHunt();
            AshrakHunt hunt = state.ashrak;
            if (hunt.active || hunt.beaten >= rules.MaxHunters)
            {
                return;
            }
            if (hunt.hoursToNext <= 0)
            {
                // Première fois : compté depuis le début de la campagne (une partie plus ancienne attend au moins quelques jours).
                int first = DrawHours(rules.FirstMinDays, rules.FirstMaxDays, random) - state.day * BaseConstruction.HoursPerDay;
                hunt.hoursToNext = Math.Max(4 * BaseConstruction.HoursPerDay, first);
            }
            hunt.hoursToNext -= hours;
            if (hunt.hoursToNext > 0)
            {
                return;
            }
            hunt.hoursToNext = 0;
            hunt.active = true;
            hunt.quietMissions = 0;
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.AshrakHunt, chapter = hunt.beaten });
        }

        private static int DrawHours(int minDays, int maxDays, Random random)
        {
            int min = Math.Max(1, minDays) * BaseConstruction.HoursPerDay;
            return (random ?? SharedRandom).Next(min, Math.Max(min, maxDays * BaseConstruction.HoursPerDay) + 1);
        }

        /// <summary>Missions où il peut venir : dehors, contre des Goa'uld, sans garde imposée par l'histoire.</summary>
        public static bool CanCome(MissionPlan plan)
        {
            return plan != null && !plan.testMap && !plan.infested && !plan.IsInsideShip && (plan.siteGuards == null || plan.siteGuards.Length == 0)
                && !MissionTypeRules.IsVillageCall(plan.type) && plan.type != MissionType.BaseDefense;
        }

        public static int GetChance(CampaignState state, AshrakRules rules)
        {
            return IsActive(state) && rules != null ? Math.Min(100, rules.Chance + state.ashrak.quietMissions * rules.ChancePerQuietMission) : 0;
        }

        /// <summary>Départ de l'équipe : est-ce qu'il la suit ? Si oui, il a déjà choisi sa cible.</summary>
        public static void PreparePlan(CampaignState state, StoryRules story, IReadOnlyList<int> squad, MissionPlan plan, Random random = null)
        {
            if (plan == null)
            {
                return;
            }
            plan.ashrak = CanCome(plan) && (random ?? SharedRandom).Next(100) < GetChance(state, story?.Ashrak);
            plan.ashrakTargetId = plan.ashrak ? ChooseTarget(state, squad) : 0;
        }

        /// <summary>Le soldat le plus gradé de l'équipe, puis le plus expérimenté.</summary>
        public static int ChooseTarget(CampaignState state, IReadOnlyList<int> squad)
        {
            SoldierRecord best = null;
            for (int i = 0; state != null && squad != null && i < squad.Count; i++)
            {
                SoldierRecord soldier = state.FindSoldier(squad[i]);
                if (soldier != null && (best == null || soldier.rank > best.rank || (soldier.rank == best.rank && soldier.xp > best.xp)))
                {
                    best = soldier;
                }
            }
            return best != null ? best.id : 0;
        }

        /// <summary>Retour de mission. Vaincu, il disparaît pour de bon ; sinon il reviendra.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, Random random = null)
        {
            AshrakRules rules = story?.Ashrak;
            if (state == null || report == null || rules == null || !IsActive(state))
            {
                return;
            }
            AshrakHunt hunt = state.ashrak;
            if (report.ashrak != AshrakOutcome.Killed && report.ashrak != AshrakOutcome.Captured)
            {
                hunt.quietMissions = report.ashrak == AshrakOutcome.Escaped ? 0 : hunt.quietMissions + 1;
                return;
            }
            hunt.active = false;
            hunt.quietMissions = 0;
            hunt.beaten++;
            hunt.hoursToNext = DrawHours(rules.MinDays, rules.MaxDays, random);
            state.confidence = Math.Clamp(state.confidence + rules.Confidence, 0, 100);
            CampaignStory.ReduceInvasion(state, story, rules.InvasionReduction);
            report.ashrakConfidence = rules.Confidence;
            // Étape 118 : son voile est à nous si on peut fouiller la zone, ou s'il est entre nos mains.
            report.ashrakVeil = report.victory || report.ashrak == AshrakOutcome.Captured;
            if (report.ashrakVeil)
            {
                CampaignArmory.AddStock(state, rules.VeilItemId, 1);
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.AshrakHunt;

        public static string FormatNewsTitle() => "UN ASHRAK À NOS TROUSSES";

        public static string FormatNewsBody(StoryNews news)
        {
            string opening = news.chapter > 0
                ? "La mort du dernier assassin n'a pas découragé Montu : il vient d'en payer un autre."
                : "Un message de la Tok'ra, une seule ligne : « Montu a payé un Ashrak. » Les Ashraks sont les assassins des Goa'uld. On ne les voit "
                    + "jamais arriver.";
            return opening + "\n\n"
                + "Il suivra nos équipes d'un monde à l'autre. <b>Invisible</b>, il attend que le combat commence, puis frappe à la lame notre "
                + "meilleur soldat.\n\n"
                + $"• À {Combat.UnitCloak.RevealRadius} cases ou moins, on le devine : restez groupés, et gardez des soldats en vigilance.\n"
                + "• Quand il vient de frapper, tout le monde le voit. Un tir qui le touche l'empêche de disparaître au tour suivant.\n\n"
                + "Il peut surgir dans n'importe quelle mission, jusqu'à ce qu'il soit tué ou capturé. Son <b>voile</b> serait alors à nous.";
        }

        /// <summary>Ligne du suivi des projets, ou vide.</summary>
        public static string FormatProgressLine(CampaignState state) => IsActive(state) ? "Un Ashrak suit nos équipes" : string.Empty;

        private const string VeilText = "\n<color=#8CE08C>Son voile est à l'armurerie : un soldat peut le porter à la place d'une grenade.</color>";

        /// <summary>Ligne du rapport de mission (vide s'il n'est pas venu).</summary>
        public static string FormatReport(MissionReport report)
        {
            switch (report?.ashrak ?? AshrakOutcome.None)
            {
                case AshrakOutcome.Escaped:
                    return "<color=#FF8A70>L'Ashrak court toujours : il reviendra.</color>";
                case AshrakOutcome.Killed:
                    return $"<color=#8CE08C>L'Ashrak est mort. Confiance +{report.ashrakConfidence}, l'invasion prend du retard.</color>"
                        + (report.ashrakVeil ? VeilText : string.Empty);
                case AshrakOutcome.Captured:
                    return $"<color=#8CE08C>L'Ashrak est capturé vivant. Confiance +{report.ashrakConfidence}, l'invasion prend du retard.</color>"
                        + (report.ashrakVeil ? VeilText : string.Empty);
                default:
                    return string.Empty;
            }
        }
    }
}
