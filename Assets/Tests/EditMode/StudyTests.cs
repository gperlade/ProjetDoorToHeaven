using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Mission d'exploration (étape 125) : règles des dalles, leur place sur la carte, et ce qu'elles rapportent.</summary>
    public sealed class StudyTests
    {
        [Test]
        public void TwoSlabsAreEnough_AndTheArchaeologistIsTwiceAsFast()
        {
            Assert.AreEqual(2, StudyRules.GetNeeded(3));
            Assert.AreEqual(1, StudyRules.GetNeeded(1), "une carte trop petite ne bloque pas la mission");
            Assert.GreaterOrEqual(StudyRules.GetWork(true), StudyRules.WorkPerSlab, "une seule action pour l'Archéologue");
            Assert.Less(StudyRules.GetWork(false), StudyRules.WorkPerSlab);
            Assert.GreaterOrEqual(StudyRules.GetWork(false) * 2, StudyRules.WorkPerSlab, "deux pour les autres");
            Assert.AreEqual("DÉCHIFFRER LA DALLE", StudyRules.FormatAction(true, 0));
            Assert.AreEqual("ÉTUDIER LA DALLE (1/2)", StudyRules.FormatAction(false, 0));
            Assert.AreEqual("DÉCHIFFRER LA DALLE", StudyRules.FormatAction(false, 1));
            Assert.AreEqual("DALLE", StudyRules.FormatMarker(0));
            Assert.AreEqual("DALLE 1/2", StudyRules.FormatMarker(1));
            Assert.IsEmpty(StudyRules.FormatMarker(2));
            StringAssert.Contains("0 sur 2", StudyRules.FormatProgress(0, 3));
            StringAssert.Contains("tenter la dernière", StudyRules.FormatProgress(2, 3));
            StringAssert.Contains("Toutes", StudyRules.FormatProgress(3, 3));
        }

        [Test]
        public void OnlyTheArchaeologistReadsFast()
        {
            foreach (string name in new[] { "Soldat", "Scientifique", "Jaffa", "Archeologue", "Malp" })
            {
                var data = AssetDatabase.LoadAssetAtPath<SoldierClassData>($"Assets/Data/Classes/Class_{name}.asset");
                Assert.IsNotNull(data, name);
                Assert.AreEqual(name == "Archeologue", data.CanDecipher, name);
            }
        }

        [Test]
        public void EveryMap_HasThreeSlabs_FarFromEachOther_OnFreeCells()
        {
            string[] environments = { "Forest", "Desert", "Snow" };
            int spread = 0, maps = 0;
            foreach (string environment in environments)
            {
                var data = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>($"Assets/Data/Maps/Environment_{environment}.asset");
                for (int seed = 1; seed <= 20; seed++)
                {
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(data.CreateGenerationSettings(), MissionType.Study, seed * 37, 5, 1 + seed % 7);
                    MapLayout layout = MapGenerator.Generate(settings, seed * 37);
                    string map = $"{environment} {seed}";
                    Assert.IsTrue(layout.HasObjective, map);
                    Assert.AreEqual(MapLayout.SlabSymbol, layout.ObjectiveSymbol, map);
                    Assert.AreEqual(StudyRules.SlabCount - 1, layout.CacheSpots.Count, map + " : dalles isolées");
                    var cells = new List<Vector2Int> { layout.ObjectiveCell };
                    float smallest = float.MaxValue;
                    foreach ((Vector2Int cell, int distance) in layout.CacheSpots)
                    {
                        Assert.GreaterOrEqual(distance, StudyRules.Distances[0].x, map + " : trop près de l'arrivée");
                        Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(cell.x, cell.y), map + " : case occupée");
                        foreach (EnemyStart enemy in layout.EnemyStarts)
                        {
                            Assert.IsFalse(enemy.X == cell.x && enemy.Z == cell.y, map + " : sur un ennemi");
                        }
                        foreach (Vector2Int other in cells)
                        {
                            smallest = Mathf.Min(smallest, Vector2Int.Distance(cell, other));
                        }
                        cells.Add(cell);
                    }
                    Assert.GreaterOrEqual(smallest, StudyRules.SmallestGap, map);
                    spread += smallest >= StudyRules.MinGap ? 1 : 0;
                    maps++;
                    CollectionAssert.AreEqual(layout.CacheSpots, MapGenerator.Generate(settings, seed * 37).CacheSpots, map + " : même graine, mêmes dalles");
                    MapLayout read = MapLayout.Parse(layout.ToText(), map);
                    Assert.AreEqual(layout.ObjectiveCell, read.ObjectiveCell, map + " : plan relu");
                }
            }
            Assert.GreaterOrEqual(spread, maps * 9 / 10, "presque toujours bien espacées");
        }

        private static CampaignState CreateState()
        {
            var state = new CampaignState { budget = 100000 };
            CampaignRules.AddSoldier(state, "Alpha", "Class_Archeologue", string.Empty, string.Empty);
            return state;
        }

        private static MissionReport Report(int slabs, bool victory, MissionEndReason reason)
        {
            return new MissionReport { missionType = MissionType.Study, destination = "G4K-731", victory = victory, endReason = reason, slabsRead = slabs };
        }

        [Test]
        public void EachSlab_IsPaid_AndHelpsTheLaboratory_EvenAfterAWithdrawal()
        {
            var study = new StudySettings();
            CampaignState state = CreateState();
            MissionReport report = Report(3, true, MissionEndReason.ZoneSecured);
            MissionRewards.Apply(state, report, MissionRewardRules.Default, null);
            Assert.AreEqual(100000 + 3 * study.moneyPerSlab, state.budget);
            Assert.AreEqual(3 * study.labDaysPerSlab * BaseConstruction.HoursPerDay * CampaignResearch.PointsPerHour, state.studyPoints);
            Assert.AreEqual("Dalles déchiffrées : 3. Prime de 45 000 $, 6 jours d'avance au laboratoire", MissionRewards.Format(report).Replace('\u00a0', ' ').Replace('\u202f', ' '));

            CampaignState withdrawn = CreateState();
            report = Report(1, false, MissionEndReason.Withdrawn);
            MissionRewards.Apply(withdrawn, report, MissionRewardRules.Default, null);
            Assert.AreEqual(100000 + study.moneyPerSlab, withdrawn.budget, "ce qui a été lu n'est pas oublié");
            Assert.IsNotEmpty(MissionRewards.Format(report));

            CampaignState lost = CreateState();
            report = Report(2, false, MissionEndReason.SquadLost);
            MissionRewards.Apply(lost, report, MissionRewardRules.Default, null);
            Assert.AreEqual(100000, lost.budget, "personne n'est rentré le raconter");
            Assert.AreEqual(0, lost.studyPoints);
            Assert.IsEmpty(MissionRewards.Format(report));
        }

        [Test]
        public void GarrisonBonus_IsPaidOnce_WithTheSlabs()
        {
            CampaignState state = CreateState();
            MissionReport report = Report(2, true, MissionEndReason.ObjectiveDone);
            report.condition = MissionCondition.Garrison;
            MissionRewards.Apply(state, report, MissionRewardRules.Default, null);
            Assert.AreEqual(100000 + 2 * new StudySettings().moneyPerSlab + MissionRewardRules.Default.GarrisonMoney, state.budget);
        }

        [Test]
        public void Laboratory_UsesTheAdvance_AndKeepsWhatIsLeftForTheNextProject()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            TechnologyRules rules = settings.TechnologyRules;
            var state = new CampaignState { budget = 5000000, naquadah = 100, trinium = 100 };
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 3, 8, 8));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Laboratory, 3, 4, 4));
            Assume.That(CampaignResearch.CountActiveRooms(state, RoomType.Laboratory, rules), Is.EqualTo(1), "laboratoire alimenté");
            ResearchData project = null;
            foreach (ResearchData candidate in rules.Projects)
            {
                if (candidate.Branch == ResearchBranch.Laboratory && CampaignResearch.Check(state, candidate, rules) == ResearchCheck.Ok)
                {
                    project = candidate;
                    break;
                }
            }
            Assert.IsNotNull(project, "un projet possible au départ");
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, project, rules));
            int required = CampaignResearch.GetRequiredPoints(project);
            int rate = CampaignResearch.GetRate(state, ResearchBranch.Laboratory, rules);
            int before = CampaignResearch.GetRemainingHours(state, project, rules);

            // Une avance d'un jour : un jour de travail en moins, annoncé tout de suite.
            state.studyPoints = 24 * rate;
            Assert.AreEqual(before - 24, CampaignResearch.GetRemainingHours(state, project, rules));
            Assert.AreEqual(24, CampaignResearch.GetAdvanceHours(state, project, rules));
            StringAssert.Contains("dalles des Anciens", ResearchText.FormatDetails(state, project, rules));
            CampaignResearch.Progress(state, 1, rules);
            Assert.AreEqual(0, state.studyPoints);
            Assert.AreEqual(25 * rate, CampaignResearch.FindProgress(state, project.Id).points);

            // Une avance plus grande que le projet : il se termine, le reste attend le suivant.
            state.studyPoints = required;
            Assert.AreEqual(1, CampaignResearch.GetRemainingHours(state, project, rules));
            CampaignResearch.Progress(state, 1, rules);
            Assert.IsTrue(CampaignResearch.IsCompleted(state, project));
            Assert.AreEqual(26 * rate, state.studyPoints, "le reste n'est pas perdu");
            CampaignResearch.Progress(state, 48, rules);
            Assert.AreEqual(26 * rate, state.studyPoints, "sans projet, l'avance attend");
            Assert.AreEqual(26 * rate, JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state)).studyPoints, "sauvegardée");
        }

        [Test]
        public void Ships_HaveNoSlabs_AndTheMissionIsExplained()
        {
            CollectionAssert.Contains(MissionTypeRules.All, MissionType.Study);
            Assert.IsFalse(MissionTypeRules.HasTurnLimit(MissionType.Study));
            Assert.IsTrue(MissionTypeRules.StartsConcealed(MissionType.Study));
            StringAssert.Contains("2 des 3 dalles", MissionTypeRules.GetBriefing(MissionType.Study));
            StringAssert.Contains("Anciens", MissionEndText.GetSentence(MissionType.Study, MissionEndReason.ObjectiveDone));
            StringAssert.Contains("Anciens", MissionEndText.GetSentence(MissionType.Study, MissionEndReason.ZoneSecured));

            // À bord d'un vaisseau en orbite, l'exploration devient une récupération ; ailleurs, elle est bien tirée.
            int explorations = 0;
            for (int i = 0; i < 200; i++)
            {
                var address = new DiscoveredAddress { designation = $"G{i % 9 + 1}K-{100 + i}" };
                if (MissionAssignment.GetType(new CampaignState(), address) != MissionType.Study)
                {
                    continue;
                }
                explorations++;
                var orbit = new CampaignState { ship = new ShipSighting { address = address, hoursLeft = 48 } };
                Assert.IsTrue(CampaignShips.IsShip(orbit, address.designation));
                Assert.AreEqual(MissionType.Recovery, MissionAssignment.GetType(orbit, address));
            }
            Assert.Greater(explorations, 8);
            Assert.AreEqual(MissionType.Elimination, InfestationRules.GetMission(MissionType.Study), "pas de dalles chez les Réplicateurs");
        }
    }
}
