using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.CameraSystem;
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
    /// <summary>« À découvert » (étape 173) : la case survolée prévient, la vignette aussi, et une couverture bien placée fait taire l'avertissement.</summary>
    public sealed class ExposurePlayModeTests : PointerPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator AnOpenCell_Warns_AndACoveredOneDoesNot()
        {
            yield return StartMission(MissionType.Elimination, 5170, 1, plan => plan.site = SiteKind.None);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            view = Camera.main;
            moves = Object.FindAnyObjectByType<UnitMoveController>();
            var hud = Object.FindAnyObjectByType<MoveShotPreviewHud>();
            var exposure = Object.FindAnyObjectByType<SquadExposure>();
            RemoveEnemies(1);
            Unit enemy = LastEnemy(), soldier = SquadUnits()[0];
            List<GridPosition> lane = FindOpenLane(12);
            Assert.IsTrue(soldier.PlaceAt(lane[0]) && enemy.PlaceAt(lane[9]));
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(enemy));
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return RefreshArea(soldier);

            // Rien entre la case et l'ennemi : l'avertissement, puis la vignette une fois sur place.
            yield return PointAt(grid.GridToWorld(lane[4]));
            Assert.AreEqual(lane[4], PreviewEnd());
            CollectionAssert.AreEqual(new[] { enemy }, hud.Threats);
            Assert.IsTrue(hud.ExposedLabel.enabled);
            Assert.AreEqual("À DÉCOUVERT", hud.ExposedLabel.text);

            // Un muret juste devant la case d'arrivée : protégé de ce côté, plus rien à dire.
            GridCell open = grid.GetCell(lane[5]);
            grid.SetCell(new GridCell(lane[5], true, open.SurfaceHeight, true, CoverLevel.Partial));
            yield return PointAt(grid.GridToWorld(lane[3]));
            CollectionAssert.IsNotEmpty(hud.Threats, "le muret ne protège que la case voisine");
            yield return PointAt(grid.GridToWorld(lane[4]));
            Assert.IsEmpty(hud.Threats);
            Assert.IsFalse(hud.ExposedLabel.enabled);

            // Sur place : même réponse sur la vignette, qui suit les changements.
            Assert.IsTrue(soldier.PlaceAt(lane[4]));
            exposure.Refresh();
            Assert.AreEqual(SquadTileStatus.State.None, SquadTileStatus.GetState(soldier));
            Assert.IsTrue(soldier.PlaceAt(lane[3]));
            exposure.Refresh();
            Assert.IsTrue(SquadConcealment.Active.IsConcealed);
            Assert.AreEqual(SquadTileStatus.State.None, SquadTileStatus.GetState(soldier), "approche discrète : personne ne sait qu'il est là");
            Object.FindAnyObjectByType<EnemyAwareness>().SetConcealmentAllowed(false);
            exposure.Refresh();
            Assert.AreEqual(SquadTileStatus.State.Exposed, SquadTileStatus.GetState(soldier));
            Assert.Greater(SquadExposure.Count, 0, "compté aussi pour l'info-bulle de FIN DE TOUR");
            SquadTileStatus tile = Object.FindObjectsByType<SquadTileStatus>().First(status => status.name.Contains(soldier.DisplayName));
            yield return WaitUntil(() => tile.StateLabel.text == "À DÉCOUVERT", "la vignette ne prévient pas");
            Assert.IsTrue(enemy.GetComponent<UnitStun>().TryStun());
            exposure.Refresh();
            Assert.AreEqual(SquadTileStatus.State.None, SquadTileStatus.GetState(soldier), "un ennemi assommé ne tire pas");
        }

        [Test]
        public void TheWarning_CountsTheEnemies()
        {
            Assert.AreEqual("À DÉCOUVERT", MoveShotPreviewHud.FormatExposed(1));
            Assert.AreEqual("À DÉCOUVERT : 3 ennemis", MoveShotPreviewHud.FormatExposed(3));
        }
    }
}
