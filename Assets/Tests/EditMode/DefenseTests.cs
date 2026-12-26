using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Missions de défense (étape 49) : vagues, bouclier, fin de mission, cartes, puis appels à l'aide de la campagne.</summary>
    public sealed class DefenseTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        // ------------------------------------------------------------------
        // Mission
        // ------------------------------------------------------------------

        [Test]
        public void ShieldTurn_IsThreeTurnsAfterTheLastWave_AtEveryLevel()
        {
            for (int level = EnemyForceRules.MinLevel; level <= EnemyForceRules.MaxLevel; level++)
            {
                int waves = ReinforcementRules.GetWaveCount(MissionType.Defense, level);
                Assert.AreEqual(DefenseRules.GetWaveCount(level), waves);
                var schedule = new ReinforcementSchedule(waves, DefenseRules.GetRestTurns(level));
                Assert.AreEqual(waves, schedule.WavesLeft);
                int lastArrival = 0;
                int arrivals = 0;
                for (int phase = 1; phase <= 20; phase++)
                {
                    if (schedule.Advance(true) == ReinforcementStep.Arrive)
                    {
                        lastArrival = phase;
                        arrivals++;
                    }
                }
                Assert.AreEqual(waves, arrivals, $"niveau {level}");
                Assert.AreEqual(0, schedule.WavesLeft);
                Assert.AreEqual(lastArrival + DefenseRules.TurnsAfterLastWave, DefenseRules.GetShieldTurn(level), $"niveau {level}");
            }
            Assert.AreEqual(3, DefenseRules.GetWaveCount(1));
            Assert.AreEqual(11, DefenseRules.GetShieldTurn(1));
            Assert.AreEqual(4, DefenseRules.GetWaveCount(4));
            Assert.AreEqual(11, DefenseRules.GetShieldTurn(4));
            Assert.AreEqual(5, DefenseRules.GetWaveCount(8));
            Assert.AreEqual(13, DefenseRules.GetShieldTurn(8));
            Assert.Greater(DefenseRules.GetDeviceHealth(8), DefenseRules.GetDeviceHealth(1));
        }

        [Test]
        public void Schedule_Stop_KeepsOnlyTheAnnouncedWave()
        {
            var schedule = new ReinforcementSchedule(4, 0);
            Assert.AreEqual(ReinforcementStep.Announce, schedule.Advance(true));
            schedule.Stop();
            Assert.AreEqual(1, schedule.WavesLeft);
            Assert.AreEqual(ReinforcementStep.Arrive, schedule.Advance(true));
            Assert.AreEqual(ReinforcementStep.None, schedule.Advance(true));

            schedule = new ReinforcementSchedule(3);
            schedule.Stop();
            Assert.AreEqual(ReinforcementStep.None, schedule.Advance(true));
        }

        [Test]
        public void EveryOtherMemberOfAWave_AttacksTheDevice()
        {
            Assert.IsTrue(DefenseRules.IsAttacker(0));
            Assert.IsFalse(DefenseRules.IsAttacker(1));
            Assert.IsTrue(DefenseRules.IsAttacker(2));
            Assert.IsFalse(DefenseRules.IsAttacker(-1));
            Assert.AreEqual("Guerrier jaffa A frappe le générateur (−3)", EnemyActionAnnouncer.FormatObjectiveStrike("Guerrier jaffa A", 3));
            Assert.AreEqual("Bouclier prêt dans 5 tours", DefenseRules.FormatShield(5));
            Assert.AreEqual("Bouclier prêt à la fin de ce tour", DefenseRules.FormatShield(1));
            Assert.AreEqual("Vagues à venir : 2", DefenseRules.FormatWaves(2));
        }

        [Test]
        public void MissionEnd_ShieldUp_IsAVictory_EvenWithEnemiesAround()
        {
            var status = new MissionStatus { Type = MissionType.Defense, SoldiersInField = 3, EnemiesAlive = 4 };
            Assert.AreEqual(MissionOutcome.InProgress, MissionRules.Evaluate(status, out _));
            Assert.IsFalse(MissionRules.IsDownedSoldierSaved(status, false));

            status.ObjectiveDone = true;
            Assert.AreEqual(MissionOutcome.Victory, MissionRules.Evaluate(status, out MissionEndReason reason));
            Assert.AreEqual(MissionEndReason.ObjectiveDone, reason);
            Assert.IsTrue(MissionRules.IsDownedSoldierSaved(status, false), "à l'abri sous le bouclier");
            Assert.AreEqual("Le bouclier du village est levé", MissionEndText.GetSentence(MissionType.Defense, reason));

            var sabotage = new MissionStatus { Type = MissionType.Sabotage, SoldiersInField = 3, EnemiesAlive = 4, ObjectiveDone = true };
            Assert.AreEqual(MissionOutcome.InProgress, MissionRules.Evaluate(sabotage, out _), "les autres missions demandent de rentrer");

            status.ObjectiveDone = false;
            status.ObjectiveFailed = true;
            Assert.AreEqual(MissionOutcome.InProgress, MissionRules.Evaluate(status, out _), "il reste à se replier");
            status.EnemiesAlive = 0;
            Assert.AreEqual(MissionOutcome.Defeat, MissionRules.Evaluate(status, out reason));
            Assert.AreEqual(MissionEndReason.ObjectiveFailed, reason);

            foreach (MissionEndReason value in Enum.GetValues(typeof(MissionEndReason)))
            {
                Assert.AreEqual(value == MissionEndReason.None, MissionEndText.GetSentence(MissionType.Defense, value).Length == 0, value.ToString());
            }
            Assert.IsNotEmpty(MissionTypeRules.GetBriefing(MissionType.Defense));
            CollectionAssert.DoesNotContain(MissionTypeRules.All, MissionType.Defense, "seulement après un appel à l'aide");
        }

        [Test]
        public void Maps_PutTheSquadAroundTheDevice_InAVillage_WithoutEnemies()
        {
            int outdoors = 0;
            int maps = 0;
            foreach (string environment in new[] { "Forest", "Desert", "Snow" })
            {
                var data = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>($"Assets/Data/Maps/Environment_{environment}.asset");
                Assert.IsNotNull(data, environment);
                for (int seed = 1; seed <= 12; seed++)
                {
                    string context = $"{environment}, graine {seed}";
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(data.CreateGenerationSettings(), MissionType.Defense, seed, 6, 5);
                    Assert.AreEqual(0, settings.EnemyGroups.Count);
                    Assert.AreEqual(SiteKind.Village, settings.Site, context);
                    MapLayout layout = MapGenerator.Generate(settings, seed);
                    maps++;

                    Assert.AreEqual(0, layout.EnemyStarts.Count, context);
                    Assert.AreEqual(MapLayout.DeviceSymbol, layout.ObjectiveSymbol, context);
                    Assert.GreaterOrEqual(layout.DefenseCells.Count, 6, context);
                    Assert.AreSame(layout.DefenseCells, layout.StartCells);
                    Assert.AreEqual(28, layout.DeploymentCells.Count, context + " : la zone de retour reste devant la porte");
                    outdoors += layout.GetStructureAt(layout.ObjectiveCell.x, layout.ObjectiveCell.y) < 0 ? 1 : 0;

                    var starts = new HashSet<Vector2Int>();
                    foreach (SoldierStart start in layout.SoldierStarts)
                    {
                        var cell = new Vector2Int(start.X, start.Z);
                        Assert.IsTrue(starts.Add(cell), context + " : deux soldats sur la même case");
                        CollectionAssert.Contains(layout.DefenseCells, cell, context);
                        int distance = Mathf.Abs(cell.x - layout.ObjectiveCell.x) + Mathf.Abs(cell.y - layout.ObjectiveCell.y);
                        Assert.LessOrEqual(distance, MapGenerator.DefenseRadius, context);
                    }
                    Assert.AreEqual(6, starts.Count, context);
                }
            }
            Assert.Greater(outdoors, maps * 8 / 10, "le générateur est presque toujours dehors");
        }

        // ------------------------------------------------------------------
        // Appels à l'aide
        // ------------------------------------------------------------------

        private static StoryRules CreateStory(DistressRules distress = null)
        {
            return new StoryRules(null, 8, 12, 20, 1, string.Empty, distress ?? new DistressRules());
        }

        private static CampaignState CreateState()
        {
            return new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, confidence = 60, storyInitialized = true };
        }

        private static readonly DiscoveryRules Discovery = new DiscoveryRules(240, _ => null);

        [Test]
        public void Call_ArrivesAfterAWhile_AndProposesADefenseMission()
        {
            StoryRules story = CreateStory();
            CampaignState state = CreateState();
            CampaignDistress.Progress(state, 13 * Day, story, Discovery, new System.Random(5));
            Assert.IsFalse(CampaignDistress.IsActive(state));
            Assert.AreEqual(string.Empty, CampaignDistress.FormatProgressLine(state));
            for (int hour = 0; hour <= 7 * Day && !CampaignDistress.IsActive(state); hour++)
            {
                CampaignDistress.Progress(state, 1, story, Discovery, new System.Random(5));
            }
            Assert.IsTrue(CampaignDistress.IsActive(state), "20 jours au plus");

            IGateDestination destination = CampaignDistress.GetDestination(state);
            Assert.AreEqual(GateAddressCheck.Ok, GateGlyphs.CheckAddress(destination.Address));
            Assert.AreEqual(MissionType.Defense, MissionAssignment.GetType(state, destination));
            StringAssert.Contains("Mission : DÉFENSE", MissionAssignment.FormatBriefing(state, destination));
            Assert.AreEqual($"Appel à l'aide de {destination.Designation} — 5 j", CampaignDistress.FormatProgressLine(state));
            Assert.AreEqual(1, state.storyNews.Count);
            Assert.IsTrue(BaseClock.IsBlocked(state), "la nouvelle arrête le temps");
            Assert.AreEqual("APPEL À L'AIDE", StoryText.FormatNewsTitle(state.storyNews[0], story));
            StringAssert.Contains(destination.Designation, StoryText.FormatNewsBody(state.storyNews[0], state, story));

            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(CampaignDistress.IsDistress(loaded, destination.Designation));
            Assert.IsFalse(CampaignDistress.IsActive(JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(new CampaignState()))));
        }

        [Test]
        public void UnansweredCall_CostsConfidence_AndHelpsTheInvasion()
        {
            StoryRules story = CreateStory();
            CampaignState state = CreateState();
            CampaignDistress.StartCall(state, story.Distress, Discovery, new System.Random(1));
            string designation = state.distress.address.designation;
            state.storyNews.Clear();
            CampaignDistress.Progress(state, 5 * Day - 1, story, Discovery);
            Assert.IsTrue(CampaignDistress.IsActive(state));
            CampaignDistress.Progress(state, 1, story, Discovery);
            Assert.IsFalse(CampaignDistress.IsActive(state));
            Assert.AreEqual(55, state.confidence);
            Assert.AreEqual(1, CampaignStory.GetSegments(state, story));
            Assert.AreEqual(StoryNewsType.DistressLost, state.storyNews[0].type);
            Assert.AreEqual(designation + " EST TOMBÉE", StoryText.FormatNewsTitle(state.storyNews[0], story));
            Assert.That(state.distressDelay, Is.InRange(25 * Day, 40 * Day), "le suivant viendra plus tard");

            state.invasionPoints = story.HoursPerSegment * story.SegmentCount - 1;
            CampaignStory.AdvanceInvasion(state, story, 1);
            Assert.AreEqual(0, state.invasionCountdown, "c'est le temps qui annonce la flotte");
            CampaignStory.Progress(state, 1, story);
            Assert.Greater(state.invasionCountdown, 0);
        }

        [Test]
        public void DefenseMission_SavesOrLosesTheVillage()
        {
            StoryRules story = CreateStory();
            CampaignState saved = Return(story, true, out MissionReport report);
            Assert.IsFalse(CampaignDistress.IsActive(saved));
            Assert.AreEqual(63, saved.confidence, "+3 en plus de la victoire (sans règles de budget ici)");
            Assert.AreEqual(8, saved.naquadah);
            Assert.AreEqual(4, saved.trinium);
            Assert.AreEqual(1, report.invasionReduced);
            StringAssert.Contains("Village sauvé, offert par ses habitants : 8 naquadah, 4 trinium", MissionReportText.FormatBody(saved, report, null));

            CampaignState lost = Return(story, false, out report);
            Assert.IsFalse(CampaignDistress.IsActive(lost));
            Assert.AreEqual(55, lost.confidence);
            Assert.AreEqual(0, lost.naquadah);
            Assert.AreEqual(4, CampaignStory.GetSegments(lost, story), "un cran de plus");
            StringAssert.Contains("Village perdu", MissionReportText.FormatBody(lost, report, null));
        }

        private static CampaignState Return(StoryRules story, bool victory, out MissionReport report)
        {
            CampaignState state = CreateState();
            SoldierRecord soldier = CampaignRules.AddSoldier(state, "Essai", "Class_Soldat");
            state.invasionPoints = 3 * story.HoursPerSegment;
            CampaignDistress.StartCall(state, story.Distress, Discovery, new System.Random(2));
            report = new MissionReport { victory = victory, turns = 8, destination = state.distress.address.designation, missionType = MissionType.Defense };
            report.sentSoldierIds.Add(soldier.id);
            CampaignRules.ApplyMissionResult(state, report, 0, null, null, null, Discovery, null, null, story);
            return state;
        }

        [Test]
        public void NoCall_WithoutRules_OrOnceTheCampaignIsOver()
        {
            CampaignState state = CreateState();
            CampaignDistress.Progress(state, 100 * Day, new StoryRules(null, 8, 12, 20, 1), Discovery);
            CampaignDistress.Progress(state, 100 * Day, null, Discovery);
            Assert.AreEqual(0, state.distressDelay);
            state.campaignWon = true;
            CampaignDistress.Progress(state, 100 * Day, CreateStory(), Discovery);
            Assert.AreEqual(0, state.storyNews.Count);
        }

        [Test]
        public void ProjectSettings_ProposeTheCallFirst_AtTheGate()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(settings.StoryRules.Distress);
            Assert.AreEqual(5, settings.StoryRules.Distress.AnswerDays);
            CampaignState state = CampaignRules.CreateNew(settings, new System.Random(3));
            CampaignDistress.StartCall(state, settings.StoryRules.Distress, settings.DiscoveryRules, new System.Random(3));
            var destinations = new List<IGateDestination>();
            settings.GetGateDestinations(state, destinations);
            Assert.AreSame(state.distress.address, destinations[0]);
            Assert.IsTrue(CampaignStory.IsStoryDestination(state, settings.StoryRules, destinations[1].Designation));
        }
    }
}
