using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Murs ouverts par une explosion (étape 121) : assez forte, et au pied du mur.</summary>
    public sealed class BreachPlayModeTests : MissionPlayModeTestBase
    {
        private GrenadeThrower explosives;
        private DestructibleCover wall;
        private GridPosition inside;
        private GridPosition outside;

        [TearDown]
        public void ResetSite()
        {
            MissionMapBuilder.SiteOverrideForTests = null;
        }

        /// <summary>
        /// Le mur plein d'une maison, avec une case libre de chaque côté. needsThrower : il faut aussi la place d'un lanceur, à deux cases
        /// en face (Unity ne donne pas toujours les murs dans le même ordre : le premier venu ne convient pas forcément).
        /// </summary>
        private void FindWall(int strength, bool needsThrower = false)
        {
            wall = null;
            foreach (DestructibleCover piece in Object.FindObjectsByType<DestructibleCover>())
            {
                if (piece.Strength != strength || !piece.TryGetComponent(out EdgeBarrier barrier) || (strength == DestructibleCover.WallStrength) != (barrier.Kind == EdgeKind.Wall))
                {
                    continue;
                }
                Vector3 middle = piece.transform.position + Vector3.up * 0.1f;
                inside = grid.WorldToGrid(middle + piece.transform.forward * 0.5f);
                outside = grid.WorldToGrid(middle - piece.transform.forward * 0.5f);
                if (IsFree(inside) && IsFree(outside) && inside.Level == 0 && outside.Level == 0
                    && Mathf.Abs(grid.GetCell(inside).SurfaceHeight - grid.GetCell(outside).SurfaceHeight) < 0.1f
                    && (!needsThrower || TryFindThrower(out _)))
                {
                    wall = piece;
                    return;
                }
            }
            Assert.Fail("aucun mur ne convient");
        }

        /// <summary>Case libre à deux cases du pied du mur, juste en face, sans rien entre les deux.</summary>
        private bool TryFindThrower(out GridPosition start)
        {
            var step = new GridPosition(outside.X - inside.X, outside.Z - inside.Z);
            start = new GridPosition(outside.X + 2 * step.X, outside.Z + 2 * step.Z);
            return IsFree(new GridPosition(outside.X + step.X, outside.Z + step.Z)) && IsFree(start);
        }

        private bool IsFree(GridPosition cell) => grid.IsInside(cell) && grid.GetCell(cell).IsWalkable && !grid.IsOccupied(cell);

        private EdgeKind Edge() => grid.TryGetEdgeBetween(inside, outside, out CellEdge edge) ? edge.Kind : EdgeKind.None;

        private IEnumerator OpenVillage()
        {
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return StartMission(MissionType.Elimination, 5150);
            RemoveEnemies(1);
            explosives = Object.FindAnyObjectByType<GrenadeThrower>();
        }

        [UnityTest]
        public IEnumerator StrongExplosion_AtTheFootOfAWall_OpensIt()
        {
            yield return OpenVillage();
            FindWall(DestructibleCover.WallStrength);
            Assert.AreEqual(EdgeKind.Wall, Edge());
            Assert.IsFalse(grid.CanMoveBetween(outside, inside));
            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(soldier.PlaceAt(outside));
            soldier.GetComponent<Health>().SetMaxHealth(60);

            // Une grenade ordinaire ne suffit pas.
            explosives.Detonate(null, outside, 3, 1);
            yield return null;
            Assert.AreEqual(EdgeKind.Wall, Edge());

            // Aperçu : le mur est annoncé avant l'explosion.
            var cells = new List<GridPosition>();
            var victims = new List<Unit>();
            var covers = new List<DestructibleCover>();
            explosives.PreviewChain(outside, 1, 6, cells, victims, covers);
            Assert.Contains(wall, covers);

            // Deux cases plus loin, elle ne traverse pas le mur.
            GridPosition away = new GridPosition(outside.X + 2 * (outside.X - inside.X), outside.Z + 2 * (outside.Z - inside.Z));
            covers.Clear();
            explosives.PreviewChain(away, 1, 6, cells, victims, covers);
            Assert.IsFalse(covers.Contains(wall));

            explosives.Detonate(null, outside, 6, 1);
            yield return null;
            Assert.AreEqual(EdgeKind.None, Edge(), "le mur est ouvert");
            Assert.IsTrue(grid.CanMoveBetween(outside, inside), "on passe par la brèche");
            Assert.IsTrue(wall == null);
        }

        [UnityTest]
        public IEnumerator OrdinaryGrenade_BlowsWindowsAndDoorsOut()
        {
            yield return OpenVillage();
            FindWall(DestructibleCover.LightStrength);
            Assert.AreNotEqual(EdgeKind.None, Edge());
            explosives.Detonate(null, outside, 3, 1);
            yield return null;
            Assert.AreEqual(EdgeKind.None, Edge());
        }

        [UnityTest]
        public IEnumerator WallsOfTheBaseAndOfAShip_NeverOpen()
        {
            yield return StartMission(MissionType.Elimination, 5150, 3, plan => plan.site = SiteKind.GoauldShip);
            foreach (DestructibleCover cover in Object.FindObjectsByType<DestructibleCover>())
            {
                Assert.IsFalse(cover.IsBuildingPart, cover.name);
            }
        }

        [UnityTest]
        public IEnumerator C4_IsThrownFromClose_AndOpensAWall()
        {
            yield return OpenVillage();
            FindWall(DestructibleCover.WallStrength, needsThrower: true);
            var charge = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0].ArmoryCatalog.FindItem("Grenade_C4") as GrenadeData;
            Assert.IsNotNull(charge);
            Assert.GreaterOrEqual(charge.Damage, DestructibleCover.WallStrength);
            Assert.AreEqual(4f, charge.ThrowRange);
            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(TryFindThrower(out GridPosition start), "pas de recul");
            Assert.IsTrue(soldier.PlaceAt(start));
            soldier.GetComponent<UnitGrenades>().SetLoadout(charge);
            soldier.GetComponent<UnitActionPoints>().Refill();
            Time.timeScale = 20f;
            Assert.IsTrue(explosives.StartThrow(soldier, outside));
            yield return WaitUntil(() => !explosives.IsThrowing, "le lancer ne finit pas");
            Assert.AreEqual(EdgeKind.None, Edge());
        }
    }
}
