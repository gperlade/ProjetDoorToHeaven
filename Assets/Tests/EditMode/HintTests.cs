using System;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Info-bulles (étape 152) : place de la bulle, textes et raisons d'un bouton grisé.</summary>
    public sealed class HintTests
    {
        private static readonly Rect Screen = new Rect(-960f, -540f, 1920f, 1080f);
        private GameObject soldier;

        [TearDown]
        public void Clean()
        {
            if (soldier != null)
            {
                UnityEngine.Object.DestroyImmediate(soldier);
            }
        }

        [Test]
        public void TheBubble_StaysAboveItsButton_AndInsideTheScreen()
        {
            var size = new Vector2(400f, 120f);
            Vector2 middle = HoverTipBubble.Place(new Rect(-60f, -500f, 120f, 60f), size, Screen);
            Assert.AreEqual(0f, middle.x, 0.01f);
            Assert.AreEqual(-440f + 8f + 60f, middle.y, 0.01f, "au-dessus");
            Assert.AreEqual(500f - 8f - 60f, HoverTipBubble.Place(new Rect(-60f, 500f, 120f, 30f), size, Screen).y, 0.01f, "pas la place en haut : dessous");
            Assert.AreEqual(new Vector2(-860f + 8f + 200f, 300f), HoverTipBubble.Place(new Rect(-940f, 270f, 80f, 60f), size, Screen, true), "à droite d'une vignette");

            foreach (Vector2 corner in new[] { new Vector2(-960f, -540f), new Vector2(900f, -540f), new Vector2(-960f, 500f), new Vector2(900f, 500f) })
            {
                Vector2 center = HoverTipBubble.Place(new Rect(corner, new Vector2(60f, 40f)), size, Screen);
                Assert.IsTrue(Screen.Contains(center - size * 0.5f) && Screen.Contains(center + size * 0.5f), corner.ToString());
            }
        }

        [Test]
        public void AGreyButton_SaysWhy()
        {
            Assert.AreEqual(ActionHints.NotYourTurn, ActionHints.GetCommonReason(null, false, TacticalMode.Move, null));
            Assert.AreEqual(ActionHints.OtherAction, ActionHints.GetCommonReason(null, true, TacticalMode.Aim, null));
            Assert.AreEqual(ActionHints.NoSoldier, ActionHints.GetCommonReason(null, true, TacticalMode.Move, null));

            soldier = new GameObject("Soldat", typeof(Unit), typeof(UnitActionPoints));
            Unit unit = soldier.GetComponent<Unit>();
            var points = soldier.GetComponent<UnitActionPoints>();
            points.Refill();
            Assert.IsEmpty(ActionHints.GetPointsReason(unit, 1));
            Assert.IsEmpty(ActionHints.GetPointsReason(unit, 2));
            Assert.IsTrue(points.TrySpend(1));
            Assert.AreEqual("il faut 2 points d'action, il lui en reste 1.", ActionHints.GetPointsReason(unit, 2));
            Assert.IsTrue(points.TrySpend(1));
            Assert.AreEqual(ActionHints.NoPoints, ActionHints.GetPointsReason(unit, 1));
            Assert.IsEmpty(ActionHints.GetPointsReason(unit, 0), "gratuit");
            Assert.AreEqual("il n'a pas d'arme.", ActionHints.GetShotReason(unit, 1));
            Assert.AreEqual("il n'en a plus.", ActionHints.GetGrenadeReason(unit, GrenadeData.Default, 0, false));

            foreach (SquadMoveBlock block in Enum.GetValues(typeof(SquadMoveBlock)))
            {
                Assert.AreEqual(block == SquadMoveBlock.None, ActionHints.GetGroupReason(block).Length == 0, block.ToString());
            }
        }

        [Test]
        public void Texts_HaveNoRawKey_AndTheReasonComesLast()
        {
            string text = ActionHints.FormatShot(2, ActionHints.EmptyWeapon);
            StringAssert.StartsWith("<b>TIRER (", text);
            StringAssert.Contains("Coût : 2 points d'action.", text);
            StringAssert.EndsWith("Impossible : son arme est vide.</color>", text);
            foreach (string sample in new[]
            {
                text, ActionHints.FormatOverwatch(string.Empty), ActionHints.FormatHunker(string.Empty), ActionHints.FormatReload(0, string.Empty),
                ActionHints.FormatGrenade(GrenadeData.Default, string.Empty), ActionHints.FormatMelee(string.Empty), ActionHints.FormatStabilize(string.Empty),
                ActionHints.FormatSwap("Beretta", string.Empty), ActionHints.FormatGroup(string.Empty), ActionHints.FormatWatchAll(string.Empty),
                ActionHints.FormatAirSupport(AirSupportPhase.Ready, string.Empty), ActionHints.FormatEndTurn(3), ActionHints.FormatEndTurn(0, 2)
            })
            {
                StringAssert.DoesNotContain("{", sample);
                StringAssert.DoesNotContain("..", sample);
            }
            StringAssert.Contains("1 soldat est à découvert.", ActionHints.FormatEndTurn(0, 1));
            StringAssert.DoesNotContain("découvert", ActionHints.FormatEndTurn(2));
            StringAssert.Contains("Gratuit.", ActionHints.FormatReload(0, string.Empty));
            StringAssert.Contains("déjà en route", ActionHints.FormatAirSupport(AirSupportPhase.Called, string.Empty));
            foreach (SquadTileStatus.State state in Enum.GetValues(typeof(SquadTileStatus.State)))
            {
                Assert.AreEqual(state == SquadTileStatus.State.None, ActionHints.FormatState(state).Length == 0, state.ToString());
            }
        }
    }
}
