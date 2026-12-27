using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Un ennemi capturé (étape 80) : dans le bilan d'une mission, puis dans une cellule de la base. Sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class EnemyPrisoner
    {
        /// <summary>Type d'ennemi (EnemyTypeData.Key) et son nom affiché.</summary>
        public string typeKey = string.Empty;
        public string typeName = string.Empty;
        /// <summary>Temps d'interrogatoire restant.</summary>
        public int hoursLeft;
    }

    /// <summary>Ce qu'un prisonnier peut apporter.</summary>
    [Serializable]
    public sealed class InterrogationOutcome
    {
        [Tooltip("Poids au tirage : 40 et 60 donnent 40 % et 60 %.")]
        [Min(0)] public int weight = 1;
        [TextArea(2, 4)] public string text = string.Empty;
        public DecisionEffects effects = new DecisionEffects();
    }

    /// <summary>Interrogatoire d'un type d'ennemi.</summary>
    [Serializable]
    public sealed class InterrogationProfile
    {
        [Tooltip("Type d'ennemi : jaffa, zat, officier, elite, unas, goauld, ashrak.")]
        public string typeKey = "jaffa";
        [Tooltip("Durée de l'interrogatoire, en jours.")]
        [Min(1)] public int days = 3;
        public InterrogationOutcome[] outcomes = Array.Empty<InterrogationOutcome>();
    }

    /// <summary>Réglages des interrogatoires (étape 80), créés par CampaignSettings.StoryRules.</summary>
    public sealed class InterrogationRules
    {
        public IReadOnlyList<InterrogationProfile> Profiles = CreateDefaults();
        /// <summary>Cellules de chaque poste de sécurité actif.</summary>
        public int CellsPerPost = 2;
        /// <summary>Prisonnier remis au commandement, faute de cellule libre.</summary>
        public int TransferBudget = 20000;
        public int TransferConfidence = 1;
        /// <summary>De quoi donner ce que le prisonnier apporte (recrues, adresses…), comme pour une décision.</summary>
        public DecisionRules Rewards = new DecisionRules();

        /// <summary>
        /// Interrogatoire de ce type ; le premier de la liste pour un type inconnu ; null si la liste est vide. Un infiltré (étape 112) est un Goa'uld ; un prêtre
        /// (étape 119) sait ce que sait un officier.
        /// </summary>
        public InterrogationProfile Find(string typeKey)
        {
            if (typeKey == Objectives.InfiltrationRules.Key)
            {
                typeKey = "goauld";
            }
            else if (typeKey == Maps.PriestRules.Key)
            {
                typeKey = "officier";
            }
            else if (typeKey == CampaignTrust.DirectorKey)
            {
                typeKey = "goauld"; // étape 145 : sous le costume, un symbiote
            }
            else if (typeKey == CampaignTrust.CommandoKey)
            {
                typeKey = CampaignTrust.AgentKey;
            }
            foreach (InterrogationProfile profile in Profiles)
            {
                if (profile != null && profile.typeKey == typeKey)
                {
                    return profile;
                }
            }
            return Profiles.Count > 0 ? Profiles[0] : null;
        }

        /// <summary>Interrogatoires d'origine (modifiables ensuite dans CampaignSettings).</summary>
        public static InterrogationProfile[] CreateDefaults()
        {
            return new[]
            {
                Profile("jaffa", 3,
                    Outcome(45, "Il donne l'adresse d'un monde où son bataillon venait se ravitailler.", new DecisionEffects { addresses = 1 }),
                    Outcome(30, "Il indique une réserve cachée près de la porte où il montait la garde. Une équipe l'a vidée dans la nuit.",
                        new DecisionEffects { naquadah = 4, trinium = 3 }),
                    Outcome(25, "Il a longtemps gardé le silence. Puis il a dit que ses dieux étaient faux, et il a demandé à se battre à nos côtés.",
                        new DecisionEffects { volunteers = 1, volunteerClassId = "Class_Jaffa" })),
                Profile("zat", 3,
                    Outcome(45, "Il gardait un entrepôt de minerai. Il en donne le code, contre la promesse de ne pas être renvoyé chez les siens.",
                        new DecisionEffects { naquadah = 5, trinium = 4 }),
                    Outcome(30, "Il donne l'adresse du monde où sa garnison est relevée.", new DecisionEffects { addresses = 1 }),
                    Outcome(25, "Il veut libérer sa famille, et il sait qu'il n'y arrivera pas seul. Il s'engage avec nous.",
                        new DecisionEffects { volunteers = 1, volunteerClassId = "Class_Jaffa" })),
                Profile("officier", 5,
                    Outcome(40, "Il connaît la route des convois de la flotte. Des Jaffas rebelles en ont intercepté un grâce à lui.",
                        new DecisionEffects { invasion = -1 }),
                    Outcome(35, "Il a expliqué comment ses hommes se déploient, et ce qui leur fait peur. Toutes les équipes en ont tiré des leçons.",
                        new DecisionEffects { experience = 10 }),
                    Outcome(25, "Sa carte des garnisons était cousue dans sa cape : deux mondes que nous ne connaissions pas.",
                        new DecisionEffects { addresses = 2 })),
                Profile("elite", 5,
                    Outcome(40, "Garde personnel d'un lieutenant de Montu, il sait où ses vaisseaux font relâche. Un chantier a brûlé.",
                        new DecisionEffects { invasion = -1 }),
                    Outcome(30, "Il livre l'emplacement d'un dépôt réservé à la garde. Il n'était presque plus surveillé.",
                        new DecisionEffects { naquadah = 8, trinium = 4 }),
                    Outcome(30, "Un guerrier de ce rang ne parle pas : il observe. Il a vu des Jaffas libres manger à notre table. Il reste.",
                        new DecisionEffects { volunteers = 1, volunteerClassId = "Class_Jaffa" })),
                Profile("unas", 4,
                    Outcome(60, "Nos linguistes ont appris assez de mots pour négocier. Son clan nous laisse creuser dans sa montagne.",
                        new DecisionEffects { naquadah = 8 }),
                    Outcome(40, "Relâché près de sa caverne, il est revenu le lendemain avec des pierres pour nous remercier. C'était du trinium.",
                        new DecisionEffects { trinium = 9 })),
                Profile("goauld", 8,
                    Outcome(50, "Le parasite vendrait n'importe qui pour vivre un jour de plus. Il a livré les plans de la flotte de son maître.",
                        new DecisionEffects { invasion = -2, confidence = 3 }),
                    Outcome(30, "Il a cru acheter sa liberté avec son trésor. Nous avons gardé le trésor, et le prisonnier.",
                        new DecisionEffects { naquadah = 15, trinium = 8, confidence = 3 }),
                    Outcome(20, "Il a trahi un rival : deux de ses mondes, et le chantier où il construisait ses vaisseaux.",
                        new DecisionEffects { invasion = -1, addresses = 2, confidence = 3 })),
                Profile("ashrak", 8,
                    Outcome(45, "Il n'a pas de maître, seulement des clients. Pour rester en vie, il a donné la liste des prochains, et ce qu'ils préparent.",
                        new DecisionEffects { invasion = -2, confidence = 3 }),
                    Outcome(30, "Il a échangé ses caches contre une cellule avec une fenêtre. Trois mondes, trois réserves, aucune surveillée.",
                        new DecisionEffects { naquadah = 12, trinium = 10, addresses = 1 }),
                    Outcome(25, "Il a montré à nos équipes, une fois, comment il entre dans une pièce gardée. Personne ici ne dormira plus de la même façon.",
                        new DecisionEffects { experience = 15 })),
                Profile(CampaignTrust.AgentKey, 3,
                    Outcome(45, "Il travaillait pour l'argent. Il a donné le numéro du compte où on le payait, et le mot de passe.",
                        new DecisionEffects { budget = 60000 }),
                    Outcome(30, "Il a servi dans nos rangs, autrefois. Il a montré comment ses équipes s'entraînent, et nous avons pris des notes.",
                        new DecisionEffects { experience = 10 }),
                    Outcome(25, "Il a donné trois noms. Trois bureaux se sont vidés à Washington le lendemain matin.",
                        new DecisionEffects { confidence = 5 })),
                Profile(CampaignTrust.ChiefKey, 5,
                    Outcome(50, "Un homme habitué à négocier. Contre une cellule avec une fenêtre, il a rendu la caisse de son réseau.",
                        new DecisionEffects { budget = 100000 }),
                    Outcome(50, "Son carnet contenait des noms, des dates et des sommes. Le commandement ne nous a jamais autant aimés.",
                        new DecisionEffects { confidence = 8 }))
            };
        }

        private static InterrogationProfile Profile(string key, int days, params InterrogationOutcome[] outcomes)
        {
            return new InterrogationProfile { typeKey = key, days = days, outcomes = outcomes };
        }

        private static InterrogationOutcome Outcome(int weight, string text, DecisionEffects effects)
        {
            return new InterrogationOutcome { weight = weight, text = text, effects = effects };
        }
    }

    /// <summary>
    /// Prisonniers ennemis (étape 80), logique pure et testable. Comme dans XCOM, un ennemi assommé puis capturé est interrogé à la base :
    /// il faut un poste de sécurité actif, deux cellules chacun. Les interrogatoires ont lieu l'un après l'autre. Sans cellule libre, le
    /// prisonnier est remis au commandement contre une petite récompense.
    /// </summary>
    public static class CampaignInterrogation
    {
        /// <summary>Hasard par défaut (les tests passent le leur).</summary>
        private static readonly Random SharedRandom = new Random();

        /// <summary>Cellules des postes de sécurité actifs.</summary>
        public static int CountCells(CampaignState state, InterrogationRules rules, TechnologyRules technology)
        {
            return rules == null ? 0 : CampaignResearch.CountActiveRooms(state, RoomType.SecurityPost, technology) * Math.Max(0, rules.CellsPerPost);
        }

        /// <summary>Retour de mission : chaque prisonnier ramené va dans une cellule, ou chez le commandement. Écrit la ligne du rapport.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, TechnologyRules technology)
        {
            InterrogationRules rules = story?.Interrogation;
            if (state == null || report?.capturedEnemies == null || rules == null || report.capturedEnemies.Count == 0)
            {
                return;
            }
            state.enemyPrisoners ??= new List<EnemyPrisoner>();
            int cells = CountCells(state, rules, technology);
            int faster = Math.Min(90, CampaignAlliances.GetAbility(state, story.Alliances, AllianceAbility.FastInterrogation)); // étape 83 : un Tok'ra aide
            var held = new List<string>();
            var transferred = new List<string>();
            foreach (EnemyPrisoner prisoner in report.capturedEnemies)
            {
                InterrogationProfile profile = rules.Find(prisoner.typeKey);
                if (profile != null && state.enemyPrisoners.Count < cells)
                {
                    prisoner.hoursLeft = Math.Max(1, profile.days) * BaseConstruction.HoursPerDay * (100 - faster) / 100;
                    state.enemyPrisoners.Add(prisoner);
                    held.Add(prisoner.typeName);
                    continue;
                }
                transferred.Add(prisoner.typeName);
                state.budget += rules.TransferBudget;
                state.confidence = Math.Clamp(state.confidence + rules.TransferConfidence, 0, 100);
            }

            var lines = new List<string>();
            if (held.Count > 0)
            {
                lines.Add($"{(held.Count > 1 ? "Prisonniers" : "Prisonnier")} : {string.Join(", ", held)} (cellules du poste de sécurité)");
            }
            if (transferred.Count > 0)
            {
                lines.Add($"{(transferred.Count > 1 ? "Remis" : "Prisonnier remis")} au commandement, {(cells > 0 ? "cellules pleines" : "faute de poste de sécurité")} : "
                    + $"{string.Join(", ", transferred)} (+{CampaignRules.FormatBudget((long)rules.TransferBudget * transferred.Count)}, "
                    + $"confiance +{rules.TransferConfidence * transferred.Count})");
            }
            report.prisonerNews = string.Join("\n", lines);
        }

        /// <summary>Le temps passe : le premier prisonnier est interrogé, puis le suivant. Rien n'avance sans poste de sécurité actif.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, TechnologyRules technology, Random random = null)
        {
            InterrogationRules rules = story?.Interrogation;
            if (state?.enemyPrisoners == null || state.enemyPrisoners.Count == 0 || rules == null || state.IsCampaignOver
                || CountCells(state, rules, technology) <= 0)
            {
                return;
            }
            hours += CampaignStaff.GetExtraHours(CampaignStaff.GetHour(state), hours, GetSpeedBonus(state, technology)); // étape 108
            while (hours > 0 && state.enemyPrisoners.Count > 0)
            {
                EnemyPrisoner prisoner = state.enemyPrisoners[0];
                int spent = Math.Min(hours, Math.Max(0, prisoner.hoursLeft));
                prisoner.hoursLeft -= spent;
                hours -= spent;
                if (prisoner.hoursLeft > 0)
                {
                    return;
                }
                state.enemyPrisoners.RemoveAt(0);
                Finish(state, prisoner, story, rules, random ?? SharedRandom);
            }
        }

        /// <summary>Vitesse en plus, en %, si un poste de sécurité actif a un spécialiste (étape 108) ou touche la salle de commandement (étape 141).</summary>
        private static int GetSpeedBonus(CampaignState state, TechnologyRules technology)
        {
            StaffRules staff = technology?.Staff;
            return staff == null ? 0 : (CampaignStaff.CountActive(state, RoomType.SecurityPost, technology.FindRoom) > 0 ? staff.SpeedPercent : 0)
                + (RoomNeighbors.CountActive(state, RoomType.SecurityPost, technology.FindRoom) > 0 ? staff.NeighborPercent : 0);
        }

        private static void Finish(CampaignState state, EnemyPrisoner prisoner, StoryRules story, InterrogationRules rules, Random random)
        {
            InterrogationOutcome outcome = Draw(rules.Find(prisoner.typeKey), random);
            if (outcome == null)
            {
                return;
            }
            string changes = CampaignDecisions.Apply(state, outcome.effects, story, rules.Rewards, random);
            state.storyNews ??= new List<StoryNews>();
            var news = new StoryNews { type = StoryNewsType.Interrogation };
            state.storyNews.Add(news); // avant les alliances : un palier atteint est annoncé après
            string allies = AddAlliancePoints(state, outcome, story, random);
            string lead = CampaignTrust.IsTrustKey(prisoner.typeKey) ? CampaignTrust.AddLead(state) : string.Empty; // étape 145
            news.detail = $"{prisoner.typeName}\n{outcome.text}\n\n{changes}" + (allies.Length > 0 ? "\n" + allies : string.Empty)
                + (lead.Length > 0 ? "\n\n" + lead : string.Empty);
        }

        /// <summary>Étape 83 : les Tok'ra apprécient nos renseignements, les Jaffas libres un guerrier qui change de camp.</summary>
        private static string AddAlliancePoints(CampaignState state, InterrogationOutcome outcome, StoryRules story, Random random)
        {
            AllianceRules rules = story.Alliances;
            if (rules == null || rules.interrogation <= 0)
            {
                return string.Empty;
            }
            CampaignAlliances.AddPoints(state, AllyFaction.Tokra, rules.interrogation, story, random);
            string text = "Alliances : " + CampaignAlliances.FormatChange(AllyFaction.Tokra, rules.interrogation);
            if (outcome.effects.volunteers > 0 && rules.prisonerJoined > 0)
            {
                CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, rules.prisonerJoined, story, random);
                text += ", " + CampaignAlliances.FormatChange(AllyFaction.FreeJaffa, rules.prisonerJoined);
            }
            return text;
        }

        internal static InterrogationOutcome Draw(InterrogationProfile profile, Random random)
        {
            int total = 0;
            foreach (InterrogationOutcome outcome in profile?.outcomes ?? Array.Empty<InterrogationOutcome>())
            {
                total += Math.Max(0, outcome.weight);
            }
            int roll = total > 0 ? random.Next(total) : 0;
            foreach (InterrogationOutcome outcome in profile?.outcomes ?? Array.Empty<InterrogationOutcome>())
            {
                roll -= Math.Max(0, outcome.weight);
                if (roll < 0)
                {
                    return outcome;
                }
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Interrogation;

        public static string FormatNewsTitle() => "FIN DE L'INTERROGATOIRE";

        public static string FormatNewsBody(StoryNews news)
        {
            int end = news.detail.IndexOf('\n');
            return end < 0 ? $"<b>{news.detail}</b>" : $"<b>{news.detail.Substring(0, end)}</b>\n\n{news.detail.Substring(end + 1).TrimEnd()}";
        }

        /// <summary>« Interrogatoire : Officier jaffa — 4 j 6 h (1 prisonnier en attente) » (liste des travaux), ou vide.</summary>
        public static string FormatProgressLine(CampaignState state, StoryRules story, TechnologyRules technology)
        {
            if (state?.enemyPrisoners == null || state.enemyPrisoners.Count == 0)
            {
                return string.Empty;
            }
            EnemyPrisoner first = state.enemyPrisoners[0];
            int waiting = state.enemyPrisoners.Count - 1;
            string time = CountCells(state, story?.Interrogation, technology) > 0 ? CampaignMedical.FormatDuration(CampaignMedical.Shorten(first.hoursLeft, GetSpeedBonus(state, technology)))
                : "arrêté, aucun poste de sécurité actif";
            return $"Interrogatoire : {first.typeName} — {time}"
                + (waiting > 0 ? $" ({waiting} {(waiting > 1 ? "prisonniers" : "prisonnier")} en attente)" : string.Empty);
        }

        /// <summary>Fiche du poste de sécurité : cellules occupées, interrogatoire en cours.</summary>
        public static string FormatRoomStatus(CampaignState state, StoryRules story, TechnologyRules technology)
        {
            if (story?.Interrogation == null)
            {
                return string.Empty;
            }
            int count = state?.enemyPrisoners != null ? state.enemyPrisoners.Count : 0;
            string line = FormatProgressLine(state, story, technology);
            return $"Cellules occupées : {count} / {CountCells(state, story.Interrogation, technology)}\n"
                + (line.Length > 0 ? line : "Aucun prisonnier : assommez un ennemi (zat'nik'tel, grenade étourdissante), puis capturez-le.");
        }
    }
}
