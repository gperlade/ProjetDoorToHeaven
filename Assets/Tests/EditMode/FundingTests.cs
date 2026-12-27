using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests du budget (étape 29) : confiance du gouvernement, bilan mensuel (financement, entretien, solde),
    /// missions, budget négatif et fin de campagne, bilan pendant une mission, anciennes sauvegardes, textes.
    /// Base de départ : entretien 145 000 $ par mois (super-ordinateur de l'étape 35 compris) ; 6 soldats à 5 000 $ ; financement de base 600 000 $, confiance 60 %.
    /// </summary>
    public sealed class FundingTests
    {
        private readonly List<Object> created = new List<Object>();
        private Dictionary<RoomType, RoomData> catalog;

        [SetUp]
        public void CreateCatalog()
        {
            catalog = new Dictionary<RoomType, RoomData>
            {
                [RoomType.Barracks] = Room(RoomType.Barracks, -2, 10000),
                [RoomType.Armory] = Room(RoomType.Armory, -2, 10000),
                [RoomType.Infirmary] = Room(RoomType.Infirmary, -2, 15000),
                [RoomType.Generator] = Room(RoomType.Generator, 14, 20000),
                [RoomType.GateRoom] = Room(RoomType.GateRoom, -4, 50000),
                [RoomType.CommandCenter] = Room(RoomType.CommandCenter, -1, 25000),
                [RoomType.Supercomputer] = Room(RoomType.Supercomputer, -2, 15000)
            };
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }
            created.Clear();
        }

        private RoomData Room(RoomType type, int energy, long upkeep)
        {
            var data = ScriptableObject.CreateInstance<RoomData>();
            data.Configure(type, type.ToString(), "Rôle.", 0, string.Empty, energy, Color.gray, null);
            data.SetUpkeep(upkeep);
            created.Add(data);
            return data;
        }

        private FundingRules Rules(long baseFunding = 600000, int minFunding = 0) =>
            new FundingRules(baseFunding, 60, 5, -10, -3, 5000, 2, type => catalog[type], minFunding);

        private static CampaignState NewState(long budget, FundingRules rules)
        {
            var soldiers = new List<(string, string)>();
            for (int i = 0; i < 6; i++)
            {
                soldiers.Add(("Soldat " + i, "Class_Soldat"));
            }
            CampaignState state = CampaignRules.CreateNew(budget, 2027, 1, 1, soldiers);
            CampaignFunding.EnsureFunding(state, rules);
            return state;
        }

        private static void AdvanceDays(CampaignState state, int days, FundingRules rules)
        {
            CampaignRules.AdvanceHours(state, days * 24, null, rules);
        }

        [Test]
        public void NewCampaign_ConfidenceAndNextFundingDate()
        {
            CampaignState state = NewState(1000000, Rules());
            Assert.AreEqual(60, state.confidence);
            Assert.AreEqual("Confiance du gouvernement : 60 %\nProchain financement : 1 février 2027", CampaignFunding.FormatFundingLine(state));

            AdvanceDays(state, 30, Rules());
            Assert.AreEqual(0, state.pendingReports.Count, "31 janvier : pas encore de bilan.");
            Assert.AreEqual(1000000, state.budget);
        }

        [Test]
        public void MonthlyReport_FundingMinusUpkeepAndPay()
        {
            FundingRules rules = Rules();
            CampaignState state = NewState(1000000, rules);
            AdvanceDays(state, 31, rules);

            Assert.AreEqual(1, state.pendingReports.Count, "1er février : bilan de janvier.");
            FundingReport report = state.pendingReports[0];
            Assert.AreEqual(2027, report.year);
            Assert.AreEqual(1, report.month);
            Assert.AreEqual(360000, report.funding, "60 % de 600 000 $.");
            Assert.AreEqual(145000, report.UpkeepTotal);
            Assert.AreEqual(30000, report.pay, "6 soldats à 5 000 $.");
            Assert.AreEqual(185000, report.Balance);
            Assert.AreEqual(1185000, state.budget);
            Assert.AreEqual("1 mars 2027", CampaignRules.FormatDate(CampaignFunding.GetNextFundingDate(state)));

            AdvanceDays(state, 28, rules);
            Assert.AreEqual(2, state.pendingReports.Count, "1er mars : bilan de février.");
            Assert.AreEqual(2, state.pendingReports[1].month);
        }

        [Test]
        public void Missions_ChangeConfidenceAndAreCountedInTheReport()
        {
            FundingRules rules = Rules();
            CampaignState state = NewState(1000000, rules);

            CampaignFunding.RecordMission(state, true, 0, rules);
            Assert.AreEqual(65, state.confidence);
            CampaignFunding.RecordMission(state, false, 2, rules);
            Assert.AreEqual(49, state.confidence, "Défaite −10, deux morts −6.");

            AdvanceDays(state, 31, rules);
            FundingReport report = state.pendingReports[0];
            Assert.AreEqual(1, report.victories);
            Assert.AreEqual(1, report.defeats);
            Assert.AreEqual(2, report.deaths);
            Assert.AreEqual(294000, report.funding, "49 % de 600 000 $.");
            Assert.AreEqual(0, state.periodVictories, "Compteurs remis à zéro après le bilan.");

            for (int i = 0; i < 30; i++)
            {
                CampaignFunding.RecordMission(state, true, 0, rules);
            }
            Assert.AreEqual(100, state.confidence, "La confiance ne dépasse pas 100 %.");
        }

        /// <summary>Étape 57 : après un mois de défaites, le gouvernement verse quand même un minimum.</summary>
        [Test]
        public void LowConfidence_StillGivesTheGuaranteedFunding()
        {
            FundingRules rules = Rules(minFunding: 40);
            CampaignState state = NewState(1000000, rules);
            state.confidence = 12;
            AdvanceDays(state, 31, rules);

            FundingReport report = state.pendingReports[0];
            Assert.AreEqual(240000, report.funding, "40 % de 600 000 $.");
            Assert.AreEqual(12, state.confidence, "Le minimum ne remonte pas la confiance.");
            StringAssert.Contains("Confiance du gouvernement : 12 %", CampaignFunding.FormatReport(report, null, 2));
            StringAssert.Contains("Financement (minimum garanti : 40 % du financement de base)", CampaignFunding.FormatReport(report, null, 2));

            state.confidence = 40;
            AdvanceDays(state, 28, rules);
            Assert.AreEqual(240000, state.pendingReports[1].funding);
            StringAssert.Contains("Financement (40 % du financement de base)", CampaignFunding.FormatReport(state.pendingReports[1], null, 2));

            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.AreEqual(40, settings.FundingRules.MinFundingPercent);
        }

        [Test]
        public void NegativeBudget_BlocksConstructionThenLosesTheCampaign()
        {
            FundingRules rules = Rules(0); // aucun financement : seulement des dépenses
            CampaignState state = NewState(100000, rules);

            AdvanceDays(state, 31, rules);
            Assert.AreEqual(-75000, state.budget);
            Assert.AreEqual(1, state.negativeReports);
            Assert.IsFalse(state.campaignLost);
            var prices = new ConstructionPrices(50000, 48, 25000, 24, 50, 6);
            Assert.AreEqual(ConstructionCheck.NotEnoughMoney, CampaignConstruction.CheckDig(state, prices, 0, 0, 1), "Budget négatif : rien ne se construit.");

            AdvanceDays(state, 28, rules);
            Assert.IsTrue(state.campaignLost, "Deuxième bilan négatif d'affilée.");
            Assert.IsTrue(state.pendingReports[1].campaignLost);

            AdvanceDays(state, 31, rules);
            Assert.AreEqual(2, state.pendingReports.Count, "Plus de bilan après la fin de la campagne.");
        }

        [Test]
        public void NegativeBudget_PositiveReportResetsTheCount()
        {
            FundingRules rules = Rules();
            CampaignState state = NewState(0, rules);
            state.budget = -300000; // une nouvelle partie ne peut pas commencer en négatif
            AdvanceDays(state, 31, rules);
            Assert.AreEqual(-115000, state.budget);
            Assert.AreEqual(1, state.negativeReports);

            AdvanceDays(state, 28, rules);
            Assert.AreEqual(70000, state.budget);
            Assert.AreEqual(0, state.negativeReports, "Un bilan positif remet le compte à zéro.");
            Assert.IsFalse(state.campaignLost);
        }

        [Test]
        public void Mission_ReportFallsDuringMissionAndWaits()
        {
            FundingRules rules = Rules();
            CampaignState state = NewState(1000000, rules);
            AdvanceDays(state, 30, rules); // 31 janvier

            var report = new MissionReport { victory = true, turns = 4 };
            report.sentSoldierIds.Add(1);
            CampaignRules.ApplyMissionResult(state, report, 1, rules);

            Assert.AreEqual(1, state.pendingReports.Count, "Le bilan attend le retour à la base.");
            Assert.AreEqual(1, state.pendingReports[0].victories, "La mission compte dans le mois où elle a commencé.");
            Assert.AreEqual(65, state.pendingReports[0].confidence);
            Assert.IsTrue(BaseClock.IsBlocked(state), "Le temps de la base attend que le bilan soit lu.");

            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(1, copy.pendingReports.Count, "Le bilan non lu est sauvegardé.");
            Assert.AreEqual(145000, copy.pendingReports[0].UpkeepTotal);
        }

        [Test]
        public void OldSave_StartsFundingWithoutPastReports()
        {
            CampaignState old = JsonUtility.FromJson<CampaignState>(
                "{\"version\":1,\"startYear\":2027,\"startMonth\":1,\"startDay\":1,\"day\":75,\"budget\":500000}");
            Assert.IsFalse(old.fundingInitialized);

            CampaignFunding.EnsureFunding(old, Rules());
            Assert.AreEqual(60, old.confidence);
            Assert.AreEqual("1 avril 2027", CampaignRules.FormatDate(CampaignFunding.GetNextFundingDate(old)), "Partie au 17 mars.");
            Assert.AreEqual(0, CampaignFunding.ProcessMonths(old, Rules()), "Pas de bilans rétroactifs.");
        }

        [Test]
        public void Forecast_AnnouncesTheNextReport_AndChangesNothing()
        {
            FundingRules rules = Rules();
            CampaignState state = NewState(1000000, rules);
            state.periodVictories = 2;
            FundingReport forecast = CampaignFunding.CreateForecast(state, rules);
            Assert.AreEqual(1000000, state.budget);
            Assert.AreEqual(2, state.periodVictories);
            Assert.IsEmpty(state.pendingReports);
            StringAssert.Contains("Prochain bilan : 1 février 2027", CampaignFunding.FormatForecast(state, rules));

            AdvanceDays(state, 31, rules);
            FundingReport report = state.pendingReports[0];
            Assert.AreEqual(report.Balance, forecast.Balance);
            Assert.AreEqual(report.funding, forecast.funding);
            Assert.AreEqual(report.pay, forecast.pay);
        }

        [Test]
        public void Texts_ReportAndCampaignLost()
        {
            FundingRules rules = Rules();
            CampaignState state = NewState(1000000, rules);
            AdvanceDays(state, 31, rules);
            FundingReport report = state.pendingReports[0];

            Assert.AreEqual("BILAN MENSUEL — JANVIER 2027", CampaignFunding.FormatReportTitle(report));
            string text = CampaignFunding.FormatReport(report, type => type.ToString(), 2);
            StringAssert.Contains("Missions : 0 victoire, 0 défaite, 0 soldat perdu", text);
            StringAssert.Contains("Financement (60 % du financement de base) : +360 000 $", text);
            StringAssert.Contains("GateRoom\u00A050\u00A0000\u00A0$", text);
            StringAssert.Contains("Solde des soldats (6) : −30 000 $", text);
            StringAssert.Contains("Bilan du mois : +185 000 $", text);
            StringAssert.Contains("Budget : 1 000 000 $ → 1 185 000 $", text);

            report.negativeReports = 1;
            StringAssert.Contains("Un nouveau bilan négatif mettra fin à la campagne.", CampaignFunding.FormatReport(report, null, 2));
            report.campaignLost = true;
            StringAssert.Contains("la campagne est perdue", CampaignFunding.FormatReport(report, null, 2));
            StringAssert.Contains("2 bilans mensuels d'affilée", FundingReportHud.FormatCampaignLost(state, 2));

            StringAssert.Contains("Entretien : 10 000 $ par mois",
                BaseRules.FormatRoomDetails(catalog[RoomType.Barracks], new BaseRoomRecord(RoomType.Barracks, 0, 2, 1)));
        }
    }
}
