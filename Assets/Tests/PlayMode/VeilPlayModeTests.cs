using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Voile de l'Ashrak en mission (étape 118) : invisible de loin, deviné de près, éteint par une attaque ou par le temps.</summary>
    public sealed class VeilPlayModeTests : MissionPlayModeTestBase
    {
        private static GrenadeData Veil => Resources.FindObjectsOfTypeAll<CampaignSettings>()[0].ArmoryCatalog.FindItem("Device_Veil") as GrenadeData;

        private Unit soldier;
        private Unit enemy;
        private List<GridPosition> lane;

        /// <summary>Un soldat et un garde face à face, à 8 cases, sur une ligne dégagée ; les autres sont hors jeu.</summary>
        private IEnumerator FaceToFace()
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            RemoveEnemies(1);
            enemy = LastEnemy();
            SetType(enemy, "jaffa");
            lane = FindOpenLane(9);
            List<Unit> squad = SquadUnits();
            soldier = squad[0];
            for (int i = 1; i < squad.Count; i++)
            {
                squad[i].MarkEliminated();
            }
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[8]));
            soldier.GetComponent<Health>().SetMaxHealth(40);
            soldier.GetComponent<UnitGrenades>().SetLoadout(Veil);
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            yield return null;
        }

        [UnityTest]
        public IEnumerator VeiledSoldier_IsNotSeen_UntilAnEnemyIsClose()
        {
            yield return FaceToFace();
            var controller = Object.FindAnyObjectByType<GrenadeController>();
            Assert.IsTrue(controller.CanStartGrenade);
            Assert.IsTrue(controller.TryStartGrenade(), "il s'allume sans viser");
            Assert.IsFalse(controller.IsChoosing);
            yield return null;
            var veil = soldier.GetComponent<UnitVeil>();
            Assert.IsTrue(veil.IsActive);
            Assert.AreEqual(2, veil.TurnsLeft);
            Assert.AreEqual(1, soldier.GetComponent<UnitActionPoints>().Current, "un point d'action");
            Assert.AreEqual(0, soldier.GetComponent<UnitGrenades>().Remaining, "une fois par mission");
            var view = Object.FindAnyObjectByType<VeilView>();
            Assert.AreEqual(1, view.ShownCount);
            var label = view.GetComponentInChildren<UnityEngine.UI.Text>();
            Assert.AreEqual("VOILÉ · 2 tours", label.text);
            Assert.IsTrue(label.enabled && label.gameObject.activeInHierarchy);
            Vector3 screen = Camera.main.WorldToScreenPoint(soldier.transform.position + Vector3.up * 2.9f);
            Assert.AreEqual(screen.x, label.rectTransform.position.x, 30f, "au-dessus du soldat");

            // À 8 cases : ni vu, ni visé. À 4 cases : deviné.
            Assert.IsFalse(TargetFinder.CanSee(grid, enemy, soldier, 20f, 0));
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.CheckForVisibleSoldiers();
            Assert.IsFalse(awareness.IsAlerted);
            Assert.IsTrue(SquadConcealment.IsAmbush(soldier, enemy));
            Assert.IsTrue(enemy.PlaceAt(lane[4]));
            Assert.IsTrue(TargetFinder.CanSee(grid, enemy, soldier, 20f, 0));
            awareness.CheckForVisibleSoldiers();
            Assert.IsTrue(awareness.IsAlerted);
        }

        [UnityTest]
        public IEnumerator AlertedEnemy_LosesTheVeiledSoldier_ThenTheVeilRunsOut()
        {
            yield return FaceToFace();
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(enemy), true);
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
            Assert.IsTrue(enemy.PlaceAt(lane[8]));
            Assert.IsTrue(Object.FindAnyObjectByType<GrenadeThrower>().TryRaiseVeil(soldier));
            Assert.IsTrue(soldier.TryGetComponent(out UnitVeil veil));
            enemy.GetComponent<UnitMovement>().enabled = true;

            int shots = 0;
            var enemyTurn = Object.FindAnyObjectByType<EnemyTurnController>();
            enemyTurn.ShotAnnounced += (shooter, target, chance) => shots++;
            // Une vigilance ennemie ne réagit pas non plus à un soldat voilé qui reste loin.
            Assert.IsTrue(UnitVeil.Hides(soldier, enemy.GridPosition));
            enemy.GetComponent<UnitActionPoints>().SpendAll();
            yield return EndTurn();
            Assert.AreEqual(1, veil.TurnsLeft, "encore un tour");
            yield return EndTurn();
            Assert.IsFalse(veil.IsActive, "éteint au début du troisième tour");
            Assert.AreEqual(0, Object.FindAnyObjectByType<VeilView>().ShownCount);
            Assert.IsTrue(TargetFinder.CanSee(grid, enemy, soldier, 60f, 0));
        }

        [UnityTest]
        public IEnumerator AShot_CountsAsAnAmbush_AndEndsTheVeil()
        {
            yield return FaceToFace();
            enemy.GetComponent<Health>().SetMaxHealth(60);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(enemy), true);
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
            Assert.IsTrue(enemy.PlaceAt(lane[8]));
            Assert.IsFalse(SquadConcealment.IsAmbush(soldier, enemy), "l'alerte est donnée");

            Assert.IsTrue(Object.FindAnyObjectByType<GrenadeThrower>().TryRaiseVeil(soldier));
            var prediction = new ShotPrediction();
            prediction.Compute(grid, soldier, soldier.GetComponent<Combatant>(), enemy);
            bool ambush = false;
            foreach (HitModifier modifier in prediction.Modifiers)
            {
                ambush |= modifier.Label == ConcealmentRules.AmbushLabel && modifier.Value > 0;
            }
            Assert.IsTrue(ambush, "ligne « Embuscade » dans le détail de la visée");
            Assert.IsTrue(Object.FindAnyObjectByType<ShotController>().Fire(prediction));
            yield return WaitUntil(() => !UnitVeil.IsVeiled(soldier), "le tir éteint le voile");
            Assert.IsTrue(TargetFinder.CanSee(grid, enemy, soldier, 20f, 0));
        }

        [UnityTest]
        public IEnumerator AWound_EndsTheVeil_AndTheSaveKeepsIt()
        {
            yield return FaceToFace();
            Assert.IsTrue(Object.FindAnyObjectByType<GrenadeThrower>().TryRaiseVeil(soldier));
            UnitSnapshot saved = UnitSnapshots.Capture(soldier);
            Assert.AreEqual(turns.TurnNumber + 1, saved.veilLastTurn);
            UnitSnapshot copy = JsonUtility.FromJson<UnitSnapshot>(JsonUtility.ToJson(saved));
            DamageRules.ApplyDamage(soldier, 10, false, false, enemy); // plus que son armure
            Assert.IsFalse(UnitVeil.IsVeiled(soldier), "blessé : il s'éteint");
            Assert.AreEqual(0, UnitSnapshots.Capture(soldier).veilLastTurn);
            UnitSnapshots.RestoreStatuses(soldier, copy, name => null);
            Assert.IsTrue(UnitVeil.IsVeiled(soldier));
            Assert.AreEqual(2, soldier.GetComponent<UnitVeil>().TurnsLeft);
        }
    }
}
