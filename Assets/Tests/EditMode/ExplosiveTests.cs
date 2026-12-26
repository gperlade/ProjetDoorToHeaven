using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Couvertures explosives (étape 69) : côté qui protège, objets du projet, répartition des conteneurs.</summary>
    public sealed class ExplosiveTests
    {
        [Test]
        public void ProtectingSide_IsTheOneFacingTheShooter()
        {
            var target = new GridPosition(5, 5);
            var east = new GridPosition(1, 0);
            var north = new GridPosition(0, 1);
            Assert.IsTrue(CoverEvaluator.IsProtectingSide(target, east, new GridPosition(10, 5)));
            Assert.IsFalse(CoverEvaluator.IsProtectingSide(target, north, new GridPosition(10, 5)), "tireur sur le côté");
            Assert.IsFalse(CoverEvaluator.IsProtectingSide(target, east, new GridPosition(0, 5)), "tireur dans le dos");
            Assert.IsFalse(CoverEvaluator.IsProtectingSide(target, east, new GridPosition(6, 5)), "tireur sur la case même");
            Assert.IsTrue(CoverEvaluator.IsProtectingSide(target, east, new GridPosition(10, 10)), "en diagonale, les deux côtés protègent");
            Assert.IsTrue(CoverEvaluator.IsProtectingSide(target, north, new GridPosition(10, 10)));
        }

        [Test]
        public void Kit_HasExplosiveDrums_AndNaquadahContainersOnGoauldSitesOnly()
        {
            var kit = AssetDatabase.LoadAssetAtPath<StructureKitData>("Assets/Data/Maps/StructureKit.asset");
            GameObject drum = kit.GetProp(MapLayout.BarrelSymbol, SiteKind.EarthOutpost, 3, 4, 12);
            CheckExplosive(drum, 3, 1);
            Assert.IsFalse(kit.GetProp(MapLayout.BarrelSymbol, SiteKind.Village, 3, 4, 12).TryGetComponent(out ExplosiveCover _), "tonneau en bois");

            foreach (SiteKind site in new[] { SiteKind.JaffaCamp, SiteKind.Temple, SiteKind.RuinedTemple })
            {
                int containers = 0;
                for (int i = 0; i < 2000; i++)
                {
                    GameObject prop = kit.GetProp(MapLayout.CrateSymbol, site, i % 50, i / 50, 77);
                    Assert.AreSame(prop, kit.GetProp(MapLayout.CrateSymbol, site, i % 50, i / 50, 77), "toujours le même pour une carte");
                    if (prop.TryGetComponent(out ExplosiveCover _))
                    {
                        CheckExplosive(prop, 4, 2);
                        containers++;
                    }
                }
                Assert.That(containers / 2000f, Is.InRange(0.30f, 0.40f), site.ToString());
            }
            Assert.IsFalse(kit.GetProp(MapLayout.CrateSymbol, SiteKind.Village, 3, 4, 12).TryGetComponent(out ExplosiveCover _));
        }

        private static void CheckExplosive(GameObject prefab, int damage, int radius)
        {
            Assert.IsTrue(prefab.TryGetComponent(out ExplosiveCover cover), prefab.name);
            Assert.IsTrue(prefab.TryGetComponent(out DestructibleCover _));
            Assert.AreEqual(damage, cover.Damage);
            Assert.AreEqual(radius, cover.BlastRadius);
            Assert.AreEqual(50, cover.MissChance);
            StringAssert.Contains(cover.DisplayName + " : 50 % d'exploser si le tir rate", TargetingHud.FormatExplosive(cover));
        }
    }
}
