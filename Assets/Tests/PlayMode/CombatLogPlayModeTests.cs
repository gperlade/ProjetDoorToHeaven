using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Journal du combat en mode Play (étape 128) : bouton, tir écrit avec ses noms et sa chance, fermeture à la fin de la mission.</summary>
    public sealed class CombatLogPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Log_TellsTheShots_AndClosesWithTheMission()
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            var hud = Object.FindAnyObjectByType<CombatLogHud>();
            Assert.IsFalse(hud.IsOpen);
            Assert.AreEqual(0, CombatLog.Lines.Count, "page blanche au début");
            GameObject.Find("CombatLogButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(hud.IsOpen);
            yield return null;
            StringAssert.Contains("Rien à raconter", GameObject.Find("CombatLogText").GetComponent<Text>().text);

            RemoveEnemies(2);
            List<GridPosition> lane = FindOpenLane(9);
            Unit soldier = SquadUnits()[0], enemy = Enemies()[0];
            Assert.IsTrue(soldier.PlaceAt(lane[0]) && enemy.PlaceAt(lane[4]));
            enemy.GetComponent<Health>().SetMaxHealth(30);
            Object.FindAnyObjectByType<DoorToHeaven.Vision.SquadVision>().Refresh();
            selection.Select(soldier);
            yield return null;
            var aim = Object.FindAnyObjectByType<TargetingController>();
            Assert.IsTrue(aim.TryStartAiming() && aim.SelectTarget(enemy));
            aim.ConfirmForTests();
            yield return WaitUntil(() => turns.CanEndTurn && CombatLog.Lines.Count >= 2, "aucune ligne après le tir");
            Assert.AreEqual(CombatLog.FormatTitle(1, true), CombatLog.Lines[0]);
            string arrow = $"{CombatLog.Name(soldier)} → {CombatLog.Name(enemy)} (";
            Assert.IsTrue(CombatLog.Lines.Any(line => line.StartsWith(arrow) && line.Contains(" %) : ")), CombatLog.Format());
            yield return null;
            StringAssert.Contains(soldier.DisplayName, GameObject.Find("CombatLogText").GetComponent<Text>().text);

            // Fin de la mission : la place est au bilan, et le journal dit qui est tombé.
            foreach (Unit member in SquadUnits().ToList())
            {
                Down(member);
            }
            yield return WaitUntil(() => !hud.IsOpen, "journal resté ouvert après la mission");
            StringAssert.Contains($"{CombatLog.Name(soldier)} est perdu", CombatLog.Format());
        }
    }
}
