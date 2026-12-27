using System;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Le Prométhée (étape 164) : trois étapes à l'atelier, et ce que chacune change.</summary>
    public sealed class PrometheusTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
        private static StoryRules Story => Settings.StoryRules;
        private static TechnologyRules Technology => Settings.TechnologyRules;

        private static CampaignState NewState(int stage = 0, bool engine = false)
        {
            var state = new CampaignState
            {
                startYear = 2027, startMonth = 1, startDay = 1, budget = 1000000, confidence = 50, storyInitialized = true, naquadah = 100, trinium = 100
            };
            state.prometheus = new PrometheusState { stage = stage, engine = engine };
            CampaignResearch.CompleteAll(state, Technology.Projects, Technology);
            return state;
        }

        private static WorkshopRecipe Recipe(int stage) => Technology.Recipes.Single(recipe => recipe.ShipStage == stage);

        [Test]
        public void TheWorkshop_ShowsOneStageAtATime()
        {
            CampaignState state = NewState();
            Assert.AreEqual("Prométhée : la coque", Technology.Recipes.Single(recipe => recipe.IsShipStage && CampaignWorkshop.IsListed(state, recipe, Technology)).DisplayName);
            Assert.AreEqual(ProductionCheck.MissingStage, CampaignPrometheus.Check(state, CampaignPrometheus.Weapons, Technology));
            Assert.AreEqual(ProductionCheck.Ok, CampaignPrometheus.Check(state, CampaignPrometheus.Hull, Technology));

            state.production = new List<ProductionOrder> { new ProductionOrder { recipeId = Recipe(CampaignPrometheus.Hull).Id } };
            Assert.AreEqual(ProductionCheck.AlreadyOwned, CampaignPrometheus.Check(state, CampaignPrometheus.Hull, Technology), "déjà commandée");
            state.production.Clear();

            CampaignPrometheus.Build(state, CampaignPrometheus.Hull, Story.Prometheus);
            Assert.AreEqual(50 + Story.Prometheus.StageConfidence, state.confidence);
            Assert.AreEqual(StoryNewsType.Prometheus, state.storyNews.Single().type);
            StringAssert.Contains("Abordez un ha'tak", CampaignPrometheus.FormatNewsBody(state.storyNews[0], state, Story));
            Assert.IsTrue(CampaignWorkshop.IsListed(state, Recipe(CampaignPrometheus.Engines), Technology));
            Assert.IsFalse(CampaignWorkshop.IsListed(state, Recipe(CampaignPrometheus.Hull), Technology));
        }

        [Test]
        public void TheEngines_NeedAGoauldHyperdrive()
        {
            CampaignState state = NewState(CampaignPrometheus.Hull);
            WorkshopRecipe engines = Recipe(CampaignPrometheus.Engines);
            Assert.AreEqual(ProductionCheck.MissingEngine, CampaignPrometheus.Check(state, CampaignPrometheus.Engines, Technology));
            StringAssert.Contains("ha'tak", WorkshopText.FormatStatus(state, engines));

            CampaignShips.Sight(state, Story.Ships, Settings.DiscoveryRules, new Random(3));
            StringAssert.Contains("Prométhée", CampaignShips.FormatNewsBody(state.storyNews[0], state, Story));
            var report = new MissionReport { destination = state.ship.address.designation, victory = true };
            CampaignShips.ApplyMission(state, report, Story, new Random(3));
            Assert.IsTrue(report.engineTaken);
            StringAssert.Contains("Hyperpropulsion", CampaignShips.FormatReport(report));
            Assert.AreEqual(ProductionCheck.Ok, CampaignPrometheus.Check(state, CampaignPrometheus.Engines, Technology));
            StringAssert.DoesNotContain("ha'tak", WorkshopText.FormatStatus(state, engines));
        }

        [Test]
        public void TheEngines_ShortenExpeditions_AndTrackShips()
        {
            CampaignState grounded = NewState(CampaignPrometheus.Hull), flying = NewState(CampaignPrometheus.Engines, true);
            Assert.AreEqual(8, CampaignPrometheus.GetExpeditionDays(grounded, 8, 25));
            Assert.AreEqual(6, CampaignPrometheus.GetExpeditionDays(flying, 8, 25));
            Assert.AreEqual(3, CampaignPrometheus.GetExpeditionDays(flying, 3, 25), "2,25 jours : arrondi au-dessus");
            Assert.AreEqual(1, CampaignPrometheus.GetExpeditionDays(flying, 1, 25));
            Assert.AreEqual(Story.Ships.StayDays, CampaignShips.GetStayDays(grounded, Story.Ships));
            Assert.AreEqual(Story.Ships.StayDays + Story.Prometheus.ShipDays, CampaignShips.GetStayDays(flying, Story.Ships));
        }

        [Test]
        public void Armed_ItRepelsTheFleet_Once()
        {
            CampaignState state = NewState(CampaignPrometheus.Weapons, true);
            state.invasionPoints = Story.HoursPerSegment * Story.SegmentCount;
            state.invasionCountdown = Day;
            StringAssert.Contains("à sa rencontre", StoryText.FormatNewsBody(new StoryNews { type = StoryNewsType.FleetReady }, state, Story));
            CampaignStory.Progress(state, Day, Story);
            Assert.IsFalse(state.campaignLost);
            Assert.AreEqual(0, state.invasionCountdown);
            Assert.AreEqual(Story.SegmentCount / 2, CampaignStory.GetSegments(state, Story));
            Assert.AreEqual(CampaignPrometheus.Engines, CampaignPrometheus.GetStage(state), "son armement est à refaire");
            Assert.AreEqual(60, state.confidence);
            StoryNews battle = state.storyNews.Single(news => news.type == StoryNewsType.PrometheusBattle);
            StringAssert.Contains("6 crans sur 12", StoryText.FormatNewsBody(battle, state, Story));
            Assert.AreEqual("Le Prométhée : une flotte d'invasion repoussée", CampaignPrometheus.FormatEpilogue(state));

            // L'armement refait ne rapporte plus de confiance, mais protège encore.
            CampaignPrometheus.Build(state, CampaignPrometheus.Weapons, Story.Prometheus);
            Assert.AreEqual(60, state.confidence);
            Assert.IsTrue(CampaignPrometheus.IsArmed(state));

            CampaignState alone = NewState(CampaignPrometheus.Engines, true);
            alone.invasionPoints = Story.HoursPerSegment * Story.SegmentCount;
            alone.invasionCountdown = Day;
            CampaignStory.Progress(alone, Day, Story);
            Assert.IsTrue(alone.campaignLost, "sans armes, il ne peut rien");
            Assert.AreEqual(CampaignLossReason.Invasion, alone.lossReason);
        }

        [Test]
        public void ItHoldsEnemyShips_WhileWeBoardThem()
        {
            CampaignState state = NewState(CampaignPrometheus.Weapons, true);
            var plan = new MissionPlan { seed = 5, environmentId = EnvironmentChoice.Ship };
            CampaignPrometheus.PreparePlan(state, plan);
            Assert.IsTrue(plan.shipCover);
            plan.environmentId = EnvironmentChoice.Forest;
            CampaignPrometheus.PreparePlan(state, plan);
            Assert.IsFalse(plan.shipCover, "seulement dans l'espace");
            StringAssert.Contains("aucun renfort", CampaignPrometheus.FormatCover(state, CampaignShips.Description));
            Assert.IsEmpty(CampaignPrometheus.FormatCover(state, "Forêt dense."));
            Assert.IsEmpty(CampaignPrometheus.FormatCover(NewState(CampaignPrometheus.Engines, true), CampaignShips.Description));
        }

        [Test]
        public void AnOlderSave_StartsWithoutShip()
        {
            CampaignState state = NewState();
            state.prometheus = null;
            Assert.AreEqual(0, CampaignPrometheus.GetStage(state));
            Assert.IsFalse(CampaignPrometheus.IsArmed(state));
            Assert.IsEmpty(CampaignPrometheus.FormatEpilogue(state));
            Assert.IsTrue(CampaignPrometheus.IsPossible(state, Technology));
            Assert.AreEqual(0, CampaignPrometheus.Ensure(state).stage);
        }

        [Test]
        public void EveryStage_IsMadeByTheWorkshop_FromTheOrderToTheNews()
        {
            CampaignState state = NewState(0, true);
            CampaignRules.EnsureBaseLayout(state);
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 1, 5, 1));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Workshop, 1, 0, 1));
            foreach (int stage in new[] { CampaignPrometheus.Hull, CampaignPrometheus.Engines, CampaignPrometheus.Weapons })
            {
                WorkshopRecipe recipe = Recipe(stage);
                Assert.IsTrue(CampaignWorkshop.IsUnlocked(state, recipe));
                Assert.Greater(recipe.Cost, 0);
                Assert.AreEqual(ProductionCheck.Ok, CampaignWorkshop.TryOrder(state, recipe, Technology), recipe.DisplayName);
                Assert.AreEqual(ProductionCheck.AlreadyOwned, CampaignWorkshop.Check(state, recipe, Technology));
                CampaignWorkshop.Progress(state, recipe.Days * Day, Technology);
                Assert.AreEqual(stage, CampaignPrometheus.GetStage(state));
                string details = WorkshopText.FormatDetails(state, recipe, Technology, Settings.ArmoryRules);
                StringAssert.Contains("Une fois terminé", details);
                Assert.IsNotEmpty(CampaignPrometheus.FormatNewsTitle(state.storyNews.Last()));
                Assert.Less(CampaignPrometheus.FormatNewsBody(state.storyNews.Last(), state, Story).Length, 700);
            }
            Assert.AreEqual("terminé", WorkshopText.FormatStatus(state, Recipe(CampaignPrometheus.Weapons)));
        }
    }
}
