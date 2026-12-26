using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Couvertures explosives (étape 69), en mode Play : tir raté, réaction en chaîne, aperçu, cases libérées.</summary>
    public sealed class ExplosivePlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Hasard truqué : un premier tirage qui rate, puis des 0.</summary>
        private sealed class MissThenZero : IRandomSource
        {
            private bool missed;

            public int Range(int minInclusive, int maxExclusive)
            {
                int value = missed ? minInclusive : maxExclusive - 1;
                missed = true;
                return value;
            }
        }

        [UnityTest]
        public IEnumerator MissedShot_BlowsUpTheTargetsCover_AndTheNextContainer()
        {
            BeginCampaign(MissionType.Elimination, 4290);
            yield return StartMission(MissionType.Elimination, 4290, 1, plan => plan.site = SiteKind.EarthOutpost);
            Assert.Greater(ExplosiveCover.Active.Count, 0, "des fûts à l'avant-poste");
            RemoveEnemies(2);
            List<GridPosition> lane = FindOpenLane(9);
            Unit soldier = SquadUnits()[0];
            Unit target = Enemies()[0];
            Unit other = Enemies()[1];
            SetType(target, "jaffa"); // l'ordre des ennemis varie : un officier résisterait aux deux explosions
            SetType(other, "jaffa");
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<StructureKitData>("Assets/Data/Maps/StructureKit.asset")
                .GetProp(MapLayout.BarrelSymbol, SiteKind.EarthOutpost);
            ExplosiveCover first = Place(prefab, lane[4]);
            ExplosiveCover second = Place(prefab, lane[6]);
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            Assert.IsTrue(target.PlaceAt(lane[5]));
            Assert.IsTrue(other.PlaceAt(lane[8]));
            yield return null;
            Assert.AreSame(first, ExplosiveCover.FindProtecting(grid, target.GridPosition, soldier.GridPosition));
            Assert.AreSame(second, ExplosiveCover.FindProtecting(grid, target.GridPosition, other.GridPosition));
            Assert.IsNull(ExplosiveCover.FindProtecting(grid, soldier.GridPosition, target.GridPosition), "rien à côté du soldat");

            // L'aperçu d'une explosion annonce la réaction en chaîne.
            var thrower = Object.FindAnyObjectByType<GrenadeThrower>();
            first.Configure("Conteneur", 4, 2, 50);
            second.Configure("Conteneur", 4, 2, 50);
            var cells = new List<GridPosition>();
            var victims = new List<Unit>();
            var covers = new List<DestructibleCover>();
            thrower.PreviewChain(lane[3], 1, cells, victims, covers);
            CollectionAssert.AreEquivalent(new[] { target, other }, victims);
            CollectionAssert.IsSubsetOf(new[] { first.GetComponent<DestructibleCover>(), second.GetComponent<DestructibleCover>() }, covers);
            Assert.IsTrue(first != null && first.gameObject.activeSelf, "l'aperçu ne détruit rien");

            // Tir raté : le premier conteneur explose, puis le second.
            var shots = Object.FindAnyObjectByType<ShotController>();
            shots.SetRandomSource(new MissThenZero());
            var prediction = new ShotPrediction();
            prediction.Compute(grid, soldier, soldier.GetComponent<Combatant>(), target);
            Assert.AreSame(first, prediction.TargetExplosive);
            Assert.AreEqual(CoverLevel.Partial, prediction.TargetCover);
            var explosions = new List<GrenadeExplosion>();
            thrower.Exploded += explosions.Add;
            int soldierHealth = soldier.GetComponent<Health>().Current;
            int otherHealth = other.GetComponent<Health>().Current;
            Assert.IsTrue(shots.Fire(prediction));
            yield return null;
            Assert.AreEqual(2, explosions.Count);
            Assert.AreEqual(lane[4], explosions[0].Center);
            Assert.AreEqual(lane[6], explosions[1].Center);
            Assert.AreSame(soldier, explosions[1].Thrower, "les victimes comptent pour le tireur");
            Assert.IsTrue(first == null && second == null);
            Assert.IsTrue(target.GetComponent<Health>().IsDead, "touché deux fois");
            Assert.Less(other.GetComponent<Health>().Current, otherHealth);
            Assert.AreEqual(soldierHealth, soldier.GetComponent<Health>().Current, "trop loin");
            Assert.IsTrue(grid.GetCell(lane[4]).IsWalkable);
            Assert.AreEqual(CoverLevel.None, CoverEvaluator.GetCover(grid, lane[5], lane[0]));
        }

        private ExplosiveCover Place(GameObject prefab, GridPosition cell)
        {
            GameObject prop = Object.Instantiate(prefab, grid.GridToWorld(cell), Quaternion.identity);
            Physics.SyncTransforms();
            Object.FindAnyObjectByType<GridManager>().RescanCell(cell);
            Assert.IsFalse(grid.GetCell(cell).IsWalkable);
            return prop.GetComponent<ExplosiveCover>();
        }
    }
}
