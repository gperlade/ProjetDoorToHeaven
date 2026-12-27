using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Appui aérien d'un F-302 (étape 140), en mode Play : bande désignée, passage en fin de tour, sauvegarde, missions sans appui.</summary>
    public sealed class AirSupportPlayModeTests : MissionPlayModeTestBase
    {
        private AirSupportController support;
        private Unit soldier;
        private Unit mate;
        private Unit enemy;
        private Unit other;

        /// <summary>Deux ennemis solides au bout d'une ligne dégagée, un soldat à l'autre bout, un camarade à côté des ennemis.</summary>
        private IEnumerator Prepare()
        {
            yield return StartMission(MissionType.Elimination, 4263, 1, plan => { plan.airSupport = 4; plan.condition = MissionCondition.None; });
            support = builder.AirSupport;
            Assert.IsNotNull(support, "un F-302 est prêt");
            RemoveEnemies(2);
            List<Unit> enemies = Enemies();
            enemy = enemies[0];
            other = enemies[1];
            soldier = SquadUnits()[0];
            mate = SquadUnits()[1];
            foreach (Unit unit in new[] { enemy, other, soldier, mate })
            {
                unit.GetComponent<Health>().SetMaxHealth(30);
            }
            List<GridPosition> lane = FindOpenLane(12);
            Assert.IsTrue(enemy.PlaceAt(lane[0]));
            Assert.IsTrue(mate.PlaceAt(lane[1]));
            Assert.IsTrue(soldier.PlaceAt(lane[11]));
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            yield return null;
        }

        /// <summary>Vise la case de l'ennemi, dans le sens où le soldat n'est pas dans la bande.</summary>
        private void AimAtTheEnemy()
        {
            Assert.IsTrue(support.TryStartAiming());
            support.AimAt(enemy.GridPosition);
            if (support.Strip.Contains(new Vector2Int(soldier.GridPosition.X, soldier.GridPosition.Z)))
            {
                support.Rotate();
            }
        }

        [UnityTest]
        public IEnumerator TheStrip_IsDesignated_ThenStrafedBeforeTheEnemyPlays()
        {
            yield return Prepare();
            var hud = Object.FindAnyObjectByType<AirSupportHud>();
            Assert.IsNotNull(hud);
            yield return null;
            Assert.IsTrue(hud.Button.interactable);
            AimAtTheEnemy();
            Assert.IsTrue(support.IsTargetSeen);
            Assert.GreaterOrEqual(support.EnemiesInZone, 1);
            StringAssert.Contains("ennemi", hud.HintLabel);
            support.StopAiming();
            Assert.AreEqual(2, soldier.GetComponent<UnitActionPoints>().Current, "abandon : rien n'est dépensé");
            Assert.AreEqual(TacticalMode.Move, selection.GetComponent<TacticalModeState>().Current);

            yield return null;
            AimAtTheEnemy();
            bool mateInside = support.Strip.Contains(new Vector2Int(mate.GridPosition.X, mate.GridPosition.Z));
            Assert.IsTrue(support.TryConfirm());
            Assert.AreEqual(1, soldier.GetComponent<UnitActionPoints>().Current);
            Assert.AreEqual(AirSupportPhase.Called, support.Phase);
            Assert.IsFalse(support.CanCall, "une fois par mission");

            // La sauvegarde en mission garde la bande.
            RectInt strip = support.Strip;
            AirSupportSnapshot saved = support.Capture();
            support.RestoreState(saved, name => name == soldier.name ? soldier : null);
            Assert.AreEqual(strip, support.Strip);
            Assert.AreEqual(AirSupportPhase.Called, support.Phase);

            var announced = new List<bool>();
            support.Announced += announced.Add;
            int enemyHealth = enemy.GetComponent<Health>().Current, mateHealth = mate.GetComponent<Health>().Current;
            int landed = 0;
            support.ShotLanded += _ =>
            {
                landed++;
                if (landed == GliderRules.ShotCount)
                {
                    enemyHealth -= enemy.GetComponent<Health>().Current;
                }
            };
            int shots = 0;
            Object.FindAnyObjectByType<EnemyTurnController>().ShotAnnounced += (shooter, target, chance) => shots += landed < GliderRules.ShotCount ? 1 : 0;
            yield return EndTurn();
            Assert.AreEqual(GliderRules.ShotCount, landed);
            Assert.AreEqual(0, shots, "personne n'a joué avant son passage");
            CollectionAssert.AreEqual(new[] { false }, announced);
            Assert.AreEqual(AirSupportPhase.Done, support.Phase);
            Assert.Less(enemy.GetComponent<Health>().Current, 30, "l'ennemi est dans la bande");
            Assert.AreSame(soldier, enemy.GetComponent<Health>().LastAttacker, "compte pour celui qui l'a désigné");
            if (mateInside)
            {
                Assert.Less(mate.GetComponent<Health>().Current, mateHealth, "les nôtres aussi");
            }
            yield return null;
            Assert.IsFalse(support.CanCall);
            Assert.IsTrue(support.IsUsed);
        }

        [UnityTest]
        public IEnumerator SomeoneOnAFlatRoof_IsHit_ButNotSomeoneUnderIt()
        {
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return StartMission(MissionType.Elimination, 4263, 1, plan => { plan.airSupport = 4; plan.condition = MissionCondition.None; plan.upperFloors = 0; });
            support = builder.AirSupport;
            RemoveEnemies(1);
            List<GridPosition> roof = FindFlatRoof();
            Assert.GreaterOrEqual(roof.Count, 2, "un toit plat");
            enemy = Enemies()[0];
            soldier = SquadUnits()[0];
            foreach (Unit unit in new[] { enemy, soldier })
            {
                unit.GetComponent<Health>().SetMaxHealth(30);
            }
            Assert.IsTrue(enemy.PlaceAt(roof[0]));
            Assert.IsTrue(soldier.PlaceAt(roof[1]));
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            yield return null;
            Assert.IsTrue(support.TryStartAiming());
            support.AimAt(roof[0]);
            CollectionAssert.Contains(support.TargetedCells, roof[0]);
            CollectionAssert.DoesNotContain(support.TargetedCells, roof[0].WithLevel(0), "dessous, on est à l'abri");
            Assert.AreEqual(1, support.EnemiesInZone);
            Assert.IsTrue(support.TryConfirm());
            yield return EndTurn();
            Assert.Less(enemy.GetComponent<Health>().Current, 30);
        }

        /// <summary>Deux cases voisines d'un même toit plat, au grand air.</summary>
        private List<GridPosition> FindFlatRoof()
        {
            for (int z = 0; z < grid.Depth; z++)
            {
                for (int x = 0; x < grid.Width - 1; x++)
                {
                    var pair = new List<GridPosition> { new GridPosition(x, z, 1), new GridPosition(x + 1, z, 1) };
                    if (pair.TrueForAll(cell => grid.TryGetCell(cell, out GridCell found) && found.IsWalkable && !found.IsOccupied && !RoofSection.IsSheltered(cell)))
                    {
                        return pair;
                    }
                }
            }
            return new List<GridPosition>();
        }

        [TearDown]
        public void RestoreSite() => MissionMapBuilder.SiteOverrideForTests = null;

        [UnityTest]
        public IEnumerator UnderABlizzard_NoSupport()
        {
            yield return StartMission(MissionType.Elimination, 4263, 1, plan => { plan.airSupport = 4; plan.condition = MissionCondition.Blizzard; });
            Assert.IsNull(builder.AirSupport);
            Assert.IsNull(Object.FindAnyObjectByType<AirSupportHud>());
        }
    }
}
