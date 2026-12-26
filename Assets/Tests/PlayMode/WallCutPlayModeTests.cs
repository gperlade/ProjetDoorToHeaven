using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Murs qui s'abaissent (étape 78), dans une vraie mission : devant un soldat dans une maison ou derrière elle.</summary>
    public sealed class WallCutPlayModeTests : MissionPlayModeTestBase
    {
        [TearDown]
        public void ResetSite()
        {
            MissionMapBuilder.SiteOverrideForTests = null;
        }

        [UnityTest]
        public IEnumerator Walls_InFrontOfASoldier_AreLowered_WithoutChangingTheRules()
        {
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return StartMission(MissionType.Elimination, 5150);
            RemoveEnemies(1);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            WallVisibilityController walls = Object.FindAnyObjectByType<WallVisibilityController>();
            Assert.IsNotNull(walls);
            Assert.Greater(WallSection.ActiveWalls.Count, 30);

            // Une maison où un soldat peut se tenir contre le mur sud, celui du côté de la caméra.
            Unit soldier = SquadUnits()[0];
            int index = -1;
            GridPosition inside = default, behind = default;
            for (int i = 0; i < builder.Layout.Structures.Count && index < 0; i++)
            {
                RectInt area = builder.Layout.Structures[i].Area;
                inside = new GridPosition(area.xMin + 1, area.yMin);
                behind = new GridPosition(area.xMin + 1, area.yMax);
                index = builder.Layout.Structures[i].Roof == RoofKind.Flat && IsFree(inside) && IsFree(behind) ? i : -1;
            }
            Assert.GreaterOrEqual(index, 0, "aucune maison ne convient");
            RectInt house = builder.Layout.Structures[index].Area;

            Assert.IsTrue(soldier.PlaceAt(inside));
            LookFromSouth(soldier);
            yield return null; // le toit s'efface
            yield return null;
            walls.Refresh();
            int lowered = 0;
            foreach (WallSection wall in WallsOf(index))
            {
                bool isSouth = Mathf.Abs(wall.transform.position.z - house.yMin) < 0.01f;
                bool isNorth = Mathf.Abs(wall.transform.position.z - house.yMax) < 0.01f;
                if (isSouth)
                {
                    Assert.IsTrue(wall.IsCut, $"{wall.name} : la façade cache l'intérieur");
                    lowered++;
                }
                if (isNorth)
                {
                    Assert.IsFalse(wall.IsCut, $"{wall.name} : le mur du fond ne gêne pas");
                }
            }
            Assert.GreaterOrEqual(lowered, house.width);
            foreach (WallSection wall in WallSection.ActiveWalls)
            {
                if (!wall.IsCut)
                {
                    continue;
                }
                foreach (Renderer part in wall.GetComponentsInChildren<Renderer>())
                {
                    Assert.AreEqual(part.name == "Stub" ? ShadowCastingMode.Off : ShadowCastingMode.ShadowsOnly, part.shadowCastingMode, wall.name);
                }
                foreach (Collider part in wall.GetComponentsInChildren<Collider>())
                {
                    Assert.IsTrue(part.enabled, "un mur abaissé arrête toujours la vue et le passage");
                }
            }

            // Derrière la maison : son toit et le mur du fond s'effacent aussi.
            Assert.IsTrue(soldier.PlaceAt(behind));
            LookFromSouth(soldier);
            yield return null;
            yield return null;
            walls.Refresh();
            Assert.IsTrue(RoofSection.IsCellHidden(new GridPosition(inside.X, house.yMax - 1, 1)), "le toit cache le soldat");
            Assert.IsTrue(WallsOf(index).Exists(wall => wall.IsCut && Mathf.Abs(wall.transform.position.z - house.yMax) < 0.01f));

            // Vue de l'autre côté : la maison ne gêne plus, tout se relève.
            LookFrom(soldier, Vector3.forward);
            yield return null;
            yield return null;
            walls.Refresh();
            Assert.IsFalse(RoofSection.IsCellHidden(new GridPosition(inside.X, house.yMax - 1, 1)));
            Assert.IsFalse(WallsOf(index).Exists(wall => wall.IsCut), "plus rien à dégager");
        }

        private bool IsFree(GridPosition cell)
        {
            return grid.IsInside(cell) && grid.GetCell(cell).IsWalkable && !grid.GetCell(cell).IsOccupied;
        }

        private static List<WallSection> WallsOf(int building)
        {
            var found = new List<WallSection>();
            foreach (WallSection wall in WallSection.ActiveWalls)
            {
                if (wall.Building == building && wall.Neighbours == null)
                {
                    found.Add(wall);
                }
            }
            return found;
        }

        private static void LookFromSouth(Unit unit) => LookFrom(unit, Vector3.back);

        /// <summary>Caméra à 16 m du soldat, inclinée de 50 degrés comme en jeu.</summary>
        private static void LookFrom(Unit unit, Vector3 side)
        {
            Vector3 target = unit.transform.position;
            Vector3 eye = target + (side * Mathf.Cos(50f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(50f * Mathf.Deg2Rad)) * 16f;
            Camera.main.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
        }
    }
}
