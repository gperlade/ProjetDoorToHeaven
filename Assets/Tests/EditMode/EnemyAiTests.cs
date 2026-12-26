using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorToHeaven.Tests
{
    /// <summary>Tests de l'intelligence artificielle ennemie : choix de la cible, phase ennemie, élimination.</summary>
    public sealed class EnemyAiTests
    {
        private readonly List<GameObject> createdObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject created in createdObjects)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }
            createdObjects.Clear();
        }

        private T Create<T>(string objectName) where T : Component
        {
            var created = new GameObject(objectName);
            createdObjects.Add(created);
            return created.AddComponent<T>();
        }

        // ------------------------------------------------------------------
        // EnemyDecisionMaker : choix de la cible
        // ------------------------------------------------------------------

        [Test]
        public void ChooseTarget_PrefersBestHitChance()
        {
            var options = new List<TargetOption>
            {
                new TargetOption(30, 5),
                new TargetOption(65, 5),
                new TargetOption(45, 1)
            };

            Assert.AreEqual(1, EnemyDecisionMaker.ChooseTarget(options));
        }

        [Test]
        public void ChooseTarget_OnEqualChance_PrefersWeakestTarget()
        {
            var options = new List<TargetOption>
            {
                new TargetOption(45, 5),
                new TargetOption(45, 2),
                new TargetOption(45, 4)
            };

            Assert.AreEqual(1, EnemyDecisionMaker.ChooseTarget(options));
        }

        [Test]
        public void ChooseTarget_OnPerfectTie_KeepsFirst()
        {
            var options = new List<TargetOption> { new TargetOption(45, 3), new TargetOption(45, 3) };

            Assert.AreEqual(0, EnemyDecisionMaker.ChooseTarget(options));
        }

        [Test]
        public void ChooseTarget_SparesTheFreedPrisoner_UnlessAlone()
        {
            var options = new List<TargetOption>
            {
                new TargetOption(95, 1, isWantedAlive: true),
                new TargetOption(20, 6, 3)
            };
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseTarget(options), "l'ennemi veut le reprendre vivant");
            options.RemoveAt(1);
            Assert.AreEqual(0, EnemyDecisionMaker.ChooseTarget(options), "seul en vue, il est visé");
        }

        [Test]
        public void ChooseTarget_WithoutTarget_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseTarget(new List<TargetOption>()));
        }

        // ------------------------------------------------------------------
        // EnemyDecisionMaker : prochaine action
        // ------------------------------------------------------------------

        [Test]
        public void DecideNextAction_FollowsCoverFirstRule()
        {
            Assert.AreEqual(EnemyActionKind.EndTurn, EnemyDecisionMaker.DecideNextAction(0, 2, 1, false), "Plus de point : fin du tour.");
            Assert.AreEqual(EnemyActionKind.Advance, EnemyDecisionMaker.DecideNextAction(2, 0, 0, false), "Personne en vue : il avance.");
            Assert.AreEqual(EnemyActionKind.EndTurn, EnemyDecisionMaker.DecideNextAction(1, 0, 0, true), "Il vient de se cacher : il y reste.");
            Assert.AreEqual(EnemyActionKind.Shoot, EnemyDecisionMaker.DecideNextAction(2, 1, 0, false), "À couvert et soldat en vue : il tire.");
            Assert.AreEqual(EnemyActionKind.SeekCover, EnemyDecisionMaker.DecideNextAction(2, 1, 1, false), "À découvert : il se met à couvert.");
            Assert.AreEqual(EnemyActionKind.Shoot, EnemyDecisionMaker.DecideNextAction(1, 1, 1, true), "Couverture déjà cherchée : il tire.");
        }

        // ------------------------------------------------------------------
        // EnemyDecisionMaker : choix d'une case
        // ------------------------------------------------------------------

        /// <summary>Faux tirage : renvoie, dans l'ordre, les valeurs qu'on lui a données.</summary>
        private sealed class QueuedRandomSource : DoorToHeaven.Combat.IRandomSource
        {
            private readonly Queue<int> values;

            public QueuedRandomSource(params int[] queuedValues)
            {
                values = new Queue<int>(queuedValues);
            }

            public int Range(int minInclusive, int maxExclusive) => values.Dequeue();
        }

        /// <summary>Case de test : x sert d'identifiant ; seuls les champs utiles au test sont donnés.</summary>
        private static CellOption Cell(int x, int cost, int threats = 0, int uncovered = 0, bool fullAll = false,
            int hitChance = -1, float distance = 10f, bool coveredTowardNearest = true)
        {
            return new CellOption(new GridPosition(x, 0), cost, threats, uncovered, fullAll, hitChance, distance, coveredTowardNearest);
        }

        [Test]
        public void ChooseCoverCell_PrefersBlueCellFromWhichItCanShoot()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1),                                      // cachée (personne ne la voit) : couverte mais pas de tir
                Cell(1, 1, threats: 1, uncovered: 1, hitChance: 80), // à découvert
                Cell(2, 1, threats: 1, hitChance: 50),           // couverte et tir possible
                Cell(3, 2, threats: 1, fullAll: true, hitChance: 90) // jaune : seulement si rien en bleu
            };

            Assert.AreEqual(2, EnemyDecisionMaker.ChooseCoverCell(options, 2, 1, null));
        }

        [Test]
        public void ChooseCoverCell_PrefersFullCover_ThenBestHitChance()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1, threats: 1, hitChance: 70),
                Cell(1, 1, threats: 1, fullAll: true, hitChance: 40),
                Cell(2, 1, threats: 1, fullAll: true, hitChance: 55)
            };

            Assert.AreEqual(2, EnemyDecisionMaker.ChooseCoverCell(options, 2, 1, null));
        }

        [Test]
        public void ChooseCoverCell_WithoutBlueCover_SprintsToYellowCover()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1, threats: 2, uncovered: 1, hitChance: 60),
                Cell(1, 2, threats: 1, hitChance: 45)
            };

            Assert.AreEqual(1, EnemyDecisionMaker.ChooseCoverCell(options, 2, 2, null));
        }

        [Test]
        public void ChooseCoverCell_WithOnePoint_IgnoresYellowCells_AndFallsBackOnBetterProtection()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1, threats: 3, uncovered: 1, hitChance: 40), // protège de 2 soldats sur 3
                Cell(1, 2, threats: 1, hitChance: 45)                // couverte, mais coûte 2 points
            };

            Assert.AreEqual(0, EnemyDecisionMaker.ChooseCoverCell(options, 1, 2, null));
        }

        [Test]
        public void CoverSearchSteps_OnlyLookAtRequestedZone()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1, threats: 1, uncovered: 1, hitChance: 60), // bleue, à découvert
                Cell(1, 2, threats: 1, hitChance: 45)                // jaune, couverte
            };

            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseCoveredCell(options, 1, null), "Aucune case couverte en zone bleue.");
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseCoveredCell(options, 2, null));
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseBetterProtectedCell(options, 1, null), "La case bleue n'est pas moins exposée.");
        }

        [Test]
        public void ChooseCoverCell_WithoutAnyBetterCell_StaysAndShoots()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1, threats: 2, uncovered: 2, hitChance: 60),
                Cell(1, 2, threats: 1, uncovered: 1, hitChance: 60)
            };

            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseCoverCell(options, 2, 2, null));
        }

        [Test]
        public void ChooseCoverCell_PicksRandomlyBetweenNearlyEqualCells()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1, threats: 1, hitChance: 60),
                Cell(1, 1, threats: 1, hitChance: 57), // à moins de 5 points : presque aussi bonne
                Cell(2, 1, threats: 1, hitChance: 40)  // trop loin derrière : jamais choisie
            };

            // Tirage équitable : 1re candidate gardée (0), puis remplacée par la 2e (0 sur 2).
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseCoverCell(options, 2, 1, new QueuedRandomSource(0, 0)));
            // 1re gardée, puis 2e refusée (1 sur 2).
            Assert.AreEqual(0, EnemyDecisionMaker.ChooseCoverCell(options, 2, 1, new QueuedRandomSource(0, 1)));
        }

        [Test]
        public void ChooseAdvanceCell_PrefersCoveredCell_UnlessMuchCloser()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1, distance: 15f, coveredTowardNearest: true),
                Cell(1, 1, distance: 13f, coveredTowardNearest: false), // 2 m plus près, mais à découvert
                Cell(2, 2, distance: 8f, coveredTowardNearest: true)    // jaune : l'avancée se fait en zone bleue
            };
            Assert.AreEqual(0, EnemyDecisionMaker.ChooseAdvanceCell(options, 20f, null));

            options.Add(Cell(3, 1, distance: 10f, coveredTowardNearest: false)); // 5 m plus près : vaut le risque
            Assert.AreEqual(3, EnemyDecisionMaker.ChooseAdvanceCell(options, 20f, null));
        }

        [Test]
        public void ChooseAdvanceCell_UsesGivenSettings()
        {
            var options = new List<CellOption>
            {
                Cell(0, 1, distance: 15f, coveredTowardNearest: true),
                Cell(1, 1, distance: 13f, coveredTowardNearest: false)
            };
            var noPenalty = new EnemyDecisionSettings(5, 0.5f, 0f, 1f);

            Assert.AreEqual(0, EnemyDecisionMaker.ChooseAdvanceCell(options, 20f, null), "Réglages par défaut : pénalité de 3 m.");
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseAdvanceCell(options, 20f, null, noPenalty), "Sans pénalité : la plus proche.");
        }

        [Test]
        public void EnemyBehaviorData_DefaultsMatchValidatedRules()
        {
            var behavior = ScriptableObject.CreateInstance<EnemyBehaviorData>();
            try
            {
                EnemyDecisionSettings settings = behavior.DecisionSettings;
                Assert.AreEqual(65, behavior.Aim);
                Assert.AreEqual(EnemyDecisionSettings.Default.NearlyEqualHitChance, settings.NearlyEqualHitChance);
                Assert.AreEqual(EnemyDecisionSettings.Default.UncoveredAdvancePenalty, settings.UncoveredAdvancePenalty);
                Assert.AreEqual(EnemyDecisionSettings.Default.MinAdvanceProgress, settings.MinAdvanceProgress);
                Assert.AreEqual(EnemyDecisionSettings.Default.NearlyEqualAdvanceScore, settings.NearlyEqualAdvanceScore);
            }
            finally
            {
                Object.DestroyImmediate(behavior);
            }
        }

        [Test]
        public void ChooseAdvanceCell_WithoutProgress_ReturnsMinusOne()
        {
            var options = new List<CellOption> { Cell(0, 1, distance: 19.5f), Cell(1, 1, distance: 22f) };

            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseAdvanceCell(options, 20f, null));
        }

        // ------------------------------------------------------------------
        // TurnManager : phase ennemie déroulée par l'intelligence artificielle
        // ------------------------------------------------------------------

        private sealed class FakeEnemyPhaseRunner : IEnemyPhaseRunner
        {
            public int BeginCount { get; private set; }

            public void BeginEnemyPhase()
            {
                BeginCount++;
            }
        }

        [Test]
        public void EndTurn_HandsEnemyPhaseToRunner_UntilItCompletes()
        {
            TurnManager turns = Create<TurnManager>("TurnManager_Test");
            var runner = new FakeEnemyPhaseRunner();
            turns.SetEnemyPhaseRunner(runner);

            Assert.IsTrue(turns.EndTurn());
            Assert.AreEqual(1, runner.BeginCount, "L'intelligence artificielle doit recevoir la main une fois.");
            Assert.AreEqual(TurnPhase.Enemy, turns.Phase, "La phase ennemie dure jusqu'à ce que l'IA la termine.");

            turns.CompleteEnemyPhase();

            Assert.AreEqual(TurnPhase.Player, turns.Phase);
            Assert.AreEqual(2, turns.TurnNumber);
        }

        [Test]
        public void ClearEnemyPhaseRunner_IgnoresAnotherRunner()
        {
            TurnManager turns = Create<TurnManager>("TurnManager_Test");
            var registered = new FakeEnemyPhaseRunner();
            turns.SetEnemyPhaseRunner(registered);

            turns.ClearEnemyPhaseRunner(new FakeEnemyPhaseRunner()); // pas celui inscrit : sans effet
            turns.EndTurn();

            Assert.AreEqual(1, registered.BeginCount);
        }

        [Test]
        public void CompleteEnemyPhase_AfterMissionEnded_DoesNothing()
        {
            TurnManager turns = Create<TurnManager>("TurnManager_Test");
            turns.SetEnemyPhaseRunner(new FakeEnemyPhaseRunner());
            turns.EndTurn();
            turns.EndMission(); // dernier soldat éliminé pendant le tour ennemi

            turns.CompleteEnemyPhase();

            Assert.AreEqual(TurnPhase.MissionOver, turns.Phase);
            Assert.AreEqual(1, turns.TurnNumber);
        }

        // ------------------------------------------------------------------
        // Unit : élimination
        // ------------------------------------------------------------------

        [Test]
        public void MarkEliminated_AnnouncesEliminationOnce()
        {
            Unit unit = Create<Unit>("Unit_Test");
            int announcements = 0;
            unit.Eliminated += _ => announcements++;

            unit.MarkEliminated();
            unit.MarkEliminated();

            Assert.IsTrue(unit.IsEliminated);
            Assert.AreEqual(1, announcements);
        }
    }
}
