using System.Collections;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Caméra d'action dans une vraie mission (étape 110) : elle part, cache l'interface, puis rend la vue tactique.</summary>
    public sealed class ActionCameraPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator AShot_IsShownFromBehind_ThenTheTacticalViewComesBack()
        {
            yield return StartMission(MissionType.Elimination, 4252);
            GameOptionsStore.Current.actionCamera = (int)ActionCameraMode.Always;
            RemoveEnemies(1);
            Unit shooter = SquadUnits()[0], target = LastEnemy();
            System.Collections.Generic.List<DoorToHeaven.Grid.GridPosition> lane = FindOpenLane(7);
            Assert.IsTrue(shooter.PlaceAt(lane[0]));
            Assert.IsTrue(target.PlaceAt(lane[6]));
            target.GetComponent<Health>().SetMaxHealth(50);
            Object.FindAnyObjectByType<SquadVision>().Refresh(); // posés sans marcher
            yield return null;
            yield return null;
            var hud = Object.FindAnyObjectByType<ActionCameraHud>();
            var tactical = Object.FindAnyObjectByType<TacticalHud>();
            float fieldOfView = Camera.main.fieldOfView;

            var prediction = new ShotPrediction();
            prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), target);
            Assert.IsTrue(Object.FindAnyObjectByType<ShotController>().Fire(prediction));
            LayerMask walls = LayerMask.GetMask("Ground", "Obstacle");
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(target), "cible vue");
            Assert.IsTrue(ActionCameraRules.TryPlace(shooter.transform.position, target.transform.position,
                (from, to) => !Physics.Linecast(from, to, walls), out _, out _, out _), "place trouvée");
            Assert.IsTrue(hud.IsPlaying);
            var range = Object.FindAnyObjectByType<MovementRangeView>().GetComponent<Renderer>();
            Assert.IsTrue(range.forceRenderingOff, "cases accessibles cachées");
            yield return null;
            Transform view = Camera.main.transform;
            Assert.Less(Vector3.Distance(view.position, shooter.transform.position), 7f, "près du tireur");
            Assert.Less(Vector3.Angle(view.forward, target.transform.position - view.position), 25f, "vers la cible");
            Assert.IsTrue(UiPointerGuard.IsPointerOverUi() || Application.isBatchMode, "les clics n'atteignent pas la carte");

            // Un soldat tombe pendant le plan : son étiquette, copiée d'un modèle caché, doit rester lisible ensuite.
            Transform canvas = tactical.GetComponentInParent<Canvas>().rootCanvas.transform;
            CanvasGroup model = System.Array.Find(canvas.GetComponentsInChildren<CanvasGroup>(true),
                group => group.TryGetComponent(out UnityEngine.UI.Text _));
            CanvasGroup copy = Object.Instantiate(model, canvas);
            Assert.AreEqual(0f, copy.alpha);

            yield return WaitUntil(() => !hud.IsPlaying, "le plan ne finit pas");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsFalse(range.forceRenderingOff);
            Assert.AreEqual(fieldOfView, Camera.main.fieldOfView, 0.01f);
            Assert.Greater(view.position.y - shooter.transform.position.y, 6f, "vue tactique, au-dessus");
            foreach (CanvasGroup group in tactical.GetComponentInParent<Canvas>().rootCanvas.GetComponentsInChildren<CanvasGroup>())
            {
                Assert.Greater(group.alpha, 0f, group.name + " est resté caché");
            }

            Assert.AreEqual(1f, copy.alpha);
            Object.Destroy(copy.gameObject);

            // Moments forts : un tir ordinaire garde la vue tactique.
            GameOptionsStore.Current.actionCamera = (int)ActionCameraMode.Highlights;
            Assert.IsFalse(ActionCameraRules.ShouldPlay(ActionCameraMode.Highlights, true, false, false));
        }
    }
}
