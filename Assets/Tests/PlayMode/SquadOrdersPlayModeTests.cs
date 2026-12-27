using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Ordres de groupe en mode Play (étape 136) : avancer ensemble, s'arrêter au contact, vigilance pour tous.</summary>
    public sealed class SquadOrdersPlayModeTests : PointerPlayModeTestBase
    {
        private SquadMoveController group;

        /// <summary>Une escouade sans ennemi en vue ; le dernier ennemi est loin, au bout de la carte.</summary>
        private IEnumerator StartQuietMission()
        {
            yield return StartMission(MissionType.Elimination, 5170, 1, plan => plan.site = SiteKind.None);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            view = Camera.main;
            moves = Object.FindAnyObjectByType<UnitMoveController>();
            RemoveEnemies(1);
            LastEnemy().GetComponent<UnitVisibility>().SetVisible(false);
            foreach (Unit soldier in SquadUnits())
            {
                soldier.GetComponent<UnitActionPoints>().Refill();
            }
            group = Object.FindAnyObjectByType<SquadMoveController>();
            yield return Frames();
            Assume.That(group.GetBlock(), Is.EqualTo(SquadMoveBlock.None), "un ennemi est en vue du point de départ");
        }

        private static int Distance(GridPosition a, GridPosition b) => Mathf.Max(Mathf.Abs(a.X - b.X), Mathf.Abs(a.Z - b.Z));

        [UnityTest]
        public IEnumerator Group_MovesTogether_WithOneClick()
        {
            yield return StartQuietMission();
            Unit first = SquadUnits()[0];
            yield return RefreshArea(first);
            Assert.IsNotNull(moves.CurrentArea);
            GridPosition target = first.GridPosition;
            foreach (GridPosition cell in moves.CurrentArea.ReachableCells)
            {
                if (moves.CurrentArea.GetDistance(cell) == 6 && !grid.HasUpperLevel(cell.X, cell.Z))
                {
                    target = cell;
                }
            }

            Press(Key.G);
            yield return Frames();
            Press();
            yield return Frames();
            Assert.IsTrue(group.IsActive);
            Assert.IsNull(moves.CurrentArea, "la zone du soldat laisse la place aux repères");
            yield return PointAt(grid.GridToWorld(target));
            var hud = Object.FindAnyObjectByType<SquadOrdersHud>();
            Assert.Greater(hud.ShownMarkers, 1);

            yield return RightClick();
            Assert.IsTrue(group.IsRunning);
            Assert.IsFalse(turns.CanEndTurn, "le tour ne finit pas pendant qu'ils avancent");
            yield return WaitUntil(() => !group.IsRunning, "le groupe n'arrive pas");
            var cells = new HashSet<GridPosition>();
            int near = 0;
            foreach (Unit soldier in SquadUnits())
            {
                Assert.IsTrue(cells.Add(soldier.GridPosition));
                Assert.AreEqual(1f, soldier.GetComponent<UnitMovement>().SpeedFactor, "vitesse rendue");
                near += Distance(soldier.GridPosition, target) <= 4 ? 1 : 0;
            }
            Assert.GreaterOrEqual(near, SquadUnits().Count - 1);

            // Échap arrête sans ouvrir le menu, et la zone du soldat revient.
            selection.SelectNextReady();
            Press(Key.Escape);
            yield return Frames();
            Press();
            yield return Frames();
            Assert.IsFalse(group.IsActive);
            Assert.IsFalse(Object.FindAnyObjectByType<PauseMenuHud>().IsOpen);
        }

        [UnityTest]
        public IEnumerator AnEnemyInView_StopsTheOthers()
        {
            yield return StartQuietMission();
            Assert.IsTrue(group.Toggle());
            yield return null;
            GridPosition target = LastEnemy().GridPosition;
            Assert.IsTrue(group.Go(target));
            yield return null;
            int started = CountStarted();
            Assert.AreEqual(1, started, "l'un après l'autre");
            LastEnemy().GetComponent<UnitVisibility>().SetVisible(true); // il apparaît pendant le premier trajet
            var vision = Object.FindAnyObjectByType<SquadVision>();
            vision.enabled = false;
            yield return WaitUntil(() =>
            {
                LastEnemy().GetComponent<UnitVisibility>().SetVisible(true);
                return !group.IsRunning;
            }, "le groupe ne s'arrête pas");
            Assert.AreEqual(1, CountStarted());
            Assert.IsFalse(group.IsActive);
            Assert.AreEqual(SquadMoveBlock.EnemyInView, group.GetBlock());
            Assert.IsFalse(group.Toggle(), "impossible avec un ennemi en vue");
        }

        private int CountStarted()
        {
            int count = 0;
            foreach (Unit soldier in SquadUnits())
            {
                var points = soldier.GetComponent<UnitActionPoints>();
                count += points.Current < points.Max ? 1 : 0;
            }
            return count;
        }

        [UnityTest]
        public IEnumerator WatchAll_NeedsTwoPresses()
        {
            yield return StartQuietMission();
            Assert.IsTrue(group.Toggle());
            var hud = Object.FindAnyObjectByType<SquadOrdersHud>();
            var overwatch = Object.FindAnyObjectByType<OverwatchController>();
            Assert.IsTrue(overwatch.CanWatchAll);
            hud.RequestWatchAll();
            yield return Frames();
            foreach (Unit soldier in SquadUnits())
            {
                Assert.IsFalse(soldier.GetComponent<UnitOverwatch>().IsActive, "un seul appui ne dépense rien");
            }
            StringAssert.Contains("CONFIRMER", hud.WatchButton.GetComponentInChildren<UnityEngine.UI.Text>().text);
            hud.RequestWatchAll();
            yield return Frames();
            foreach (Unit soldier in SquadUnits())
            {
                Assert.IsTrue(soldier.GetComponent<UnitOverwatch>().IsActive);
                Assert.AreEqual(0, soldier.GetComponent<UnitActionPoints>().Current);
            }
            Assert.IsFalse(overwatch.CanWatchAll);
            Assert.IsFalse(group.IsActive, "plus personne ne peut bouger");
            Assert.IsFalse(hud.WatchButton.interactable);
        }
    }
}
