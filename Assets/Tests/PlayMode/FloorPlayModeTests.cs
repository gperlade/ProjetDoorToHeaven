using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Monter sur un toit à la souris (étape 77), avec une vraie souris simulée : le toit survolé reste là quand le soldat est
    /// près de l'échelle, l'échelle elle-même se clique, et Alt gauche montre l'autre étage.
    /// </summary>
    public sealed class FloorPlayModeTests : MissionPlayModeTestBase
    {
        private InputSettings.BackgroundBehavior background;
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;
        private Mouse mouse;
        private Keyboard keyboard;
        private UnitMoveController moves;
        private Camera view;

        [SetUp]
        public void AcceptSimulatedInput()
        {
            // Sans fenêtre active, Unity ignore la souris et le clavier : les appuis simulés sont acceptés pendant ces tests.
            background = InputSystem.settings.backgroundBehavior;
            editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void RestoreInput()
        {
            MissionMapBuilder.SiteOverrideForTests = null;
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
        }

        [UnityTest]
        public IEnumerator Roof_CanBeClimbedWithTheMouse()
        {
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return StartMission(MissionType.Elimination, 5150);
            RemoveEnemies(1);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            view = Camera.main;
            moves = Object.FindAnyObjectByType<UnitMoveController>();
            MapStructure house = null;
            foreach (MapStructure structure in builder.Layout.Structures)
            {
                house = structure.HasLadder ? structure : house;
            }
            Assert.IsNotNull(house, "aucune maison avec une échelle");
            (int dx, int dz) = MapLayout.GetOffset(house.LadderSide);
            var foot = new GridPosition(house.LadderCell.x, house.LadderCell.y);
            var top = new GridPosition(foot.X + dx, foot.Z + dz, 1);
            var roofCell = new GridPosition(top.X + dx, top.Z + dz, 1);

            // 1. Au pied de l'échelle : le toit survolé reste affiché, et le clic droit y fait monter le soldat.
            Unit soldier = SquadUnits()[0];
            selection.Select(soldier);
            Assert.IsTrue(soldier.PlaceAt(foot));
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return RefreshArea(soldier);
            yield return PointAt(grid.GridToWorld(roofCell));
            Assert.IsFalse(RoofSection.IsCellHidden(roofCell), "le toit ne doit pas s'effacer sous la souris");
            Assert.AreEqual(roofCell, PreviewEnd());

            // 2. Alt gauche : l'autre étage, donc l'intérieur.
            Press(Key.LeftAlt);
            yield return Frames();
            Assert.IsTrue(RoofSection.IsCellHidden(roofCell));
            Press();
            yield return Frames();
            Assert.IsFalse(RoofSection.IsCellHidden(roofCell));

            // 3. La souris sur l'échelle, vue de dehors : le trajet mène en haut.
            yield return LookAt((grid.GridToWorld(foot) + grid.GridToWorld(top)) / 2f, new Vector3(-dx, 0.6f, -dz));
            Assert.AreEqual(top, PreviewEnd(), "clic sur l'échelle");

            yield return PointAt(grid.GridToWorld(roofCell));
            yield return RightClick();
            yield return WaitUntil(() => !moves.IsAnyUnitMoving && soldier.GridPosition.Level == 1, "le soldat n'est pas monté");
            Assert.AreEqual(roofCell, soldier.GridPosition);
            Assert.AreEqual(grid.GridToWorld(roofCell).y, soldier.transform.position.y, 0.05f);

            // 4. Depuis le toit : l'échelle ramène en bas.
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return RefreshArea(soldier);
            yield return LookAt((grid.GridToWorld(foot) + grid.GridToWorld(top)) / 2f, new Vector3(-dx, 0.6f, -dz));
            Assert.AreEqual(foot, PreviewEnd(), "l'échelle descend");
        }

        [UnityTest]
        public IEnumerator Interior_OpensForASoldierAtTheDoor_AndTheHintNamesTheFloor()
        {
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return StartMission(MissionType.Elimination, 5150);
            RemoveEnemies(1);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            view = Camera.main;
            moves = Object.FindAnyObjectByType<UnitMoveController>();
            Unit soldier = SquadUnits()[0];
            selection.Select(soldier);

            // Une maison avec une échelle, et le pas de sa porte plus près de l'intérieur que du toit.
            MapStructure house = null;
            GridPosition doorstep = default;
            foreach (MapStructure structure in builder.Layout.Structures)
            {
                if (!structure.HasLadder || house != null)
                {
                    continue;
                }
                foreach (Vector2Int cell in structure.Area.allPositionsWithin)
                {
                    foreach (CardinalDirection side in new[] { CardinalDirection.North, CardinalDirection.East, CardinalDirection.South, CardinalDirection.West })
                    {
                        (int dx, int dz) = MapLayout.GetOffset(side);
                        var outside = new GridPosition(cell.x + dx, cell.y + dz);
                        if (builder.Layout.GetEdge(cell.x, cell.y, side).Kind == EdgeKind.Door && !structure.Contains(outside.X, outside.Z)
                            && grid.GetCell(outside).IsWalkable && !grid.GetCell(outside).IsOccupied)
                        {
                            house = structure;
                            doorstep = outside;
                        }
                    }
                }
            }
            Assert.IsNotNull(house);
            Assert.IsTrue(soldier.PlaceAt(doorstep));
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return RefreshArea(soldier);
            var above = new GridPosition(house.Area.xMin + 1, house.Area.yMin + 1, 1);
            yield return PointAt(grid.GridToWorld(above));
            Assert.IsTrue(RoofSection.IsCellHidden(above), "près de la porte, le toit s'efface comme avant");
            Text hint = GameObject.Find("FloorHint").GetComponent<Text>();
            var controller = Object.FindAnyObjectByType<RoofVisibilityController>();
            Assert.AreEqual(controller.HasFloorChoice, hint.enabled);
            if (controller.HasFloorChoice)
            {
                Assert.AreEqual(FloorHintHud.InteriorText, hint.text);
            }
            Press(Key.LeftAlt);
            yield return Frames();
            Assert.IsFalse(RoofSection.IsCellHidden(above), "Alt gauche : le toit revient");
            Press();
        }

        private GridPosition PreviewEnd()
        {
            Assert.Greater(moves.PreviewPath.Count, 1, "aucun trajet proposé sous la souris");
            return moves.PreviewPath[moves.PreviewPath.Count - 1];
        }

        /// <summary>La zone accessible suit la sélection : on en change pour qu'elle soit recalculée depuis la nouvelle case.</summary>
        private IEnumerator RefreshArea(Unit soldier)
        {
            selection.Select(SquadUnits()[1]);
            yield return null;
            selection.Select(soldier);
            yield return Frames();
        }

        /// <summary>Caméra inclinée comme en jeu, ce point au centre de l'écran, et la souris dessus.</summary>
        private IEnumerator PointAt(Vector3 point) => LookAt(point, new Vector3(0f, 1.2f, -1f));

        private IEnumerator LookAt(Vector3 point, Vector3 from)
        {
            Vector3 eye = point + from.normalized * 12f;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(point - eye));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = view.WorldToScreenPoint(point) });
            yield return Frames();
        }

        private IEnumerator RightClick()
        {
            Vector2 position = mouse.position.ReadValue();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Right));
            yield return Frames();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return Frames();
        }

        private void Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        }

        private static IEnumerator Frames()
        {
            for (int i = 0; i < 4; i++)
            {
                yield return null;
            }
        }
    }
}
