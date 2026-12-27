using System;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Interception d'un al'kesh (étape 138) : les F-302, le combat aérien, l'épave à fouiller.</summary>
    public sealed class AirspaceTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        /// <summary>Hasard fixé : toujours le plus petit tirage (tout le monde touche) ou le plus grand (tout le monde manque).</summary>
        private sealed class FixedRandom : Random
        {
            private readonly bool lowest;
            public FixedRandom(bool lowestRoll) => lowest = lowestRoll;
            public override int Next(int minValue, int maxValue) => lowest ? minValue : Math.Max(minValue, maxValue - 1);
        }

        private static StoryRules CreateStory(AirspaceRules rules) => new StoryRules(null, 8, 12, 20, 1) { Airspace = rules };

        private static CampaignState NewState(int fighters = 0)
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat") });
            state.storyInitialized = true;
            state.confidence = 50;
            for (int i = 0; i < fighters; i++)
            {
                CampaignAirspace.AddFighter(state);
            }
            return state;
        }

        private static DiscoveryRules Discovery => new DiscoveryRules(240, null);

        // ------------------------------------------------------------------
        // Le combat
        // ------------------------------------------------------------------

        [Test]
        public void EveryFighterShoots_ThenTheScoutAnswers_UntilItIsShotDown()
        {
            var rules = new AirspaceRules();
            var fight = new AirFight(new[] { 1, 2 }, 1, rules, new FixedRandom(true));
            Assert.AreEqual(10, fight.ScoutHull);
            Assert.IsTrue(fight.Play(AirManeuver.Attack));
            Assert.AreEqual(6, fight.ScoutHull, "deux F-302, deux dégâts chacun au moins");
            Assert.AreEqual(3, fight.Log.Count);
            Assert.AreEqual(4, fight.Fighters[0].Hull);
            Assert.AreEqual(2, fight.Round);
            Assert.IsTrue(fight.Play(AirManeuver.Missile));
            Assert.AreEqual(AirFightResult.ShotDown, fight.Result);
            Assert.IsTrue(fight.MissileUsed);
            Assert.AreEqual(1, fight.Log.Count, "le missile suffit : personne d'autre ne tire, et il ne répond plus");
            Assert.IsFalse(fight.Play(AirManeuver.Attack), "le combat est fini");
        }

        [Test]
        public void TheScoutEscapes_AfterTheLastRound_AndOneMissileOnly()
        {
            var fight = new AirFight(new[] { 1 }, 8, new AirspaceRules(), new FixedRandom(false));
            Assert.AreEqual(23, fight.MaxScoutHull);
            Assert.AreEqual(2, fight.ScoutShots, "plus dangereux à la fin de la campagne");
            Assert.IsTrue(fight.Play(AirManeuver.Missile));
            Assert.IsFalse(fight.Play(AirManeuver.Missile));
            for (int round = 2; round <= 5; round++)
            {
                Assert.AreEqual(round, fight.Round);
                Assert.AreEqual(AirFightResult.InProgress, fight.Result);
                Assert.IsTrue(fight.Play(AirManeuver.Distance));
            }
            Assert.AreEqual(AirFightResult.Escaped, fight.Result);
        }

        [Test]
        public void ThreeFightersBeatTheBiggestScout_AndOneIsEnoughAtTheBeginning()
        {
            var rules = new AirspaceRules();
            Assert.That(WinRate(1, 1, rules), Is.InRange(0.5f, 0.85f), "seul, au début");
            Assert.That(WinRate(2, 1, rules), Is.GreaterThan(0.9f), "à deux, au début");
            Assert.That(WinRate(1, 5, rules), Is.LessThan(0.25f), "seul, au milieu");
            Assert.That(WinRate(2, 5, rules), Is.InRange(0.6f, 0.95f), "à deux, au milieu");
            Assert.That(WinRate(3, 8, rules), Is.InRange(0.6f, 0.95f), "à trois, à la fin");
        }

        /// <summary>Joueur simple : un missile d'abord, puis des attaques, de près à la fin.</summary>
        private static float WinRate(int fighters, int threat, AirspaceRules rules)
        {
            const int Fights = 2000;
            int won = 0;
            for (int seed = 1; seed <= Fights; seed++)
            {
                var fight = new AirFight(Enumerable.Range(1, fighters), threat, rules, new Random(seed));
                while (!fight.IsOver)
                {
                    fight.Play(!fight.MissileUsed ? AirManeuver.Missile : fight.Round >= fight.Rounds - 1 ? AirManeuver.CloseRun : AirManeuver.Attack);
                }
                won += fight.Result == AirFightResult.ShotDown ? 1 : 0;
            }
            Debug.Log($"[Interception] {fighters} F-302, menace {threat} : {100f * won / Fights:0} %");
            return (float)won / Fights;
        }

        // ------------------------------------------------------------------
        // La campagne
        // ------------------------------------------------------------------

        [Test]
        public void TheFirstScout_CostsNothingWithoutFighters_TheNextOnesDo()
        {
            CampaignState state = NewState();
            var rules = new AirspaceRules();
            StoryRules story = CreateStory(rules);
            CampaignAirspace.Progress(state, rules.FirstMinDays * Day - 1, story, new Random(4));
            Assert.AreEqual(0, state.storyNews.Count, "trop tôt");
            int hours = 0;
            while (state.storyNews.Count == 0 && hours++ < 11 * Day)
            {
                CampaignAirspace.Progress(state, 1, story, new Random(4));
            }
            Assert.AreEqual(StoryNewsType.ScoutSighted, state.storyNews[0].type);
            Assert.IsTrue(BaseClock.IsBlocked(state));
            Assert.IsTrue(CampaignAirspace.IsScoutNews(state));
            Assert.IsFalse(CampaignAirspace.IsDecision(state), "personne pour décoller");
            StringAssert.Contains("Chasseur F-302", StoryText.FormatNewsBody(state.storyNews[0], state, story));
            Assert.IsNull(CampaignAirspace.CreateFight(state, rules));
            Assert.IsTrue(CampaignAirspace.LetPass(state, rules));
            Assert.AreEqual(50, state.confidence);
            Assert.AreEqual(0, state.storyNews.Count);

            CampaignAirspace.Sight(state, rules, new Random(5));
            StringAssert.Contains("confiance −4", StoryText.FormatNewsBody(state.storyNews[0], state, story));
            Assert.IsTrue(CampaignAirspace.Postpone(state), "nouvelle lue");
            Assert.IsFalse(BaseClock.IsBlocked(state));
            CampaignAirspace.Progress(state, rules.StayDays * Day - 1, story, new Random(5));
            Assert.AreEqual(50, state.confidence, "encore là");
            StringAssert.Contains("repart dans 1 h", CampaignAirspace.FormatProgressLines(state));
            CampaignAirspace.Progress(state, 1, story, new Random(5));
            Assert.AreEqual(46, state.confidence);
            Assert.IsFalse(state.airspace.scoutPending);
            Assert.AreEqual(StoryNewsType.ScoutLeft, state.storyNews.Single().type);
            StringAssert.Contains("Confiance −4", StoryText.FormatNewsBody(state.storyNews[0], state, story));
        }

        [Test]
        public void AFighterBuiltAfterItsArrival_AsksTheQuestionAgain_AndCanTakeOff()
        {
            CampaignState state = NewState();
            var rules = new AirspaceRules();
            StoryRules story = CreateStory(rules);
            CampaignAirspace.Sight(state, rules, new Random(5));
            Assert.IsFalse(CampaignAirspace.IsDecision(state) || CampaignAirspace.CanIntercept(state));
            CampaignAirspace.Postpone(state);
            CampaignAirspace.Progress(state, 7 * Day, story, new Random(5));
            Assert.IsEmpty(state.storyNews);

            CampaignAirspace.AddFighter(state); // l'atelier vient de le finir
            Assert.IsTrue(CampaignAirspace.IsDecision(state), "la fenêtre se rouvre avec INTERCEPTER");
            StringAssert.Contains("ENCORE LÀ", StoryText.FormatNewsTitle(state.storyNews[0], story));
            StringAssert.Contains("3 j", StoryText.FormatNewsBody(state.storyNews[0], state, story));
            CampaignAirspace.AddFighter(state);
            Assert.AreEqual(1, state.storyNews.Count, "une seule question");
            Assert.IsTrue(CampaignAirspace.Postpone(state));
            Assert.IsTrue(CampaignAirspace.CanIntercept(state), "toujours possible depuis la liste À FAIRE");
            Assert.AreEqual(2, CampaignAirspace.CreateFight(state, rules).Fighters.Count);

            // Le premier, venu au-dessus d'une base sans F-302, repart sans rien nous coûter, même si un F-302 a été construit depuis.
            CampaignAirspace.Progress(state, 3 * Day, story, new Random(5));
            Assert.AreEqual(50, state.confidence);
            Assert.IsFalse(CampaignAirspace.CanIntercept(state));
        }

        [Test]
        public void AFighterRepairedInTime_AsksTheQuestionAgain()
        {
            CampaignState state = NewState(fighters: 1);
            var rules = new AirspaceRules();
            state.airspace.fighters[0].repairHours = 2 * Day;
            CampaignAirspace.Sight(state, rules, new Random(5));
            StringAssert.Contains("en réparation", StoryText.FormatNewsBody(state.storyNews[0], state, CreateStory(rules)));
            CampaignAirspace.Postpone(state);
            CampaignAirspace.Progress(state, 2 * Day - 1, CreateStory(rules), new Random(5));
            Assert.IsEmpty(state.storyNews);
            CampaignAirspace.Progress(state, 1, CreateStory(rules), new Random(5));
            Assert.IsTrue(CampaignAirspace.IsDecision(state));
        }

        [Test]
        public void AnOldSave_WithAScoutAbove_GivesItTheNormalStay()
        {
            CampaignState state = NewState(fighters: 1);
            var rules = new AirspaceRules();
            state.airspace.scoutPending = true; // sauvegardé avant l'étape 174 : pas de durée
            state.airspace.scoutsSeen = 2;
            Assert.AreEqual(rules.StayDays * Day, CampaignAirspace.GetScoutHours(state, rules));
            CampaignAirspace.Progress(state, Day, CreateStory(rules), new Random(5));
            Assert.AreEqual((rules.StayDays - 1) * Day, state.airspace.scoutHours);
            Assert.IsTrue(CampaignAirspace.CanIntercept(state));
        }

        [Test]
        public void AScoutShotDown_LeavesAWreck_OnAWorldWeCanVisit()
        {
            CampaignState state = NewState(fighters: 2);
            var rules = new AirspaceRules { ThreatLevel = _ => 2 };
            CampaignAirspace.Sight(state, rules, new Random(5));
            Assert.IsTrue(CampaignAirspace.IsDecision(state));
            state.naquadah = 5;
            AirFight fight = CampaignAirspace.CreateFight(state, rules);
            Assert.AreEqual(2, fight.Fighters.Count);
            Assert.AreEqual(string.Empty, CampaignAirspace.ApplyFight(state, fight, rules, Discovery), "le combat n'est pas fini");
            fight = new AirFight(new[] { 1, 2 }, 2, rules, new FixedRandom(true));
            fight.Play(AirManeuver.Attack);
            fight.Play(AirManeuver.Missile);
            string text = CampaignAirspace.ApplyFight(state, fight, rules, Discovery, new Random(8));
            StringAssert.Contains("abattu", text);
            StringAssert.Contains("4 j", text, "deux points de coque");
            Assert.AreEqual(3, state.naquadah, "le missile");
            Assert.AreEqual(53, state.confidence);
            Assert.AreEqual(1, state.airspace.scoutsShotDown);
            Assert.AreEqual(1, CampaignAirspace.CountReady(state));
            Assert.AreEqual(0, state.storyNews.Count);

            // L'épave : une adresse provisoire, une mission de récupération, et la carte de l'épave.
            var destinations = new List<IGateDestination>();
            CampaignAirspace.AddDestinations(state, destinations);
            string designation = destinations[0].Designation;
            StringAssert.Contains(designation, text);
            StringAssert.Contains(designation, CampaignAirspace.FormatProgressLines(state));
            StringAssert.Contains("al'kesh", destinations[0].Description);
            Assert.AreEqual(MissionType.Recovery, MissionAssignment.GetType(state, destinations[0]));
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, null, destinations[0], new Random(1));
            Assert.AreEqual(SiteKind.CrashedShip, plan.ImposedSite);

            // Une sauvegarde garde tout.
            var loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(CampaignAirspace.IsWreck(loaded, designation));
            Assert.AreEqual(2, loaded.airspace.fighters.Count);

            var report = new MissionReport { destination = designation, victory = true, missionType = MissionType.Recovery };
            CampaignAirspace.ApplyMission(state, report, CreateStory(rules));
            Assert.AreEqual(3 + rules.WreckNaquadah, state.naquadah);
            Assert.Greater(state.studyPoints, 0);
            StringAssert.Contains("3 jours de travail", CampaignAirspace.FormatReport(report));
            Assert.IsFalse(CampaignAirspace.HasWreck(state));
            Assert.AreEqual(string.Empty, CampaignAirspace.FormatReport(new MissionReport()));
        }

        [Test]
        public void TheWreck_IsGoneAfterAWhile_AndAFailedMissionTakesNothing()
        {
            CampaignState state = NewState(fighters: 1);
            var rules = new AirspaceRules();
            for (int round = 0; round < 2; round++)
            {
                CampaignAirspace.Sight(state, rules, new Random(5));
                var fight = new AirFight(new[] { 1 }, 1, new AirspaceRules { FighterMinDamage = 20 }, new FixedRandom(true));
                fight.Play(AirManeuver.Attack);
                CampaignAirspace.ApplyFight(state, fight, rules, Discovery, new Random(8 + round));
                Assert.IsTrue(CampaignAirspace.HasWreck(state));
                if (round == 0)
                {
                    CampaignAirspace.Progress(state, rules.WreckDays * Day, CreateStory(rules), new Random(1));
                }
                else
                {
                    int naquadah = state.naquadah;
                    var report = new MissionReport { destination = state.airspace.wreck.designation };
                    CampaignAirspace.ApplyMission(state, report, CreateStory(rules));
                    Assert.AreEqual(naquadah, state.naquadah);
                    Assert.AreEqual(string.Empty, CampaignAirspace.FormatReport(report));
                }
                Assert.IsFalse(CampaignAirspace.HasWreck(state));
            }
        }

        [Test]
        public void ALostFight_CostsTheFighters_AndTheSameChanceComesBackAfterALoad()
        {
            CampaignState state = NewState(fighters: 1);
            var rules = new AirspaceRules { ThreatLevel = _ => 8, ScoutMinDamage = 6, ScoutMaxDamage = 6 };
            CampaignAirspace.Sight(state, rules, new Random(5));
            var fight = new AirFight(new[] { 1 }, 8, rules, new FixedRandom(true));
            fight.Play(AirManeuver.CloseRun);
            Assert.AreEqual(AirFightResult.Defeated, fight.Result);
            string first = PlayAll(CampaignAirspace.CreateFight(state, rules)), second = PlayAll(CampaignAirspace.CreateFight(state, rules));
            Assert.AreEqual(first, second, "recharger ne change pas la chance");
            string text = CampaignAirspace.ApplyFight(state, fight, rules, Discovery);
            StringAssert.Contains("détruit", text);
            StringAssert.Contains("Confiance −4", text);
            Assert.AreEqual(0, CampaignAirspace.CountFighters(state));
            Assert.AreEqual(46, state.confidence);
            Assert.IsFalse(state.airspace.scoutPending);
        }

        private static string PlayAll(AirFight fight)
        {
            string text = string.Empty;
            while (fight.Play(AirManeuver.Attack))
            {
                text += string.Join("|", fight.Log.Select(shot => shot.Text)) + "\n";
            }
            return text;
        }

        [Test]
        public void TheWorkshop_FillsTheHangar_AndNoMore()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            TechnologyRules rules = settings.TechnologyRules;
            WorkshopRecipe recipe = rules.FindRecipe("Recipe_F302");
            Assert.IsTrue(recipe.IsFighter);
            Assert.AreEqual("Chasseur F-302", recipe.ProductName);
            StringAssert.Contains("hangar", recipe.DoneText);
            CampaignState state = NewState();
            state.budget = 10000000;
            state.naquadah = state.trinium = 1000;
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 0, 0, 0));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Workshop, 0, 1, 0));
            Assert.AreEqual(ProductionCheck.MissingResearch, CampaignWorkshop.Check(state, recipe, rules));
            state.research.Add(new ResearchProgress { id = recipe.RequiredResearch[0].Id, completed = true });
            CampaignAirspace.AddFighter(state);
            Assert.AreEqual(ProductionCheck.Ok, CampaignWorkshop.TryOrder(state, recipe, rules));
            Assert.AreEqual(ProductionCheck.Ok, CampaignWorkshop.TryOrder(state, recipe, rules));
            Assert.AreEqual(ProductionCheck.HangarFull, CampaignWorkshop.TryOrder(state, recipe, rules), "un au hangar, deux commandés");
            var finished = new TechnologyResults();
            CampaignWorkshop.Progress(state, 60 * Day, rules, finished);
            Assert.AreEqual(3, CampaignAirspace.CountReady(state));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, state.airspace.fighters.Select(fighter => fighter.number));
            Assert.AreEqual(ProductionCheck.HangarFull, CampaignWorkshop.Check(state, recipe, rules));
            StringAssert.Contains("Hangar plein", WorkshopText.FormatCheck(ProductionCheck.HangarFull));
            StringAssert.Contains("3 sur 3", WorkshopText.FormatDetails(state, recipe, rules, settings.ArmoryRules));
            Assert.AreEqual(0, CampaignArmory.GetStock(state, recipe.ProductId), "rien à l'armurerie");
        }

        [Test]
        public void WithoutScouts_NothingComes_AndAnOldSaveIsAccepted()
        {
            CampaignState state = NewState();
            CampaignAirspace.Progress(state, 200 * Day, CreateStory(null), new Random(1));
            Assert.AreEqual(0, state.storyNews.Count);
            state.airspace = null;
            state.day = 90;
            CampaignAirspace.Progress(state, 4 * Day, CreateStory(new AirspaceRules()), new Random(1));
            Assert.AreEqual(0, state.storyNews.Count, "quelques jours de délai pour une partie déjà avancée");
            CampaignAirspace.Progress(state, 2 * Day, CreateStory(new AirspaceRules()), new Random(1));
            Assert.AreEqual(1, state.storyNews.Count);
        }

        // ------------------------------------------------------------------
        // La carte de l'épave
        // ------------------------------------------------------------------

        [Test]
        public void TheDescription_KeepsTheLandscape()
        {
            foreach (string land in new[] { "Désert de sable rouge.", "Forêt dense ; ruines au nord", "Toundra glacée. Vent violent." })
            {
                string wreck = CampaignAirspace.CreateWreckDescription(land);
                Assert.AreEqual(EnvironmentResolver.Resolve(land).EnvironmentId, EnvironmentResolver.Resolve(wreck).EnvironmentId, wreck);
                StringAssert.Contains("al'kesh", wreck);
            }
            Assert.AreEqual(EnvironmentChoice.Forest, EnvironmentResolver.Resolve(CampaignAirspace.CreateWreckDescription(string.Empty)).EnvironmentId);
        }

        [Test]
        public void EveryWreckMap_IsValid_WithAHullToSearch()
        {
            int withHull = 0, withStern = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                MapGenerationSettings settings = MissionMapRules.CreateSettings(null, MissionType.Recovery, seed, 4, 1 + seed % 8);
                MissionMapRules.ApplyStory(settings, SiteKind.CrashedShip, null);
                MapLayout layout = MapGenerator.Generate(settings, seed);
                Assert.IsEmpty(layout.Validate(), $"graine {seed}");
                Assert.AreEqual(SiteKind.CrashedShip, layout.Site, $"graine {seed}");
                Assert.IsTrue(layout.HasDialDevice, $"graine {seed}");
                withHull += layout.Structures.Count >= 1 ? 1 : 0;
                withStern += layout.Structures.Count >= 2 ? 1 : 0;
                foreach (MapStructure structure in layout.Structures)
                {
                    Assert.AreEqual(RoofKind.None, structure.Roof, "aucun toit : on voit dans l'épave");
                }
            }
            Assert.GreaterOrEqual(withHull, 58, "presque toutes les cartes ont la coque");
            Assert.GreaterOrEqual(withStern, 45, "et le plus souvent la poupe");
        }
    }
}
