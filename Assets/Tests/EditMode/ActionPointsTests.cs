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
        public void EndTurn_IncrementsTurnAndAnnouncesIt()
        {
            TurnManager turns = CreateTurnManager();
            int announcedTurn = 0;
            turns.TurnStarted += number => announcedTurn = number;

            Assert.IsTrue(turns.EndTurn());
            Assert.AreEqual(2, turns.TurnNumber);
            Assert.AreEqual(2, announcedTurn);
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
            Assert.AreEqual(2, turns.TurnNumber);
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
