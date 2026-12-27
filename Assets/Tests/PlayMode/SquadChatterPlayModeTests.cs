using System.Collections;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Répliques des soldats en mission (étape 135).</summary>
    public sealed class SquadChatterPlayModeTests : MissionPlayModeTestBase
    {
        [TearDown]
        public void RestoreOption() => GameOptionsStore.Current.squadLines = true;

        [UnityTest]
        public IEnumerator SoldierDown_IsCalledOut_NextToATile_ThenRescuedSpeaks()
        {
            GameOptionsStore.Current.squadLines = true;
            yield return StartMission(MissionType.Elimination, 4242, 1);
            var chatter = Object.FindAnyObjectByType<SquadChatter>();
            Unit soldier = SquadUnits()[1];
            soldier.GetComponent<Health>().TakeDamage(99);
            yield return null;
            Assert.IsTrue(soldier.IsDowned);
            Assert.AreEqual("down", chatter.LastKey);
            StringAssert.Contains(SquadTileStatus.FormatName(soldier.DisplayName), chatter.LastText);
            Unit speaker = chatter.Queue.Current.Speaker;
            Assert.AreNotEqual(soldier, speaker);
            Assert.IsTrue(chatter.Bubble.gameObject.activeSelf, "dit tout de suite");

            // La bulle est à droite de la vignette de celui qui parle, à sa hauteur.
            var tile = new Vector3[4];
            var bubble = new Vector3[4];
            Object.FindAnyObjectByType<SquadListHud>().FindTile(speaker).GetWorldCorners(tile);
            chatter.Bubble.GetWorldCorners(bubble);
            Assert.Greater(bubble[0].x, tile[2].x);
            Assert.AreEqual((tile[0].y + tile[1].y) * 0.5f, (bubble[0].y + bubble[1].y) * 0.5f, 1f);

            Assert.IsTrue(soldier.GetComponent<UnitDowned>().Rescue(3, speaker));
            Assert.AreEqual("rescued", chatter.LastKey);

            // Réglage coupé : plus rien.
            GameOptionsStore.Current.squadLines = false;
            SquadUnits()[2].GetComponent<Health>().TakeDamage(99);
            Assert.AreEqual("rescued", chatter.LastKey);
        }

        [UnityTest]
        public IEnumerator NewEnemy_IsReportedOnce()
        {
            GameOptionsStore.Current.squadLines = true;
            yield return StartMission(MissionType.Elimination, 4242, 1);
            RemoveEnemies(1);
            var chatter = Object.FindAnyObjectByType<SquadChatter>();
            var vision = Object.FindAnyObjectByType<DoorToHeaven.Vision.SquadVision>();
            Unit enemy = LastEnemy();
            SetType(enemy, "unas");
            var lane = FindOpenLane(8);
            Assert.IsTrue(SquadUnits()[0].PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[7]));
            vision.Refresh();
            yield return null;
            Assert.AreEqual("contact.unas", chatter.LastKey);
            yield return new WaitForSecondsRealtime(0.1f);
            chatter.Queue.Clear();
            string said = chatter.LastText;
            enemy.GetComponent<DoorToHeaven.Vision.UnitVisibility>().SetVisible(false);
            vision.Refresh();
            yield return null;
            Assert.AreEqual(said, chatter.LastText, "une fois par mission");
            Assert.IsNull(chatter.Queue.Current);
        }
    }
}
