using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Types de missions (étape 40d) : fin de mission selon l'objectif et le retour par la porte, limite de tours, objectif posé par le
    /// générateur sans rien couper, portée des interactions, mission proposée par chaque adresse, récompenses et textes du rapport.
    /// </summary>
    public sealed class MissionTypeTests
    {
        private static readonly MissionType[] ObjectiveTypes = { MissionType.Recovery, MissionType.Rescue, MissionType.Sabotage };

        // ------------------------------------------------------------------
        // Fin de mission
        // ------------------------------------------------------------------

        [TestCase(4, 0, 3, false, false, MissionOutcome.InProgress, MissionEndReason.None)]
        [TestCase(4, 0, 0, false, false, MissionOutcome.Victory, MissionEndReason.ZoneSecured)]
        [TestCase(4, 0, 0, false, true, MissionOutcome.Defeat, MissionEndReason.ObjectiveFailed)]
        [TestCase(4, 0, 2, false, true, MissionOutcome.InProgress, MissionEndReason.None)]
        [TestCase(4, 0, 2, true, false, MissionOutcome.InProgress, MissionEndReason.None)]
        [TestCase(0, 0, 2, false, false, MissionOutcome.Defeat, MissionEndReason.SquadLost)]
        [TestCase(0, 0, 0, true, false, MissionOutcome.Defeat, MissionEndReason.SquadLost)]
        [TestCase(0, 3, 2, true, false, MissionOutcome.Victory, MissionEndReason.ObjectiveDone)]
        [TestCase(0, 3, 2, false, false, MissionOutcome.Defeat, MissionEndReason.Withdrawn)]
        [TestCase(0, 3, 2, false, true, MissionOutcome.Defeat, MissionEndReason.ObjectiveFailed)]
        [TestCase(1, 3, 2, true, false, MissionOutcome.InProgress, MissionEndReason.None)]
        public void Evaluate_FollowsTheObjectiveAndTheReturnThroughTheGate(int inField, int evacuated, int enemies, bool done, bool failed,
            MissionOutcome expected, MissionEndReason expectedReason)
        {
            var status = new MissionStatus
            {
                Type = MissionType.Recovery, SoldiersInField = inField, Evacuated = evacuated, EnemiesAlive = enemies,
                ObjectiveDone = done, ObjectiveFailed = failed
            };
            Assert.AreEqual(expected, MissionRules.Evaluate(status, out MissionEndReason reason));
            Assert.AreEqual(expectedReason, reason);
        }

        [Test]
        public void DownedSoldier_IsSavedInASecuredZone_OrIfHeFellAtTheGate()
        {
            var secured = new MissionStatus { SoldiersInField = 2, EnemiesAlive = 0 };
            Assert.IsTrue(MissionRules.IsDownedSoldierSaved(secured, false));
            var left = new MissionStatus { SoldiersInField = 0, Evacuated = 3, EnemiesAlive = 4 };
            Assert.IsTrue(MissionRules.IsDownedSoldierSaved(left, true));
            Assert.IsFalse(MissionRules.IsDownedSoldierSaved(left, false), "laissé derrière");
            var lost = new MissionStatus { SoldiersInField = 0, Evacuated = 0, EnemiesAlive = 4 };
            Assert.IsFalse(MissionRules.IsDownedSoldierSaved(lost, true));
        }

        [Test]
        public void TurnLimit_ExistsForRescueAndSabotage_AndGrowsWithTheDistance()
        {
            Assert.AreEqual(0, MissionTypeRules.GetTurnLimit(MissionType.Elimination, 40));
            Assert.AreEqual(0, MissionTypeRules.GetTurnLimit(MissionType.Recovery, 40));
            Assert.AreEqual(11, MissionTypeRules.GetTurnLimit(MissionType.Rescue, 10));
            Assert.AreEqual(9 + 7, MissionTypeRules.GetTurnLimit(MissionType.Sabotage, 40));
            Assert.AreEqual(19, MissionTypeRules.GetTurnLimit(MissionType.Rescue, 200));
            Assert.AreEqual(9 + 5, MissionTypeRules.GetTurnLimit(MissionType.Capture, 30));
        }

        // ------------------------------------------------------------------
        // Objectif posé par le générateur
        // ------------------------------------------------------------------

        [Test]
        public void Generate_PlacesTheObjectiveInTheSite_Reachable_WithoutCuttingAnything_OnEveryEnvironment()
        {
            string[] descriptions = { "Forêt tempérée", "Canyon rocheux", "Toundra glacée", "Plateau volcanique", "Marais brumeux" };
            int inBuildings = 0, maps = 0;
            for (int seed = 1; seed <= 25; seed++)
            {
                foreach (MissionType type in ObjectiveTypes)
                {
                    EnvironmentChoice choice = EnvironmentResolver.Resolve(descriptions[seed % descriptions.Length]);
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(null, type, seed, 4);
                    MissionMapRules.ApplyVariant(settings, choice.Terrain, choice.Liquid);
                    MapLayout layout = MapGenerator.Generate(settings, seed);
                    string context = $"graine {seed}, {type}";

                    Assert.IsTrue(layout.HasObjective, context);
                    Vector2Int cell = layout.ObjectiveCell;
                    Assert.AreEqual(MissionTypeRules.GetObjectiveSymbol(type), layout.GetObject(cell.x, cell.y), context);
                    Assert.IsTrue(layout.SiteArea.Contains(cell), $"{context} : objectif {cell} hors du site {layout.Site} {layout.SiteArea}");
                    Assert.Greater(layout.ObjectiveDistance, 12, context + " : objectif trop près de la porte");
                    Assert.IsFalse(layout.IsDeploymentCell(cell.x, cell.y), context);
                    inBuildings += layout.GetStructureAt(cell.x, cell.y) >= 0 ? 1 : 0;
                    maps++;

                    // Le même terrain sans objectif : rien d'autre n'a changé, et tout reste accessible.
                    MapGenerationSettings without = settings.Clone();
                    without.Mission = MissionType.Elimination;
                    MapLayout reference = MapGenerator.Generate(without, seed);
                    Assert.IsFalse(reference.HasObjective);
                    int[,] before = Walk(reference), after = Walk(layout);
                    for (int z = 0; z < layout.Depth; z++)
                    {
                        for (int x = 0; x < layout.Width; x++)
                        {
                            if (x == cell.x && z == cell.y)
                            {
                                continue;
                            }
                            Assert.AreEqual(reference.GetObject(x, z), layout.GetObject(x, z), $"{context} : case ({x}, {z})");
                            Assert.AreEqual(before[x, z] >= 0, after[x, z] >= 0, $"{context} : case ({x}, {z}) coupée par l'objectif");
                        }
                    }
                    CollectionAssert.AreEqual(reference.EnemyStarts, layout.EnemyStarts, context);
                }
            }
            Assert.Greater(inBuildings, maps / 2, "l'objectif est le plus souvent dans un bâtiment");
        }

        [Test]
        public void SiteWeights_FavorTheTemplesForAnArtifact_AndStayUnchangedForAnElimination()
        {
            Assert.IsNull(MissionTypeRules.ApplySiteFactors(MissionType.Elimination, null));
            var weights = new[] { 2, 3, 3, 3, 1 };
            Assert.AreSame(weights, MissionTypeRules.ApplySiteFactors(MissionType.Elimination, weights));
            CollectionAssert.AreEqual(new[] { 2, 12, 12, 3, 1 }, MissionTypeRules.ApplySiteFactors(MissionType.Recovery, weights));

            int temples = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                SiteKind site = MissionMapRules.CreateSettings(null, MissionType.Recovery, seed, 4).Site;
                temples += site == SiteKind.Temple || site == SiteKind.RuinedTemple ? 1 : 0;
            }
            Assert.Greater(temples, 120, "8 chances sur 11 d'avoir un temple");
        }

        [Test]
        public void Layout_WithAnObjective_IsWrittenAndReadBack()
        {
            MapLayout layout = MapGenerator.Generate(MissionMapRules.CreateSettings(null, MissionType.Sabotage, 77, 4), 77);
            MapLayout read = MapLayout.Parse(StripStructures(layout), "copie");
            Assert.IsTrue(read.HasObjective);
            Assert.AreEqual(layout.ObjectiveCell, read.ObjectiveCell);
            Assert.AreEqual(MapLayout.DeviceSymbol, read.ObjectiveSymbol);
        }

        private static string StripStructures(MapLayout layout) => layout.ToText("copie");

        /// <summary>Distances de marche depuis la zone d'arrivée (4 directions, marche de 0,6 m, murs), −1 si inaccessible.</summary>
        private static int[,] Walk(MapLayout layout)
        {
            var distances = new int[layout.Width, layout.Depth];
            var queue = new Queue<Vector2Int>();
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    distances[x, z] = -1;
                }
            }
            foreach (Vector2Int cell in layout.DeploymentCells)
            {
                distances[cell.x, cell.y] = 0;
                queue.Enqueue(cell);
            }
            float Height(int x, int z) => layout.GetLevel(x, z) + (layout.GetRamp(x, z) != RampDirection.None ? 0.5f : 0f);
            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                foreach ((int dx, int dz) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) })
                {
                    int x = current.x + dx, z = current.y + dz;
                    if (!layout.IsInside(x, z) || distances[x, z] >= 0 || layout.GetObject(x, z) != MapLayout.EmptySymbol || layout.IsGateFootprint(x, z)
                        || layout.IsEdgeBlocking(current.x, current.y, dx, dz) || Mathf.Abs(Height(x, z) - Height(current.x, current.y)) > 0.601f)
                    {
                        continue;
                    }
                    distances[x, z] = distances[current.x, current.y] + 1;
                    queue.Enqueue(new Vector2Int(x, z));
                }
            }
            return distances;
        }

        // ------------------------------------------------------------------
        // Portée des interactions
        // ------------------------------------------------------------------

        [Test]
        public void CanReach_TheEightCellsAround_ButNotThroughAWallAWindowOrAClosedDoor()
        {
            TacticalGrid grid = CreateGrid(5, 5);
            var center = new GridPosition(2, 2);
            for (int z = 0; z < 5; z++)
            {
                for (int x = 0; x < 5; x++)
                {
                    bool near = Mathf.Abs(x - 2) <= 1 && Mathf.Abs(z - 2) <= 1;
                    Assert.AreEqual(near, InteractionRules.CanReach(grid, new GridPosition(x, z), center), $"({x}, {z})");
                }
            }

            // Mur au nord et à l'est de la case : le nord, l'est et le coin nord-est sont fermés ; les autres coins restent ouverts par l'autre côté.
            int north = GridPosition.GetDirectionIndex(0, 1), east = GridPosition.GetDirectionIndex(1, 0);
            grid.GetCell(center).SetEdge(north, new CellEdge(EdgeKind.Wall, CoverLevel.Full));
            grid.GetCell(center).SetEdge(east, new CellEdge(EdgeKind.Window, CoverLevel.Full));
            Assert.IsFalse(InteractionRules.CanReach(grid, new GridPosition(2, 3), center), "mur");
            Assert.IsFalse(InteractionRules.CanReach(grid, new GridPosition(3, 2), center), "fenêtre");
            Assert.IsFalse(InteractionRules.CanReach(grid, new GridPosition(3, 3), center), "coin fermé");
            Assert.IsTrue(InteractionRules.CanReach(grid, new GridPosition(1, 3), center), "coin ouvert par l'ouest");
            Assert.IsTrue(InteractionRules.CanReach(grid, new GridPosition(2, 1), center), "sud");

            // Un muret n'empêche pas de se pencher ; une falaise, si.
            grid.GetCell(center).SetEdge(north, new CellEdge(EdgeKind.LowWall, CoverLevel.Partial));
            Assert.IsTrue(InteractionRules.CanReach(grid, new GridPosition(2, 3), center), "muret");
            grid.SetCell(new GridCell(new GridPosition(2, 1), true, 2f, false));
            Assert.IsFalse(InteractionRules.CanReach(grid, new GridPosition(2, 1), center), "2 m plus haut");
        }

        private static TacticalGrid CreateGrid(int width, int depth)
        {
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, 0.6f);
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false));
                }
            }
            return grid;
        }

        // ------------------------------------------------------------------
        // Mission proposée par une adresse
        // ------------------------------------------------------------------

        [Test]
        public void StartingDestinations_ProposeThreeDifferentMissions_AndTheTestMapStaysAnElimination()
        {
            Assert.AreEqual(MissionType.Elimination, FirstMission("G3X-219"));
            Assert.AreEqual(MissionType.Recovery, FirstMission("G5C-118"));
            Assert.AreEqual(MissionType.Rescue, FirstMission("G2R-604"));
            Assert.AreEqual(MissionType.Elimination, FirstMission("TEST"));
            Assert.AreEqual(MissionType.Elimination, MissionPlanner.CreatePlan(null, true, 5, MissionType.Rescue).type, "carte de test");
            Assert.AreEqual(MissionType.Rescue, MissionPlanner.CreatePlan(null, false, 5, MissionType.Rescue).type);
        }

        private static MissionType FirstMission(string designation)
        {
            var destination = UnityEditor.AssetDatabase.LoadAssetAtPath<GateDestination>($"Assets/Data/Destinations/Destination_{designation}.asset");
            Assert.IsNotNull(destination, designation);
            return MissionAssignment.GetType(new CampaignState(), destination);
        }

        [Test]
        public void MissionOfAnAddress_IsStable_ChangesWithTheVisits_AndEveryTypeIsDrawn()
        {
            var state = new CampaignState();
            var counts = new Dictionary<MissionType, int>();
            int changed = 0;
            for (int i = 0; i < 300; i++)
            {
                var address = new DiscoveredAddress { designation = $"G{i % 9 + 1}K-{100 + i}" };
                MissionType first = MissionAssignment.GetType(state, address);
                Assert.AreEqual(first, MissionAssignment.GetType(new CampaignState(), address), "le même type à chaque lecture");
                counts.TryGetValue(first, out int count);
                counts[first] = count + 1;
                MissionAssignment.RecordVisit(state, address.designation);
                Assert.AreEqual(1, MissionAssignment.GetVisits(state, address.designation));
                changed += MissionAssignment.GetType(state, address) != first ? 1 : 0;
            }
            Assert.Greater(changed, 150, "le type change le plus souvent après une mission");
            Assert.That(counts[MissionType.Elimination], Is.InRange(36, 84), "2 sur 10");
            Assert.That(counts[MissionType.Capture], Is.InRange(16, 48), "1 sur 10");
            Assert.That(counts[MissionType.Study], Is.InRange(16, 48), "exploration : 1 sur 10");
            foreach (MissionType type in ObjectiveTypes)
            {
                Assert.That(counts[type], Is.InRange(36, 84), $"{type} : 2 sur 10");
            }
        }

        [Test]
        public void Visits_SurviveTheSave_AndTheGateWindowAnnouncesTheMission()
        {
            var state = new CampaignState();
            MissionAssignment.RecordVisit(state, "G4K-731");
            MissionAssignment.RecordVisit(state, "G4K-731");
            MissionAssignment.RecordVisit(state, string.Empty);
            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(2, MissionAssignment.GetVisits(loaded, "G4K-731"));
            Assert.AreEqual(1, loaded.addressVisits.Count);

            var destination = ScriptableObject.CreateInstance<GateDestination>();
            destination.Configure("G1A-001", "Marais brumeux. Relevés d'énergie anormaux.", Array.Empty<int>(), string.Empty);
            destination.SetFirstMission(MissionType.Sabotage);
            string text = MissionAssignment.FormatBriefing(new CampaignState(), destination);
            StringAssert.Contains("Mission : SABOTAGE", text);
            StringAssert.Contains("Environnement : Forêt (mares, brume)", text);
            UnityEngine.Object.DestroyImmediate(destination);
        }

        // ------------------------------------------------------------------
        // Récompenses et rapport
        // ------------------------------------------------------------------

        [Test]
        public void Rewards_DependOnTheMissionType_AndOnlyComeWithAVictory()
        {
            var discovery = new DiscoveryRules(240, _ => null);

            CampaignState recovery = CreateState(out MissionReport report, MissionType.Recovery, victory: true);
            CampaignRules.ApplyMissionResult(recovery, report, 1, null, null, null, discovery);
            Assert.AreEqual(MissionRewardRules.Default.RecoveryMoney, recovery.budget);
            Assert.AreEqual(1, recovery.discoveredAddresses.Count);
            Assert.AreEqual(recovery.discoveredAddresses[0].designation, report.rewardAddress);
            StringAssert.Contains(report.rewardAddress, MissionReportText.FormatBody(recovery, report, null));
            StringAssert.Contains("40 000 $", MissionReportText.FormatBody(recovery, report, null));
            Assert.AreEqual(1, MissionAssignment.GetVisits(recovery, "G4K-731"));

            CampaignState rescue = CreateState(out report, MissionType.Rescue, victory: true);
            report.rescued = new RescuedPrisoner { name = "Tar'vak", classId = "Class_Jaffa", formerGod = "Râ" };
            CampaignRules.ApplyMissionResult(rescue, report, 1);
            Assert.AreEqual(2, rescue.LivingSoldierCount);
            Assert.AreEqual("Tar'vak", rescue.soldiers[1].name);
            Assert.AreEqual("Class_Jaffa", rescue.soldiers[1].classId);
            Assert.IsTrue(rescue.soldiers[1].IsAvailable);
            StringAssert.Contains("Tar'vak rejoint la base.", MissionReportText.FormatBody(rescue, report, null));

            CampaignState sabotage = CreateState(out report, MissionType.Sabotage, victory: true);
            sabotage.confidence = 60;
            CampaignRules.ApplyMissionResult(sabotage, report, 1);
            Assert.AreEqual(MissionRewardRules.Default.SabotageMoney, sabotage.budget);
            Assert.AreEqual(63, sabotage.confidence);

            CampaignState lost = CreateState(out report, MissionType.Sabotage, victory: false);
            CampaignRules.ApplyMissionResult(lost, report, 1, null, null, null, discovery);
            Assert.AreEqual(0, lost.budget);
            Assert.AreEqual(1, MissionAssignment.GetVisits(lost, "G4K-731"), "une mission échouée compte aussi");
        }

        [Test]
        public void Withdrawal_CostsHalfTheConfidenceOfADefeat()
        {
            var rules = new FundingRules(600000, 60, 5, -10, -3, 5000, 2, _ => null);
            CampaignState withdrawn = CreateState(out MissionReport report, MissionType.Recovery, victory: false);
            report.endReason = MissionEndReason.Withdrawn;
            CampaignRules.ApplyMissionResult(withdrawn, report, 1, rules);
            Assert.AreEqual(55, withdrawn.confidence);
            StringAssert.StartsWith("REPLI en 6 tours — L'escouade s'est repliée par la porte.", MissionReportText.FormatBody(withdrawn, report, null));

            CampaignState lost = CreateState(out report, MissionType.Recovery, victory: false);
            report.endReason = MissionEndReason.SquadLost;
            CampaignRules.ApplyMissionResult(lost, report, 1, rules);
            Assert.AreEqual(50, lost.confidence);
        }

        private static CampaignState CreateState(out MissionReport report, MissionType type, bool victory)
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 10 };
            SoldierRecord soldier = CampaignRules.AddSoldier(state, "Essai", "Class_Soldat");
            report = new MissionReport
            {
                victory = victory, turns = 6, destination = "G4K-731", missionType = type,
                endReason = victory ? MissionEndReason.ObjectiveDone : MissionEndReason.SquadLost
            };
            report.sentSoldierIds.Add(soldier.id);
            return state;
        }

        [TestCase(true, 60000L, 3, "Chef ennemi capturé")]
        [TestCase(false, 30000L, 0, "Chef ennemi éliminé")]
        public void Capture_PaysMoreForALivingLeader(bool alive, long money, int confidence, string line)
        {
            var state = new CampaignState { budget = 100000, confidence = 50 };
            var report = new MissionReport { victory = true, missionType = MissionType.Capture, leaderCaptured = alive };
            MissionRewards.Apply(state, report, null, null);
            Assert.AreEqual(100000 + money, state.budget);
            Assert.AreEqual(50 + confidence, state.confidence);
            StringAssert.StartsWith(line, MissionRewards.Format(report));
        }

        [Test]
        public void EndTexts_ExistForEveryTypeAndReason()
        {
            foreach (MissionType type in MissionTypeRules.All)
            {
                Assert.IsNotEmpty(MissionTypeRules.GetBriefing(type));
                foreach (MissionEndReason reason in Enum.GetValues(typeof(MissionEndReason)))
                {
                    string sentence = MissionEndText.GetSentence(type, reason);
                    Assert.AreEqual(reason == MissionEndReason.None, sentence.Length == 0, $"{type}, {reason}");
                }
            }
            Assert.AreEqual("VICTOIRE", MissionEndText.GetTitle(true, MissionEndReason.ObjectiveDone));
            Assert.AreEqual("REPLI", MissionEndText.GetTitle(false, MissionEndReason.Withdrawn));
            Assert.AreEqual("DÉFAITE", MissionEndText.GetTitle(false, MissionEndReason.ObjectiveFailed));
        }

        // ------------------------------------------------------------------
        // Prisonnier et interface
        // ------------------------------------------------------------------

        [Test]
        public void Captive_IsTheSameForASeed_AndIsOftenAJaffa()
        {
            var classes = new List<SoldierClassData>();
            foreach (string name in new[] { "Class_Soldat", "Class_Scientifique", "Class_Jaffa", "Class_Archeologue" })
            {
                classes.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<SoldierClassData>($"Assets/Data/Classes/{name}.asset"));
            }
            int jaffas = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                SoldierClassData first = CaptivePlanner.ChooseClass(classes, seed);
                Assert.AreSame(first, CaptivePlanner.ChooseClass(classes, seed));
                jaffas += first.Origin == SoldierOrigin.Jaffa ? 1 : 0;
            }
            Assert.That(jaffas, Is.InRange(70, 130));

            var state = new CampaignState();
            CaptiveIdentity identity = CaptivePlanner.CreateIdentity(classes[2], 12, state);
            Assert.AreEqual("Class_Jaffa", identity.ClassId);
            Assert.IsNotEmpty(identity.FormerGod);
            Assert.AreEqual(identity.Name, CaptivePlanner.CreateIdentity(classes[2], 12, state).Name);
            CampaignRules.AddSoldier(state, identity.Name, "Class_Jaffa");
            Assert.AreNotEqual(identity.Name, CaptivePlanner.CreateIdentity(classes[2], 12, state).Name, "pas deux soldats du même nom");
        }

        [Test]
        public void ObjectiveHud_FormatsTheTurnsLeft_AndKeepsTheMarkersOnScreen()
        {
            Assert.AreEqual(string.Empty, ObjectiveHud.FormatTurnsLeft(0));
            Assert.AreEqual("<b>Tours restants : 5</b>", ObjectiveHud.FormatTurnsLeft(5));
            StringAssert.Contains("DERNIER TOUR", ObjectiveHud.FormatTurnsLeft(1));
            Assert.AreEqual(string.Empty, ObjectiveHud.FormatGate(false, false));

            Assert.AreEqual(new Vector2(500f, 400f), ObjectiveHud.ClampToScreen(new Vector3(500f, 400f, 10f), 1920f, 1080f, 70f));
            Assert.AreEqual(new Vector2(1850f, 70f), ObjectiveHud.ClampToScreen(new Vector3(5000f, -30f, 10f), 1920f, 1080f, 70f));
            Assert.AreEqual(70f, ObjectiveHud.ClampToScreen(new Vector3(1500f, 900f, -5f), 1920f, 1080f, 70f).y, "derrière la caméra : bord bas");
        }
    }
}
