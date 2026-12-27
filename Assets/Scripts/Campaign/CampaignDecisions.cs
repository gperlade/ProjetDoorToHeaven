using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages des décisions (étape 65), créés par CampaignSettings.StoryRules.</summary>
    public sealed class DecisionRules
    {
        public IReadOnlyList<CampaignDecisionData> Decisions = Array.Empty<CampaignDecisionData>();
        /// <summary>La première arrive entre ces deux jours de campagne.</summary>
        public int FirstDayMin = 8;
        public int FirstDayMax = 12;
        /// <summary>Jours entre deux décisions.</summary>
        public int DelayMin = 12;
        public int DelayMax = 20;
        /// <summary>Points de vie perdus par un blessé.</summary>
        public int WoundHealth = 3;
        public MedicalRules Medical;
        public ProgressionRules Progression;
        public DiscoveryRules Discovery;
        public RecruitmentRules Recruitment;

        public CampaignDecisionData Find(string id)
        {
            foreach (CampaignDecisionData decision in Decisions)
            {
                if (decision != null && decision.name == id)
                {
                    return decision;
                }
            }
            return null;
        }
    }

    /// <summary>Décisions dans la sauvegarde : temps avant la prochaine, et celles déjà vues.</summary>
    [Serializable]
    public sealed class DecisionState
    {
        /// <summary>Heures avant la prochaine (0 : pas encore tirée).</summary>
        public int hoursLeft;
        public List<string> seen = new List<string>();
    }

    /// <summary>
    /// Décisions du commandant (étape 65), logique pure et testable. De temps en temps, une situation se présente à la base : des réfugiés
    /// devant la porte, un déserteur jaffa, un Goa'uld qui propose une trêve. Le temps s'arrête, le joueur choisit, et il assume.
    /// Chaque décision n'arrive qu'une fois, tant qu'il en reste d'autres.
    /// </summary>
    public static class CampaignDecisions
    {
        private static readonly Random SharedRandom = new Random();

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Decision || news.type == StoryNewsType.DecisionResult;

        /// <summary>Décision qui attend une réponse en tête des nouvelles ; null sinon (ou si son fichier n'existe plus).</summary>
        public static CampaignDecisionData GetPending(CampaignState state, StoryRules story)
        {
            StoryNews news = state?.storyNews != null && state.storyNews.Count > 0 ? state.storyNews[0] : null;
            CampaignDecisionData decision = news != null && news.type == StoryNewsType.Decision ? story?.Decisions?.Find(news.detail) : null;
            return decision != null && decision.Options.Length > 0 ? decision : null;
        }

        // ------------------------------------------------------------------
        // Le temps passe
        // ------------------------------------------------------------------

        public static void Progress(CampaignState state, int hours, StoryRules story, Random random = null)
        {
            DecisionRules rules = story?.Decisions;
            if (state == null || rules == null || hours <= 0 || state.IsCampaignOver || !state.storyInitialized || rules.Decisions.Count == 0)
            {
                return;
            }
            random ??= SharedRandom;
            state.decisions ??= new DecisionState();
            if (state.decisions.hoursLeft <= 0)
            {
                // Première fois. Une partie commencée avant l'étape 65 en reçoit une dans les jours qui viennent.
                int first = random.Next(rules.FirstDayMin, Math.Max(rules.FirstDayMin, rules.FirstDayMax) + 1) - state.day;
                state.decisions.hoursLeft = (first > 0 ? first : random.Next(2, 6)) * BaseConstruction.HoursPerDay;
                return;
            }
            state.decisions.hoursLeft -= hours;
            if (state.decisions.hoursLeft > 0)
            {
                return;
            }
            CampaignDecisionData decision = CampaignBaseAttack.IsUnderAttack(state) || CampaignBaseAttack.IsExpected(state) || IsWaiting(state)
                ? null : Draw(state, rules, random);
            if (decision == null)
            {
                state.decisions.hoursLeft = BaseConstruction.HoursPerDay; // la base a d'autres soucis : on en reparle demain
                return;
            }
            state.decisions.seen.Add(decision.name);
            state.decisions.hoursLeft = random.Next(rules.DelayMin, Math.Max(rules.DelayMin, rules.DelayMax) + 1) * BaseConstruction.HoursPerDay;
            state.storyNews ??= new List<StoryNews>();
            SoldierRecord subject = DecisionSubjects.Find(state, decision.Subject, random); // étape 161
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = decision.name, soldierId = subject != null ? subject.id : 0 });
        }

        private static bool IsWaiting(CampaignState state)
        {
            return state.storyNews != null && state.storyNews.Exists(news => news.type == StoryNewsType.Decision);
        }

        private static CampaignDecisionData Draw(CampaignState state, DecisionRules rules, Random random)
        {
            List<CampaignDecisionData> possible = Collect(state, rules, random);
            if (possible.Count == 0 && state.decisions.seen.Count > 0)
            {
                // Toutes vues : on recommence, sans reprendre tout de suite la dernière.
                state.decisions.seen.RemoveRange(0, state.decisions.seen.Count - 1);
                possible = Collect(state, rules, random);
            }
            List<CampaignDecisionData> first = possible.FindAll(decision => decision.AllianceLevel > 0); // étape 162 : un allié n'attend pas son tour
            possible = first.Count > 0 ? first : possible;
            return possible.Count > 0 ? possible[random.Next(possible.Count)] : null;
        }

        private static List<CampaignDecisionData> Collect(CampaignState state, DecisionRules rules, Random random)
        {
            var possible = new List<CampaignDecisionData>();
            foreach (CampaignDecisionData decision in rules.Decisions)
            {
                if (decision != null && decision.Options.Length > 0 && state.day >= decision.MinDay && !state.decisions.seen.Contains(decision.name)
                    && (decision.AllianceLevel <= 0 || CampaignAlliances.GetLevel(state, decision.Ally) >= decision.AllianceLevel)
                    && (decision.Subject == DecisionSubject.None || DecisionSubjects.Find(state, decision.Subject, random) != null)
                    && Array.TrueForAll(decision.Options, option => HasWeapons(state, option))) // étape 170 : on ne nous demande que ce que nous avons
                {
                    possible.Add(decision);
                }
            }
            return possible;
        }

        // ------------------------------------------------------------------
        // Le choix
        // ------------------------------------------------------------------

        public static bool CanAfford(CampaignState state, DecisionOption option)
        {
            return state != null && option != null && (option.costBudget == 0 || state.budget >= option.costBudget)
                && state.naquadah >= option.costNaquadah && state.trinium >= option.costTrinium && HasWeapons(state, option);
        }

        /// <summary>Les armes demandées sont en réserve à l'armurerie ; celles que portent les soldats ne comptent pas (étape 170).</summary>
        private static bool HasWeapons(CampaignState state, DecisionOption option)
        {
            return option.costWeapon == null || CampaignArmory.GetStock(state, ArmoryCatalog.GetId(option.costWeapon)) >= option.costWeaponCount;
        }

        /// <summary>
        /// Applique le choix du joueur à la décision en attente. Elle est remplacée, dans les nouvelles, par ce qui est arrivé.
        /// Retourne false si le choix est impossible.
        /// </summary>
        public static bool Choose(CampaignState state, int index, StoryRules story, Random random = null)
        {
            CampaignDecisionData decision = GetPending(state, story);
            if (decision == null || index < 0 || index >= decision.Options.Length || !CanAfford(state, decision.Options[index]))
            {
                return false;
            }
            random ??= SharedRandom;
            DecisionOption option = decision.Options[index];
            state.budget -= option.costBudget;
            state.naquadah -= option.costNaquadah;
            state.trinium -= option.costTrinium;
            if (option.costWeapon != null && option.costWeaponCount > 0)
            {
                CampaignArmory.AddStock(state, ArmoryCatalog.GetId(option.costWeapon), -option.costWeaponCount);
            }
            bool failed = option.riskPercent > 0 && random.Next(100) < option.riskPercent;
            SoldierRecord subject = state.FindSoldier(state.storyNews[0].soldierId);
            string text = DecisionSubjects.Fill(failed ? option.failureText : option.successText, subject, story.Decisions.Progression); // avant une promotion
            string changes = Apply(state, failed ? option.failure : option.success, story, story.Decisions, random, subject);
            state.storyNews[0] = new StoryNews
            {
                type = StoryNewsType.DecisionResult,
                detail = decision.Title + "\n" + text + (changes.Length > 0 ? (text.Length > 0 ? "\n\n" : string.Empty) + changes : string.Empty)
            };
            return true;
        }

        /// <summary>Applique les effets (aussi la récompense d'une piste, étape 74) ; retourne ce qui a changé, une ligne par effet.</summary>
        internal static string Apply(CampaignState state, DecisionEffects effects, StoryRules story, DecisionRules rules, Random random,
            SoldierRecord subject = null)
        {
            var lines = new List<string>();
            state.budget += effects.budget;
            state.confidence = Math.Clamp(state.confidence + effects.confidence, 0, 100);
            state.naquadah = Math.Max(0, state.naquadah + effects.naquadah);
            state.trinium = Math.Max(0, state.trinium + effects.trinium);
            state.studyPoints += Math.Max(0, effects.labDays) * BaseConstruction.HoursPerDay * CampaignResearch.PointsPerHour; // étape 170
            CampaignStory.ReduceInvasion(state, story, -effects.invasion);
            CampaignStory.AdvanceInvasion(state, story, effects.invasion);
            string sums = FormatSums(effects);
            if (sums.Length > 0)
            {
                lines.Add(sums);
            }
            if (effects.weapon != null && effects.weaponCount > 0)
            {
                CampaignArmory.AddStock(state, ArmoryCatalog.GetId(effects.weapon), effects.weaponCount);
                lines.Add($"Armurerie : {effects.weapon.DisplayName} × {effects.weaponCount}");
            }
            for (int i = 0; i < effects.volunteers && rules.Recruitment != null; i++)
            {
                RecruitCandidate volunteer = CampaignRecruitment.DrawCandidate(state, rules.Recruitment, random, effects.volunteerClassId);
                CampaignRecruitment.Hire(state, volunteer, rules.Recruitment, 0);
                lines.Add($"{volunteer.name} rejoint la base.");
            }
            for (int i = 0; i < effects.addresses && rules.Discovery != null; i++)
            {
                DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, rules.Discovery, random);
                state.discoveredAddresses.Add(address);
                lines.Add($"Nouvelle adresse : {address.designation} (fenêtre de la porte)");
            }
            ApplyWounds(state, effects.wounded, rules, random, lines);
            DecisionSubjects.Apply(state, subject, effects, rules, random, lines); // étape 161
            if (effects.experience > 0 && rules.Progression != null)
            {
                lines.Add($"Expérience : +{effects.experience} pour chaque soldat disponible");
                foreach (SoldierRecord soldier in state.soldiers)
                {
                    if (soldier.IsAvailable && CampaignProgression.GrantExperience(soldier, effects.experience, rules.Progression) > 0)
                    {
                        lines.Add($"<color=#8CFF8C>Promotion : {CampaignProgression.FormatRankedName(soldier, rules.Progression)}</color>");
                    }
                }
                SoldierNicknames.GiveEarned(state, random);
            }
            string allies = story?.Alliances != null ? FormatAlliances(effects) : string.Empty; // étape 83
            if (allies.Length > 0)
            {
                lines.Add("Alliances : " + allies);
                CampaignAlliances.AddPoints(state, AllyFaction.Tokra, effects.tokra, story, random);
                CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, effects.freeJaffa, story, random);
                CampaignAlliances.AddPoints(state, AllyFaction.Asgard, effects.asgard, story, random);
            }
            return string.Join("\n", lines);
        }

        private static void ApplyWounds(CampaignState state, int count, DecisionRules rules, Random random, List<string> lines)
        {
            List<SoldierRecord> available = state.soldiers.FindAll(soldier => soldier.IsAvailable);
            for (int i = 0; i < count && available.Count > 0; i++)
            {
                SoldierRecord wounded = available[random.Next(available.Count)];
                available.Remove(wounded);
                CampaignMedical.ApplyWound(wounded, rules.WoundHealth, rules.Medical, CampaignMedical.GetHealingSpeed(state));
                lines.Add($"<color=#FF7F6E>{wounded.FullName} : blessure à soigner</color>");
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static string FormatNewsTitle(StoryNews news, StoryRules story)
        {
            string title = news.type == StoryNewsType.DecisionResult ? news.detail.Split('\n')[0] : story?.Decisions?.Find(news.detail)?.Title;
            return (title ?? "Décision").ToUpperInvariant();
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            if (news.type == StoryNewsType.DecisionResult)
            {
                int end = news.detail.IndexOf('\n');
                return end < 0 ? string.Empty : news.detail.Substring(end + 1);
            }
            CampaignDecisionData decision = story?.Decisions?.Find(news.detail);
            if (decision == null)
            {
                return "La situation s'est réglée sans nous.";
            }
            SoldierRecord subject = state?.FindSoldier(news.soldierId);
            string name = DecisionSubjects.Fill(DecisionSubjects.Placeholder, subject, story.Decisions.Progression);
            var text = new StringBuilder(DecisionSubjects.Fill(decision.Text, subject, story.Decisions.Progression));
            foreach (DecisionOption option in decision.Options)
            {
                text.Append("\n\n").Append(FormatOption(state, option, name));
            }
            return text.ToString();
        }

        /// <summary>« ACCUEILLIR — coût : 50 000 $. Confiance +6, 1 volontaire. », avec les chances s'il y a un risque.</summary>
        public static string FormatOption(CampaignState state, DecisionOption option, string soldierName = "")
        {
            var text = new StringBuilder($"<b><color=#FFD060>{option.label}</color></b> — ");
            string cost = option.costBudget > 0 ? CampaignMaterials.FormatPrice(option.costBudget, option.costNaquadah, option.costTrinium)
                : CampaignMaterials.Format(option.costNaquadah, option.costTrinium);
            if (option.costWeapon != null && option.costWeaponCount > 0)
            {
                cost += (cost.Length > 0 ? ", " : string.Empty) + $"{option.costWeapon.DisplayName} × {option.costWeaponCount}";
            }
            if (cost.Length > 0)
            {
                text.Append("coût : ").Append(cost).Append(CanAfford(state, option) ? ". " : " (moyens insuffisants). ");
            }
            string success = Capitalize(FormatEffects(option.success, soldierName));
            if (option.riskPercent <= 0)
            {
                text.Append(success).Append('.');
            }
            else
            {
                text.Append($"{100 - option.riskPercent} % : {FormatEffects(option.success, soldierName)} ; {option.riskPercent} % : {FormatEffects(option.failure, soldierName)}.");
            }
            return text.ToString();
        }

        /// <summary>« confiance +6, 1 volontaire » ; « rien ne change » sans effet.</summary>
        internal static string FormatEffects(DecisionEffects effects, string soldierName = "")
        {
            var parts = new List<string>();
            string sums = FormatSums(effects);
            if (sums.Length > 0)
            {
                parts.Add(char.ToLowerInvariant(sums[0]) + sums.Substring(1));
            }
            if (effects.weapon != null && effects.weaponCount > 0)
            {
                parts.Add($"{effects.weapon.DisplayName} × {effects.weaponCount}");
            }
            AddCount(parts, effects.volunteers, "volontaire", "volontaires");
            AddCount(parts, effects.addresses, "nouvelle adresse", "nouvelles adresses");
            AddCount(parts, effects.wounded, "blessé", "blessés");
            if (effects.experience > 0)
            {
                parts.Add($"+{effects.experience} XP pour chaque soldat disponible");
            }
            DecisionSubjects.AddParts(parts, effects, soldierName); // étape 161
            string allies = FormatAlliances(effects);
            if (allies.Length > 0)
            {
                parts.Add(allies);
            }
            return parts.Count > 0 ? string.Join(", ", parts) : "rien ne change";
        }

        private static void AddCount(List<string> parts, int count, string singular, string plural)
        {
            if (count > 0)
            {
                parts.Add($"{count} {(count > 1 ? plural : singular)}");
            }
        }

        /// <summary>« Tok'ra +3, Asgard −1 » (étape 83) ; vide si aucune alliance ne change.</summary>
        private static string FormatAlliances(DecisionEffects effects)
        {
            var parts = new List<string>();
            foreach ((AllyFaction faction, int amount) in new[]
                { (AllyFaction.Tokra, effects.tokra), (AllyFaction.FreeJaffa, effects.freeJaffa), (AllyFaction.Asgard, effects.asgard) })
            {
                if (amount != 0)
                {
                    parts.Add(CampaignAlliances.FormatChange(faction, amount));
                }
            }
            return string.Join(", ", parts);
        }

        /// <summary>Argent, confiance, matériaux et invasion : « Confiance +6, naquadah −4 ».</summary>
        private static string FormatSums(DecisionEffects effects)
        {
            var parts = new List<string>();
            if (effects.budget != 0)
            {
                parts.Add($"budget {(effects.budget > 0 ? "+" : "−")}{CampaignRules.FormatBudget(Math.Abs((long)effects.budget))}");
            }
            AddSigned(parts, "confiance", effects.confidence, string.Empty);
            AddSigned(parts, "naquadah", effects.naquadah, string.Empty);
            AddSigned(parts, "trinium", effects.trinium, string.Empty);
            AddSigned(parts, "travail de laboratoire", effects.labDays, " j");
            AddSigned(parts, "préparatifs de l'invasion", effects.invasion, Math.Abs(effects.invasion) > 1 ? " crans" : " cran");
            return Capitalize(string.Join(", ", parts));
        }

        private static void AddSigned(List<string> parts, string name, int value, string unit)
        {
            if (value != 0)
            {
                parts.Add($"{name} {(value > 0 ? "+" : "−")}{Math.Abs(value)}{unit}");
            }
        }

        private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
