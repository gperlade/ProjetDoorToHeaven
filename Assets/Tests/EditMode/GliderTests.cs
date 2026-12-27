using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Planeur de la mort (étape 68) : missions concernées, bande choisie, protection des toits, sauvegarde.</summary>
    public sealed class GliderTests
    {
        private GliderSettings settings;

        [SetUp]
        public void SetUp() => settings = new GliderSettings();

        [Test]
        public void Glider_ComesOnlyFromThreatLevelThree_AndNeverInDefenses()
        {
            settings.chance = 100;
            Assert.AreEqual(0, GliderRules.GetPassCount(settings, MissionType.Elimination, 2, 7));
            Assert.AreEqual(3, GliderRules.GetPassCount(settings, MissionType.Elimination, 3, 7));
            Assert.AreEqual(3, GliderRules.GetPassCount(settings, MissionType.Sabotage, 8, 7));
            Assert.AreEqual(0, GliderRules.GetPassCount(settings, MissionType.Defense, 8, 7));
            Assert.AreEqual(0, GliderRules.GetPassCount(settings, MissionType.BaseDefense, 8, 7));
            Assert.AreEqual(0, GliderRules.GetPassCount(null, MissionType.Elimination, 8, 7));
            settings.chance = 0;
            Assert.AreEqual(0, GliderRules.GetPassCount(settings, MissionType.Elimination, 8, 7));
            Assert.AreEqual(3, GliderRules.GetDamage(settings, 5));
            Assert.AreEqual(4, GliderRules.GetDamage(settings, 6));
        }

        [Test]
        public void ShootingItDown_DependsOnTheSoldier_AndTheThreat()
        {
            Assert.AreEqual(8, GliderRules.GetHull(settings, 3));
            Assert.AreEqual(12, GliderRules.GetHull(settings, 6));
            Assert.AreEqual(45, GliderRules.GetHitChance(70, 0, 20, 5, 0));
            Assert.AreEqual(65, GliderRules.GetHitChance(70, 0, 0, 5, 0), "Discipline : pas de malus de réaction");
            Assert.AreEqual(5, GliderRules.GetHitChance(10, -10, 20, 5, 10), "jamais impossible");
            Assert.AreEqual(95, GliderRules.GetHitChance(100, 20, 0, 5, 0), "jamais certain");

            var strip = new RectInt(10, 5, 12, 3);
            Assert.AreEqual(0f, GliderRules.GetDistance(strip, 21, 7));
            Assert.AreEqual(1f, GliderRules.GetDistance(strip, 22, 7));
            Assert.AreEqual(5f, GliderRules.GetDistance(strip, 6, 2), 0.01f);
            Assert.AreEqual("PLANEUR ABATTU", DoorToHeaven.UI.EnemyActionAnnouncer.FormatGliderVolley(4, 0));
            StringAssert.Contains("coque 3", DoorToHeaven.UI.EnemyActionAnnouncer.FormatGliderVolley(5, 3));
        }

        [Test]
        public void Glider_IsAlwaysTheSameForAMap_AndAsFrequentAsTheSetting()
        {
            int missions = 0;
            for (int seed = 0; seed < 3000; seed++)
            {
                int passes = GliderRules.GetPassCount(settings, MissionType.Recovery, 4, seed * 7919);
                Assert.AreEqual(passes, GliderRules.GetPassCount(settings, MissionType.Recovery, 4, seed * 7919));
                missions += passes > 0 ? 1 : 0;
            }
            Assert.That(missions / 3000f, Is.InRange(0.26f, 0.34f));
        }

        [Test]
        public void Strip_CoversAsManySoldiersAsPossible_InsideTheMap()
        {
            // Trois soldats alignés du sud au nord, un quatrième à l'écart.
            var soldiers = new List<Vector2Int> { new Vector2Int(10, 10), new Vector2Int(11, 14), new Vector2Int(10, 19), new Vector2Int(30, 30) };
            for (uint seed = 1; seed < 40; seed++)
            {
                Assert.IsTrue(GliderRules.TryChooseStrip(soldiers, 48, 48, new MapRandom((int)seed), out RectInt strip));
                Assert.AreEqual(new Vector2Int(GliderRules.ShotSize, GliderRules.StripLength), strip.size);
                Assert.AreEqual(3, soldiers.FindAll(strip.Contains).Count);
            }

            // Dans un coin, la bande reste entière et dans la carte.
            foreach (Vector2Int corner in new[] { new Vector2Int(0, 0), new Vector2Int(47, 0), new Vector2Int(0, 39), new Vector2Int(47, 39) })
            {
                Assert.IsTrue(GliderRules.TryChooseStrip(new[] { corner }, 48, 40, new MapRandom(5), out RectInt strip));
                Assert.IsTrue(strip.Contains(corner));
                Assert.AreEqual(GliderRules.StripLength * GliderRules.ShotSize, strip.width * strip.height);
                Assert.That(strip.xMin, Is.GreaterThanOrEqualTo(0));
                Assert.That(strip.yMin, Is.GreaterThanOrEqualTo(0));
                Assert.That(strip.xMax, Is.LessThanOrEqualTo(48));
                Assert.That(strip.yMax, Is.LessThanOrEqualTo(40));
            }

            Assert.IsFalse(GliderRules.TryChooseStrip(new Vector2Int[0], 48, 48, new MapRandom(5), out _), "personne à découvert : pas de passage");
        }

        [Test]
        public void Zone_LeavesOutCoveredCells_AndShotsFillTheStrip()
        {
            var grid = new TacticalGrid(20, 20, 1f, Vector3.zero, 0.6f);
            var strip = new RectInt(2, 5, GliderRules.StripLength, GliderRules.ShotSize);
            for (int z = strip.yMin; z < strip.yMax; z++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false));
                }
                grid.SetCell(new GridCell(new GridPosition(6, z, 1), true, 3f, false)); // un toit plat
            }
            List<GridPosition> zone = GliderRules.GetZone(strip, grid, cell => cell.X != 4);
            Assert.AreEqual(GliderRules.StripLength * GliderRules.ShotSize - GliderRules.ShotSize, zone.Count);
            Assert.IsFalse(zone.Exists(cell => cell.X == 4));
            Assert.IsTrue(zone.TrueForAll(cell => cell.Level == (cell.X == 6 ? 1 : 0)), "sur le toit plat, pas dessous");

            foreach (RectInt band in new[] { strip, new RectInt(5, 2, GliderRules.ShotSize, GliderRules.StripLength) })
            {
                var cells = new HashSet<Vector2Int>();
                for (int shot = 0; shot < GliderRules.ShotCount; shot++)
                {
                    foreach (Vector2Int cell in GliderRules.GetShot(band, shot).allPositionsWithin)
                    {
                        Assert.IsTrue(band.Contains(cell));
                        Assert.IsTrue(cells.Add(cell), "deux tirs au même endroit");
                    }
                }
                Assert.AreEqual(band.width * band.height, cells.Count);
            }
        }

        [Test]
        public void Schedule_TriesAgain_WhenNobodyWasExposed()
        {
            var schedule = new ReinforcementSchedule(1, 2);
            Assert.AreEqual(ReinforcementStep.None, schedule.Advance(false), "pas avant l'alerte");
            Assert.AreEqual(ReinforcementStep.Announce, schedule.Advance(true));
            schedule.Postpone();
            Assert.IsFalse(schedule.IsIncoming);
            Assert.AreEqual(1, schedule.WavesLeft);
            Assert.AreEqual(ReinforcementStep.Announce, schedule.Advance(true));
            Assert.AreEqual(ReinforcementStep.Arrive, schedule.Advance(true));
            Assert.AreEqual(ReinforcementStep.None, schedule.Advance(true));
            Assert.AreEqual(0, schedule.WavesLeft);
        }

        [Test]
        public void Snapshot_KeepsTheStrip_AndOldSavesHaveNone()
        {
            var saved = new MissionSnapshot();
            saved.glider = new GliderSnapshot { passCount = 3, nextPass = 1, incoming = true, restLeft = 2, strip = new RectInt(4, 6, 12, 3), random = 99 };
            GliderSnapshot read = JsonUtility.FromJson<MissionSnapshot>(JsonUtility.ToJson(saved)).glider;
            Assert.AreEqual(3, read.passCount);
            Assert.AreEqual(1, read.nextPass);
            Assert.IsTrue(read.incoming);
            Assert.AreEqual(2, read.restLeft);
            Assert.AreEqual(new RectInt(4, 6, 12, 3), read.strip);
            Assert.AreEqual(99u, read.random);
            Assert.AreEqual(0u, JsonUtility.FromJson<MissionSnapshot>("{}").glider.random, "0 : rien d'enregistré");
        }
    }
}
