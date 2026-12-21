using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Core;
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
        public void ChooseTarget_WithoutTarget_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseTarget(new List<TargetOption>()));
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
