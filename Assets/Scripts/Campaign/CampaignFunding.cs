using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages du budget (CampaignSettings.FundingRules), et accès aux fiches des salles pour l'entretien.</summary>
    public sealed class FundingRules
    {
        public FundingRules(long baseFunding, int startingConfidence, int victoryConfidence, int defeatConfidence, int deathConfidence,
            long soldierPay, int negativeReportsForDefeat, Func<RoomType, RoomData> roomData, int minFundingPercent = 0)
        {
            BaseFunding = baseFunding;
            StartingConfidence = startingConfidence;
            VictoryConfidence = victoryConfidence;
            DefeatConfidence = defeatConfidence;
            DeathConfidence = deathConfidence;
            SoldierPay = soldierPay;
            NegativeReportsForDefeat = negativeReportsForDefeat;
            RoomData = roomData;
            MinFundingPercent = Math.Clamp(minFundingPercent, 0, 100);
        }

        /// <summary>Financement mensuel à 100 % de confiance.</summary>
        public long BaseFunding { get; }
        public int StartingConfidence { get; }
        /// <summary>Changement de confiance pour une victoire, une défaite, un soldat mort (valeurs négatives pour une baisse).</summary>
        public int VictoryConfidence { get; }
        public int DefeatConfidence { get; }
        public int DeathConfidence { get; }
        /// <summary>
        /// Part du financement de base versée même si la confiance est plus basse (étape 57) : elle couvre à peu près l'entretien de la
        /// base, pour qu'un mois de défaites ne condamne pas la partie.
        /// </summary>
        public int MinFundingPercent { get; }
        /// <summary>Solde mensuel d'un soldat vivant.</summary>
        public long SoldierPay { get; }
        /// <summary>Nombre de bilans négatifs d'affilée qui mettent fin à la campagne.</summary>
        public int NegativeReportsForDefeat { get; }
        public Func<RoomType, RoomData> RoomData { get; }
        /// <summary>Traités avec nos alliés (étape 150 ; null : aucun).</summary>
        public TreatyRules Treaties { get; set; }
    }

    /// <summary>Entretien d'un type de salle dans un bilan : nombre de salles et coût total.</summary>
    [Serializable]
    public sealed class UpkeepLine
    {
        public RoomType roomType;
        public int count;
        public long cost;
    }

    /// <summary>Bilan mensuel, tel qu'il est sauvegardé (affiché au joueur, éventuellement au retour de mission).</summary>
    [Serializable]
    public sealed class FundingReport
    {
        /// <summary>Mois écoulé (année et mois de 1 à 12).</summary>
        public int year;
        public int month;
        public int victories;
        public int defeats;
        public int deaths;
        public int confidence;
        public long funding;
        /// <summary>Part du financement de base versée, si le minimum garanti a joué (étape 57 ; 0 : c'est la confiance).</summary>
        public int guaranteedPercent;
        /// <summary>Opération ennemie qui a réduit le financement (étape 67 ; vide : aucune), et part perdue en %.</summary>
        public string operation = string.Empty;
        public int operationLoss;
        /// <summary>Part du financement gagnée grâce à la directive du mois, en % (étape 98).</summary>
        public int directiveBonus;
        public List<UpkeepLine> upkeep = new List<UpkeepLine>();
        public int soldiers;
        public long pay;
        public long budgetBefore;
        public long budgetAfter;
        /// <summary>Bilans négatifs d'affilée, celui-ci compris (0 si le budget est positif).</summary>
        public int negativeReports;
        public bool campaignLost;
        /// <summary>Mondes alliés, et matériaux qu'ils ont envoyés ce mois-ci (étape 150).</summary>
        public int treaties;
        public int treatyNaquadah;
        public int treatyTrinium;
        /// <summary>Objectif du mois écoulé, s'il est manqué, puis le nouveau et sa prime (étape 157 ; vides : aucun).</summary>
        public string missedGoal = string.Empty;
        public string newGoal = string.Empty;
        public string newGoalReward = string.Empty;

        public long UpkeepTotal
        {
            get
            {
                long total = 0;
                foreach (UpkeepLine line in upkeep)
                {
                    total += line.cost;
                }
                return total;
            }
        }

        public long Balance => funding - UpkeepTotal - pay;
    }

    /// <summary>
    /// Budget de la campagne (validé le 2026-12-22), sans Unity (testé automatiquement) :
    /// - le 1er de chaque mois, bilan : financement = financement de base × confiance du gouvernement,
    ///   moins l'entretien des salles construites et la solde des soldats vivants
    ///   (la part versée ne descend jamais sous un minimum garanti, étape 57) ;
    /// - la confiance (0 à 100 %) monte avec les victoires, baisse avec les défaites et les soldats perdus ;
    /// - le budget peut devenir négatif (les constructions sont alors bloquées) ; plusieurs bilans négatifs
    ///   d'affilée (2 par défaut) mettent fin à la campagne.
    /// </summary>
    public static class CampaignFunding
    {
        /// <summary>Initialise le budget d'une nouvelle partie ou d'une sauvegarde d'avant l'étape 29 (premier bilan : le mois suivant).</summary>
        public static void EnsureFunding(CampaignState state, FundingRules rules)
        {
            if (state == null)
            {
                return;
            }
            state.pendingReports ??= new List<FundingReport>();
            if (state.fundingInitialized || rules == null)
            {
                return;
            }
            state.confidence = Math.Clamp(rules.StartingConfidence, 0, 100);
            state.lastFundedMonthIndex = GetMonthIndex(state.CurrentDate);
            state.fundingInitialized = true;
        }

        /// <summary>Numéro d'un mois (année × 12 + mois − 1), pour comparer deux dates au mois près.</summary>
        public static int GetMonthIndex(DateTime date)
        {
            return date.Year * 12 + date.Month - 1;
        }

        /// <summary>Date du prochain bilan : le 1er du mois qui suit le dernier mois financé.</summary>
        public static DateTime GetNextFundingDate(CampaignState state)
        {
            int next = state.lastFundedMonthIndex + 1;
            return new DateTime(next / 12, next % 12 + 1, 1);
        }

        /// <summary>
        /// Fait les bilans des mois écoulés (appelé quand le temps passe) : chaque bilan est appliqué au budget
        /// et ajouté à state.pendingReports pour être montré au joueur. Retourne le nombre de bilans faits.
        /// </summary>
        public static int ProcessMonths(CampaignState state, FundingRules rules)
        {
            if (state == null || rules == null || state.IsCampaignOver)
            {
                return 0;
            }
            EnsureFunding(state, rules);
            int current = GetMonthIndex(state.CurrentDate);
            int count = 0;
            while (state.lastFundedMonthIndex < current && !state.campaignLost)
            {
                int endedMonth = state.lastFundedMonthIndex;
                state.lastFundedMonthIndex++;
                state.pendingReports.Add(ApplyMonth(state, rules, endedMonth));
                count++;
            }
            return count;
        }

        /// <summary>Prochain bilan si rien ne changeait d'ici là (info-bulle du budget, étape 152). Ne change rien à la partie.</summary>
        public static FundingReport CreateForecast(CampaignState state, FundingRules rules)
        {
            return CreateReport(state, rules, GetMonthIndex(state.CurrentDate));
        }

        /// <summary>« Financement +400 000 $ », « Entretien des salles −60 000 $ », « Solde de 8 soldats −40 000 $ », puis le total.</summary>
        public static string FormatForecast(CampaignState state, FundingRules rules)
        {
            FundingReport report = CreateForecast(state, rules);
            string total = (report.Balance < 0 ? "−" : "+") + CampaignRules.FormatBudget(Math.Abs(report.Balance));
            return $"Prochain bilan : {CampaignRules.FormatDate(GetNextFundingDate(state))}\nFinancement : +{CampaignRules.FormatBudget(report.funding)} (confiance {state.confidence} %)\n"
                + $"Entretien des salles : −{CampaignRules.FormatBudget(report.UpkeepTotal)}\nSolde de {report.soldiers} soldat{(report.soldiers > 1 ? "s" : string.Empty)} : −{CampaignRules.FormatBudget(report.pay)}\n"
                + $"<b>Au total : <color={(report.Balance < 0 ? "#FF7F6E" : "#8CFF8C")}>{total}</color></b>";
        }

        /// <summary>Bilan d'un mois : financement, entretien, solde, puis budget négatif et fin de campagne.</summary>
        private static FundingReport ApplyMonth(CampaignState state, FundingRules rules, int monthIndex)
        {
            FundingReport report = CreateReport(state, rules, monthIndex);
            CampaignTreaties.ApplyMonth(state, report, rules.Treaties); // étape 150
            state.budget += report.Balance;
            report.budgetAfter = state.budget;
            state.negativeReports = state.budget < 0 ? state.negativeReports + 1 : 0;
            report.negativeReports = state.negativeReports;
            if (state.negativeReports >= Math.Max(1, rules.NegativeReportsForDefeat))
            {
                state.campaignLost = true;
                report.campaignLost = true;
            }

            state.periodVictories = 0;
            state.periodDefeats = 0;
            state.periodDeaths = 0;
            return report;
        }

        /// <summary>Ce que le mois rapporte et coûte, sans rien changer à la partie.</summary>
        private static FundingReport CreateReport(CampaignState state, FundingRules rules, int monthIndex)
        {
            var report = new FundingReport
            {
                year = monthIndex / 12,
                month = monthIndex % 12 + 1,
                victories = state.periodVictories,
                defeats = state.periodDefeats,
                deaths = state.periodDeaths,
                confidence = state.confidence,
                funding = rules.BaseFunding * Math.Max(rules.MinFundingPercent, Math.Clamp(state.confidence, 0, 100)) / 100,
                guaranteedPercent = state.confidence < rules.MinFundingPercent ? rules.MinFundingPercent : 0,
                soldiers = state.LivingSoldierCount,
                budgetBefore = state.budget
            };
            EnemyOperation effects = CampaignOperations.GetEffects(state); // étape 67
            if (effects.fundingLoss > 0)
            {
                report.operation = effects.name;
                report.operationLoss = effects.fundingLoss;
                report.funding = report.funding * Math.Max(0, 100 - effects.fundingLoss) / 100;
            }
            report.directiveBonus = CampaignDirectives.GetValue(state, DirectiveType.Funding); // étape 98
            report.funding = report.funding * (100 + report.directiveBonus) / 100;
            report.pay = report.soldiers * rules.SoldierPay;
            AddUpkeep(report, state.facility != null ? state.facility.rooms : null, rules.RoomData);
            return report;
        }

        /// <summary>Entretien des salles construites, regroupé par type (les salles en chantier ne coûtent rien).</summary>
        private static void AddUpkeep(FundingReport report, IReadOnlyList<BaseRoomRecord> rooms, Func<RoomType, RoomData> roomData)
        {
            if (rooms == null || roomData == null)
            {
                return;
            }
            foreach (BaseRoomRecord room in rooms)
            {
                RoomData data = room != null ? roomData(room.type) : null;
                if (data == null || data.Upkeep <= 0)
                {
                    continue;
                }
                UpkeepLine line = report.upkeep.Find(candidate => candidate.roomType == room.type);
                if (line == null)
                {
                    line = new UpkeepLine { roomType = room.type };
                    report.upkeep.Add(line);
                }
                line.count++;
                line.cost += data.Upkeep;
            }
        }

        /// <summary>Résultat d'une mission : compteurs de la période, et confiance si les règles sont connues.</summary>
        /// <param name="withdrawn">Escouade rentrée sans l'objectif (étape 40d) : la baisse de confiance est de moitié.</param>
        public static void RecordMission(CampaignState state, bool victory, int deaths, FundingRules rules, bool withdrawn = false)
        {
            if (state == null)
            {
                return;
            }
            if (victory)
            {
                state.periodVictories++;
            }
            else
            {
                state.periodDefeats++;
            }
            state.periodDeaths += Math.Max(0, deaths);
            if (rules == null)
            {
                return;
            }
            EnsureFunding(state, rules);
            int change = (victory ? rules.VictoryConfidence : withdrawn ? rules.DefeatConfidence / 2 : rules.DefeatConfidence) + Math.Max(0, deaths) * rules.DeathConfidence;
            state.confidence = Math.Clamp(state.confidence + change, 0, 100);
        }

        /// <summary>« Confiance du gouvernement : 60 % » et « Prochain financement : 1 février 2027 », sur deux lignes.</summary>
        public static string FormatFundingLine(CampaignState state)
        {
            return $"Confiance du gouvernement : {state.confidence} %\nProchain financement : {CampaignRules.FormatDate(GetNextFundingDate(state))}";
        }

        /// <summary>Titre du bilan : « BILAN MENSUEL — JANVIER 2027 ».</summary>
        public static string FormatReportTitle(FundingReport report)
        {
            string date = CampaignRules.FormatDate(new DateTime(report.year, report.month, 1));
            // « 1 janvier 2027 » → « JANVIER 2027 »
            int space = date.IndexOf(' ');
            return "BILAN MENSUEL — " + (space >= 0 ? date.Substring(space + 1) : date).ToUpperInvariant();
        }

        /// <summary>Détail du bilan, une ligne par poste (texte riche : couleurs pour le solde et les alertes).</summary>
        public static string FormatReport(FundingReport report, Func<RoomType, string> roomName, int negativeReportsForDefeat)
        {
            var builder = new StringBuilder();
            builder.Append("Missions : ").Append(Plural(report.victories, "victoire", "victoires")).Append(", ")
                .Append(Plural(report.defeats, "défaite", "défaites")).Append(", ")
                .Append(Plural(report.deaths, "soldat perdu", "soldats perdus")).Append('\n');
            builder.Append($"Confiance du gouvernement : {report.confidence} %\n\n");
            string share = report.guaranteedPercent > 0 ? $"minimum garanti : {report.guaranteedPercent} %" : $"{report.confidence} %";
            builder.Append($"Financement ({share} du financement de base) : +{CampaignRules.FormatBudget(report.funding)}\n");
            if (report.operationLoss > 0)
            {
                builder.Append($"    <color=#FF7F6E>dont −{report.operationLoss} % : opération ennemie « {report.operation} »</color>\n");
            }
            if (report.directiveBonus > 0)
            {
                builder.Append($"    <color=#8CFF8C>dont +{report.directiveBonus} % : directive du mois</color>\n");
            }
            builder.Append($"Entretien des salles : −{CampaignRules.FormatBudget(report.UpkeepTotal)}\n");
            if (report.upkeep.Count > 0)
            {
                builder.Append("<color=#B8B8B8>").Append(FormatUpkeep(report, roomName)).Append("</color>\n");
            }
            builder.Append($"Solde des soldats ({report.soldiers}) : −{CampaignRules.FormatBudget(report.pay)}\n\n");
            long balance = report.Balance;
            string color = balance >= 0 ? "#8CFF8C" : "#FF7F6E";
            builder.Append($"<color={color}>Bilan du mois : {(balance >= 0 ? "+" : "−")}{CampaignRules.FormatBudget(Math.Abs(balance))}</color>\n");
            builder.Append($"Budget : {CampaignRules.FormatBudget(report.budgetBefore)} → {CampaignRules.FormatBudget(report.budgetAfter)}");

            string allies = CampaignTreaties.FormatMonth(report); // étape 150
            if (allies.Length > 0)
            {
                builder.Append("\n<color=#8CFF8C>").Append(allies).Append("</color>");
            }

            string goal = CampaignGoals.FormatMonth(report); // étape 157
            if (goal.Length > 0)
            {
                builder.Append("\n\n").Append(goal);
            }

            if (report.campaignLost)
            {
                builder.Append("\n\n<color=#FF7F6E>Le gouvernement met fin au programme : la campagne est perdue.</color>");
            }
            else if (report.negativeReports > 0)
            {
                int left = Math.Max(1, negativeReportsForDefeat) - report.negativeReports;
                builder.Append("\n\n<color=#FF7F6E>Budget négatif : les constructions sont bloquées. ");
                builder.Append(left <= 1
                    ? "Un nouveau bilan négatif mettra fin à la campagne.</color>"
                    : $"Encore {left} bilans négatifs d'affilée et la campagne sera perdue.</color>");
            }
            return builder.ToString();
        }

        /// <summary>« Caserne 10 000 $, Laboratoire ×2 40 000 $ » : à la suite, pour qu'une grande base tienne dans la fenêtre (étape 157).</summary>
        private static string FormatUpkeep(FundingReport report, Func<RoomType, string> roomName)
        {
            var rooms = new List<string>(report.upkeep.Count);
            foreach (UpkeepLine line in report.upkeep)
            {
                string name = roomName != null ? roomName(line.roomType) : line.roomType.ToString();
                string count = line.count > 1 ? $" ×{line.count}" : string.Empty;
                rooms.Add($"{name}{count} {CampaignRules.FormatBudget(line.cost)}".Replace(' ', '\u00A0')); // une salle n'est jamais coupée en deux lignes
            }
            return string.Join(", ", rooms);
        }

        private static string Plural(int count, string one, string many)
        {
            return $"{count} {(count > 1 ? many : one)}";
        }
    }
}
