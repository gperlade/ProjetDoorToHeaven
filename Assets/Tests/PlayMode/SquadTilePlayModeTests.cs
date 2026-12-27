using System.Collections;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Vignettes de l'escouade (étape 134) : vie, points d'action, munitions et état suivent le soldat.</summary>
    public sealed class SquadTilePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Tile_FollowsTheSoldier()
        {
            yield return StartMission(MissionType.Elimination, 4242, 1);
            Unit soldier = SquadUnits()[1];
            SquadTileStatus[] tiles = Object.FindObjectsByType<SquadTileStatus>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(SquadUnits().Count, tiles.Length, "une par soldat, aucune sur le modèle");
            SquadTileStatus tile = System.Array.Find(tiles, candidate => candidate.name == "SquadTile_" + soldier.DisplayName);
            Health health = soldier.GetComponent<Health>();
            var points = soldier.GetComponent<UnitActionPoints>();
            UnitAmmo ammo = soldier.GetComponent<UnitAmmo>();
            Assert.AreEqual(SquadTileStatus.FormatName(soldier.DisplayName), tile.StateLabel.text);
            Assert.AreEqual(points.Max, tile.Shown.Points);

            health.TakeDamage(1);
            Assert.IsTrue(points.TrySpend(1));
            Assert.IsTrue(ammo.TrySpend());
            soldier.GetComponent<UnitOverwatch>().Activate(Vector3.forward);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(health.Max - 1, tile.Shown.Health);
            Assert.AreEqual(points.Max - 1, tile.Shown.Points);
            Assert.AreEqual(ammo.Max - 1, tile.Shown.Ammo);
            Assert.AreEqual("VIGILANCE", tile.StateLabel.text);

            // Le plus urgent l'emporte.
            Assert.IsTrue(soldier.GetComponent<UnitStun>().TryStun());
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual("ASSOMMÉ", tile.StateLabel.text);

            // À terre : le voile « À TERRE » prend toute la vignette.
            health.TakeDamage(health.Current);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsFalse(tile.IsShown);
        }
    }
}
