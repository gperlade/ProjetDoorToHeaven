using System;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Attaques de la base dans la campagne (étape 56) : alerte, date de l'attaque, conséquences de la mission.</summary>
    public sealed class BaseAttackTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        private static StoryRules CreateStory(BaseAttackRules rules = null)
        {
            return new StoryRules(null, 8, 12, 20, 1, string.Empty, null, null, rules ?? new BaseAttackRules());
        }

        private static CampaignState CreateState(int soldiers = 4)
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, confidence = 60, storyInitialized = true, budget = 500000 };
            for (int i = 0; i < soldiers; i++)
            {
                CampaignRules.AddSoldier(state, "Essai " + i, "Class_Soldat");
            }
            return state;
        }

        /// <summary>Alerte donnée : l'invasion a atteint le cran de la première attaque.</summary>
        private static CampaignState CreateWarned(StoryRules story, int soldiers = 4)
        {
            CampaignState state = CreateState(soldiers);
            state.invasionPoints = 5 * story.HoursPerSegment;
            CampaignBaseAttack.Progress(state, 1, story, new System.Random(4));
            return state;
        }

        [Test]
        public void SecurityPost_GivesTheDate_AndPreparesTheDefense()
        {
            StoryRules story = CreateStory();
            CampaignState state = CreateWarned(story);
            state.baseAttack.hoursLeft = 5 * Day + 3;
            state.facility.rooms = BaseLayout.CreateStartingRooms();
            StringAssert.DoesNotContain("6 j", CampaignBaseAttack.FormatProgressLine(state));
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            RoomData room = settings.FindRoom(RoomType.SecurityPost);
            Assert.IsNotNull(room, "fiche de la salle");
            Assert.AreEqual(-1, room.Energy);
            Assert.Greater(room.BuildCost, 0);
            Assert.IsNotNull(room.InteriorPrefab);
            state.baseAttack.underAttack = true;
            Assert.IsFalse(MissionPlanner.CreateCampaignPlan(state, settings, CampaignBaseAttack.Destination).securityPost);
            state.baseAttack.underAttack = false;

            state.facility.rooms.Add(new BaseRoomRecord(RoomType.SecurityPost, 0, 7, 0));
            StringAssert.Contains("dans 6 j", CampaignBaseAttack.FormatProgressLine(state));
            state.baseAttack.underAttack = true;
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, settings, CampaignBaseAttack.Destination);
            Assert.AreEqual(MissionType.BaseDefense, plan.type);
            Assert.IsTrue(plan.securityPost);
            Assert.IsFalse(MissionPlanner.CreateCampaignPlan(state, settings, null).securityPost, "seulement pour défendre la base");

            state.facility.rooms.RemoveAll(existing => existing.type == RoomType.Generator);
            Assert.IsFalse(MissionPlanner.CreateCampaignPlan(state, settings, CampaignBaseAttack.Destination).securityPost, "sans énergie, pas de commande");
        }

        [Test]
        public void Warning_ComesWithTheInvasion_ThenTheAttack()
        {
            StoryRules story = CreateStory();
            CampaignState state = CreateState();
            state.invasionPoints = 5 * story.HoursPerSegment - 1;
            CampaignBaseAttack.Progress(state, 48, story);
            Assert.IsFalse(CampaignBaseAttack.IsExpected(state));
            Assert.AreEqual(string.Empty, CampaignBaseAttack.FormatProgressLine(state));

            state = CreateWarned(story);
            Assert.IsTrue(CampaignBaseAttack.IsExpected(state));
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state));
            Assert.That(state.baseAttack.hoursLeft, Is.InRange(5 * Day, 9 * Day));
            Assert.AreEqual(1, state.storyNews.Count);
            Assert.IsTrue(BaseClock.IsBlocked(state), "l'alerte arrête le temps");
            Assert.AreEqual("ALERTE : LA BASE EST VISÉE", StoryText.FormatNewsTitle(state.storyNews[0], story));
            StringAssert.Contains("Gardez au moins 3 soldats", StoryText.FormatNewsBody(state.storyNews[0], state, story));
            StringAssert.Contains("attendue", CampaignBaseAttack.FormatProgressLine(state));
            state.storyNews.Clear();

            CampaignBaseAttack.Progress(state, state.baseAttack.hoursLeft - 1, story);
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state));
            CampaignBaseAttack.Progress(state, 24, story);
            Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(state));
            Assert.AreEqual(1, state.storyNews.Count);
            Assert.AreEqual("ACTIVATION NON PROGRAMMÉE DE LA PORTE", StoryText.FormatNewsTitle(state.storyNews[0], story));
            StringAssert.Contains("150 000 $", StoryText.FormatNewsBody(state.storyNews[0], state, story));
            StringAssert.DoesNotMatch(@"\d{7,}", StoryText.FormatNewsBody(state.storyNews[0], state, story)); // un nombre parasite s'y affichait
            StringAssert.Contains("LA BASE EST ATTAQUÉE", CampaignBaseAttack.FormatProgressLine(state));
            Assert.IsFalse(CampaignRecruitment.Dismiss(state, state.soldiers[0].id), "personne ne part pendant l'attaque");

            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(loaded));
        }

        [Test]
        public void FirstWarning_ComesAtLeastOnce_EvenIfTheInvasionIsDelayed()
        {
            StoryRules story = CreateStory();
            CampaignState state = CreateState();
            state.day = 59;
            CampaignBaseAttack.Progress(state, 1, story);
            Assert.IsFalse(CampaignBaseAttack.IsExpected(state));
            state.day = 60;
            CampaignBaseAttack.Progress(state, 1, story);
            Assert.IsTrue(CampaignBaseAttack.IsExpected(state));

            // La deuxième ne dépend que de l'invasion, et il n'y en a pas de troisième.
            state.baseAttack = new BaseAttackState { attacks = 1 };
            state.day = 200;
            CampaignBaseAttack.Progress(state, 1, story);
            Assert.IsFalse(CampaignBaseAttack.IsExpected(state));
            state.invasionPoints = 9 * story.HoursPerSegment;
            CampaignBaseAttack.Progress(state, 1, story);
            Assert.IsTrue(CampaignBaseAttack.IsExpected(state));
            state.baseAttack = new BaseAttackState { attacks = 2 };
            CampaignBaseAttack.Progress(state, 1, story);
            Assert.IsFalse(CampaignBaseAttack.IsExpected(state));
        }

        [Test]
        public void Attack_WaitsForSoldiers_AndForTheTeamToComeBack()
        {
            StoryRules story = CreateStory();
            CampaignState state = CreateWarned(story, 3);
            state.storyNews.Clear();
            state.soldiers[0].status = SoldierStatus.Wounded;
            CampaignBaseAttack.Progress(state, state.baseAttack.hoursLeft, story);
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state), "deux soldats en bonne santé seulement");
            Assert.AreEqual(Day, state.baseAttack.hoursLeft);

            state.soldiers[0].status = SoldierStatus.Active;
            state.missionInProgress = true;
            CampaignBaseAttack.Progress(state, 3 * Day, story);
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state), "l'équipe est en mission");
            Assert.AreEqual(1, state.baseAttack.hoursLeft);
            state.missionInProgress = false;
            CampaignBaseAttack.Progress(state, 1, story);
            Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(state));
            Assert.AreEqual(1, state.baseAttack.attacks);
        }

        [Test]
        public void Destination_IsTheBase_WithoutAddress()
        {
            IGateDestination destination = CampaignBaseAttack.Destination;
            var state = new CampaignState();
            Assert.AreEqual(MissionType.BaseDefense, MissionAssignment.GetType(state, destination));
            Assert.AreEqual(0, destination.Address.Length);
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, null, destination, new System.Random(1));
            Assert.AreEqual(MissionType.BaseDefense, plan.type);
            Assert.AreEqual(EnvironmentChoice.Base, plan.environmentId);
            Assert.IsFalse(plan.testMap);
        }

        private static CampaignState Return(StoryRules story, bool victory, bool generatorLost, out MissionReport report)
        {
            CampaignState state = CreateState();
            state.invasionPoints = 5 * story.HoursPerSegment;
            state.baseAttack = new BaseAttackState { attacks = 1, underAttack = true };
            report = new MissionReport
            {
                victory = victory, turns = 9, destination = BaseDefenseDestination.BaseDesignation, missionType = MissionType.BaseDefense,
                endReason = victory ? MissionEndReason.ZoneSecured : MissionEndReason.SquadLost, baseGeneratorLost = generatorLost
            };
            report.sentSoldierIds.Add(state.soldiers[0].id);
            CampaignRules.ApplyMissionResult(state, report, 2, null, null, null, null, null, null, story);
            return state;
        }

        [Test]
        public void Victory_DelaysTheInvasion_AndTheGeneratorMayHaveToBeRepaired()
        {
            StoryRules story = CreateStory();
            CampaignState state = Return(story, true, false, out MissionReport report);
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state));
            Assert.IsFalse(state.IsCampaignOver);
            Assert.AreEqual(65, state.confidence, "+5 en plus de la victoire (sans règles de budget ici)");
            Assert.AreEqual(500000, state.budget);
            Assert.AreEqual(1, report.invasionReduced);
            Assert.AreEqual(0, state.day, "le combat a lieu à la base : pas de voyage");
            Assert.IsEmpty(state.addressVisits, "la base n'est pas une planète");
            StringAssert.Contains("Attaque de la base repoussée, générateur intact.", MissionReportText.FormatBody(state, report, null));

            state = Return(story, true, true, out report);
            Assert.AreEqual(62, state.confidence);
            Assert.AreEqual(350000, state.budget);
            StringAssert.Contains("le générateur est à réparer : −150 000 $", MissionReportText.FormatBody(state, report, null));
        }

        [Test]
        public void Defeat_LosesTheCampaign_UnlessTheSettingSaysOtherwise()
        {
            CampaignState state = Return(CreateStory(), false, false, out MissionReport report);
            Assert.IsTrue(state.campaignLost);
            Assert.AreEqual(CampaignLossReason.BaseLost, state.lossReason);
            Assert.AreEqual(0, report.invasionReduced);
            StringAssert.Contains("La base est tombée", MissionReportText.FormatBody(state, report, null));
            StringAssert.Contains("Missions réussies", CampaignBaseAttack.FormatDefeat(state));

            state = Return(CreateStory(new BaseAttackRules { LossEndsCampaign = false }), false, true, out _);
            Assert.IsFalse(state.IsCampaignOver);
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state));
            Assert.AreEqual(60 - 15 - 3, state.confidence);
        }

        [Test]
        public void OtherMissions_AndCampaignsWithoutRules_AreNotChanged()
        {
            CampaignState state = CreateState();
            state.day = 100;
            CampaignBaseAttack.Progress(state, 10 * Day, new StoryRules(null, 8, 12, 20, 1));
            CampaignBaseAttack.Progress(state, 10 * Day, null);
            Assert.IsFalse(CampaignBaseAttack.IsExpected(state));
            state.campaignWon = true;
            CampaignBaseAttack.Progress(state, 10 * Day, CreateStory());
            Assert.IsFalse(CampaignBaseAttack.IsExpected(state));

            // L'attaque annoncée reste prévue pendant une mission ordinaire.
            state = CreateWarned(CreateStory());
            var report = new MissionReport { victory = true, turns = 5, missionType = MissionType.Sabotage, destination = "G2R-604" };
            CampaignRules.ApplyMissionResult(state, report, 0, null, null, null, null, null, null, CreateStory());
            Assert.IsTrue(CampaignBaseAttack.IsExpected(state));
            Assert.AreEqual(string.Empty, CampaignBaseAttack.FormatReport(report));
        }

        [Test]
        public void ProjectSettings_PlanTwoAttacks()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            BaseAttackRules rules = settings.StoryRules.BaseAttack;
            Assert.IsNotNull(rules);
            CollectionAssert.AreEqual(new[] { 5, 9 }, rules.Segments);
            Assert.IsTrue(rules.LossEndsCampaign);
            Assert.AreEqual(150000, rules.GeneratorRepairCost);
        }
    }
}
