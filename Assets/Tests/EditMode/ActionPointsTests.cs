using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorToHeaven.Tests
{
    /// <summary>Tests des points d'action (ActionPoints) et des tours (TurnManager).</summary>
    public sealed class ActionPointsTests
    {
        // ------------------------------------------------------------------
        // ActionPoints
        // ------------------------------------------------------------------

        [Test]
        public void NewActionPoints_StartFull()
        {
            var points = new ActionPoints(2);

            Assert.AreEqual(2, points.Max);
            Assert.AreEqual(2, points.Current);
        }

        [Test]
        public void TrySpend_WithEnoughPoints_RemovesThem()
        {
            var points = new ActionPoints(2);

            Assert.IsTrue(points.TrySpend(1));
            Assert.AreEqual(1, points.Current);
            Assert.IsTrue(points.TrySpend(1));
            Assert.AreEqual(0, points.Current);
        }

        [Test]
        public void TrySpend_Sprint_UsesBothPoints()
        {
            var points = new ActionPoints(2);

            Assert.IsTrue(points.TrySpend(2));
            Assert.AreEqual(0, points.Current);
        }

        [Test]
        public void TrySpend_WithoutEnoughPoints_IsRefusedAndChangesNothing()
        {
            var points = new ActionPoints(2);
            points.TrySpend(1);

            Assert.IsFalse(points.CanSpend(2));
            Assert.IsFalse(points.TrySpend(2), "Un sprint (2 points) est impossible avec 1 seul point.");
            Assert.AreEqual(1, points.Current, "Une dépense refusée ne doit rien retirer.");
        }

        [Test]
        public void TrySpend_NeverGoesBelowZero()
        {
            var points = new ActionPoints(2);
            points.TrySpend(2);

            Assert.IsFalse(points.TrySpend(1));
            Assert.AreEqual(0, points.Current);
        }

        [Test]
        public void TrySpend_ZeroOrNegativeAmount_IsRefused()
        {
            var points = new ActionPoints(2);

            Assert.IsFalse(points.TrySpend(0));
            Assert.IsFalse(points.TrySpend(-1));
            Assert.AreEqual(2, points.Current);
        }

        [Test]
        public void Refill_RestoresMaximum()
        {
            var points = new ActionPoints(2);
            points.TrySpend(2);

            Assert.IsTrue(points.Refill(), "Le rechargement doit signaler un changement.");
            Assert.AreEqual(2, points.Current);
            Assert.IsFalse(points.Refill(), "Déjà au maximum : aucun changement.");
        }

        [Test]
        public void SpendAll_EmptiesPoints_AndSignalsChangeOnlyOnce()
        {
            var points = new ActionPoints(2);

            Assert.IsTrue(points.SpendAll(), "Vider des points restants doit signaler un changement.");
            Assert.AreEqual(0, points.Current);
            Assert.IsFalse(points.SpendAll(), "Déjà à zéro : aucun changement.");
        }

        [Test]
        public void NegativeMaximum_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ActionPoints(-1));
        }

        // ------------------------------------------------------------------
        // TurnManager
        // ------------------------------------------------------------------

        private sealed class FakeBlocker : ITurnEndBlocker
        {
            public bool IsBlockingTurnEnd { get; set; }
        }

        private GameObject turnObject;

        [TearDown]
        public void TearDown()
        {
            if (turnObject != null)
            {
                Object.DestroyImmediate(turnObject);
            }
        }

        private TurnManager CreateTurnManager()
        {
            turnObject = new GameObject("TurnManager_Test");
            return turnObject.AddComponent<TurnManager>();
        }

        [Test]
        public void TurnManager_StartsAtTurnOne()
        {
            Assert.AreEqual(1, CreateTurnManager().TurnNumber);
        }

        [Test]
        public void EndTurn_StartsEnemyPhase_ThenNextPlayerTurn()
        {
            TurnManager turns = CreateTurnManager();
            int announcedTurn = 0;
            TurnPhase lastPhase = TurnPhase.Player;
            turns.TurnStarted += number => announcedTurn = number;
            turns.PhaseChanged += phase => lastPhase = phase;

            Assert.IsTrue(turns.EndTurn());
            Assert.AreEqual(TurnPhase.Enemy, turns.Phase);
            Assert.AreEqual(TurnPhase.Enemy, lastPhase);
            Assert.IsFalse(turns.IsPlayerTurn);
            Assert.AreEqual(1, turns.TurnNumber, "Le numéro change au début du tour suivant du joueur.");
            Assert.AreEqual(0, announcedTurn);

            turns.CompleteEnemyPhase();
            Assert.AreEqual(TurnPhase.Player, turns.Phase);
            Assert.AreEqual(TurnPhase.Player, lastPhase);
            Assert.AreEqual(2, turns.TurnNumber);
            Assert.AreEqual(2, announcedTurn);
        }

        [Test]
        public void EndTurn_IsRefusedDuringEnemyPhase()
        {
            TurnManager turns = CreateTurnManager();
            turns.EndTurn();

            Assert.IsFalse(turns.CanEndTurn);
            Assert.IsFalse(turns.EndTurn());
            Assert.AreEqual(TurnPhase.Enemy, turns.Phase);
        }

        [Test]
        public void EndMission_StopsTurns()
        {
            TurnManager turns = CreateTurnManager();
            int phaseChanges = 0;
            turns.PhaseChanged += _ => phaseChanges++;

            turns.EndMission();
            turns.EndMission(); // second appel : ignoré

            Assert.AreEqual(TurnPhase.MissionOver, turns.Phase);
            Assert.AreEqual(1, phaseChanges, "La fin de mission ne doit être annoncée qu'une fois.");
            Assert.IsFalse(turns.CanEndTurn);
            Assert.IsFalse(turns.EndTurn(), "Plus de fin de tour une fois la mission terminée.");
        }

        [Test]
        public void CompleteEnemyPhase_OutsideEnemyPhase_DoesNothing()
        {
            TurnManager turns = CreateTurnManager();
            turns.CompleteEnemyPhase();

            Assert.AreEqual(1, turns.TurnNumber);
            Assert.AreEqual(TurnPhase.Player, turns.Phase);
        }

        [Test]
        public void EndTurn_IsRefusedWhileBlocked()
        {
            TurnManager turns = CreateTurnManager();
            var blocker = new FakeBlocker { IsBlockingTurnEnd = true };
            turns.RegisterBlocker(blocker);
            bool announced = false;
            turns.TurnStarted += _ => announced = true;

            Assert.IsFalse(turns.CanEndTurn);
            Assert.IsFalse(turns.EndTurn());
            Assert.AreEqual(1, turns.TurnNumber);
            Assert.IsFalse(announced);

            blocker.IsBlockingTurnEnd = false;
            Assert.IsTrue(turns.EndTurn(), "Une fois le blocage levé, le tour peut finir.");
            Assert.AreEqual(TurnPhase.Enemy, turns.Phase);
        }

        [Test]
        public void UnregisteredBlocker_NoLongerBlocks()
        {
            TurnManager turns = CreateTurnManager();
            var blocker = new FakeBlocker { IsBlockingTurnEnd = true };
            turns.RegisterBlocker(blocker);
            turns.UnregisterBlocker(blocker);

            Assert.IsTrue(turns.CanEndTurn);
        }
    }
}
