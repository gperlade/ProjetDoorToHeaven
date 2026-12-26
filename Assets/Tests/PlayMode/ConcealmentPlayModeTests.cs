using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Approche discrète et embuscade (étape 79), en mode Play.</summary>
    public sealed class ConcealmentPlayModeTests : MissionPlayModeTestBase
    {
        private EnemyAwareness awareness;
        private Unit soldier;
        private Unit guard;
        private List<GridPosition> lane;

        /// <summary>Un soldat et un seul garde, face à face sur une ligne libre de 18 cases ; le garde est au bout.</summary>
        private IEnumerator StartFaceToFace(int soldierIndex)
        {
            yield return StartMission(MissionType.Elimination, 5170, 1, plan => plan.site = SiteKind.None);
            RemoveEnemies(1);
            awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            lane = FindOpenLane(18);
            guard = Enemies()[0];
            soldier = SquadUnits()[0];
            Assert.IsTrue(guard.PlaceAt(lane[17]));
            Assert.IsTrue(soldier.PlaceAt(lane[soldierIndex]));
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            selection.Select(soldier);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Guard_NoticesOnlyUpClose_EvenInPassing()
        {
            yield return StartFaceToFace(3);
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(guard), "14 cases : le joueur le voit");
            Assert.IsFalse(awareness.CheckForVisibleSoldiers(), "14 cases : le garde ne remarque rien");
            Assert.IsTrue(SquadConcealment.Active.IsConcealed);

            var noticed = new HashSet<GridPosition>();
            awareness.CollectNoticedCells(lane, noticed);
            Assert.IsFalse(noticed.Contains(lane[6]), "11 cases");
            Assert.IsTrue(noticed.Contains(lane[8]), "9 cases");
            Assert.IsTrue(noticed.Contains(lane[12]));

            // Il s'approche à 9 cases puis recule à 13 : aperçu au passage.
            bool? ambush = null;
            SquadConcealment.Active.Broken += byAttack => ambush = byAttack;
            var path = new List<GridPosition> { lane[3], lane[4], lane[5], lane[6], lane[7], lane[8], lane[7], lane[6], lane[5], lane[4] };
            Assert.IsTrue(soldier.GetComponent<UnitMovement>().StartMove(path));
            yield return WaitUntil(() => !soldier.GetComponent<UnitMovement>().IsMoving, "déplacement");
            Assert.IsTrue(awareness.IsEnemyAlerted(guard));
            Assert.AreEqual(AlertCause.Spotted, awareness.LastAlertCause);
            Assert.AreEqual(false, ambush);
            Assert.IsFalse(SquadConcealment.IsAmbush(soldier, guard));
            awareness.CollectNoticedCells(lane, noticed);
            Assert.AreEqual(0, noticed.Count, "plus rien à cacher");
        }

        [UnityTest]
        public IEnumerator FirstShot_IsAnAmbush_UntilTheGroupHasReachedCover()
        {
            yield return StartFaceToFace(5);
            var prediction = new ShotPrediction();
            var combatant = soldier.GetComponent<Combatant>();
            prediction.Compute(grid, soldier, combatant, guard);
            Assert.AreEqual(10, prediction.Modifiers.Single(m => m.Label == ConcealmentRules.AmbushLabel).Value);
            int critical = prediction.CriticalChance;

            // Un second soldat surveille la ligne : ses tirs de réaction profitent de l'embuscade.
            Unit watcher = SquadUnits()[1];
            Assert.IsTrue(watcher.PlaceAt(lane[4]));
            watcher.GetComponent<UnitOverwatch>().Activate(Vector3.right);
            int reactions = 0, ambushes = 0;
            Object.FindAnyObjectByType<ReactionFireController>().ReactionShotAnnounced += (shooter, target, chance) =>
            {
                reactions++;
                ambushes += SquadConcealment.IsAmbush(shooter, target) ? 1 : 0;
            };
            bool? ambush = null;
            SquadConcealment.Active.Broken += byAttack => ambush = byAttack;
            SetType(guard, "kull"); // il survit au premier tir
            Assert.IsTrue(Object.FindAnyObjectByType<ShotController>().Fire(prediction));
            Assert.AreEqual(true, ambush);
            Assert.IsFalse(SquadConcealment.Active.IsConcealed);
            Assert.IsTrue(SquadConcealment.IsAmbush(watcher, guard), "le groupe attaqué va courir");
            var reaction = Object.FindAnyObjectByType<EnemyAlertReaction>();
            yield return WaitUntil(() => !reaction.IsReacting && !SquadConcealment.Active.IsAmbushRunning, "course à couvert");
            Debug.Log($"[Test] tirs de réaction : {reactions}, en embuscade : {ambushes}");
            Assert.AreEqual(reactions, ambushes);

            prediction.Compute(grid, soldier, combatant, guard);
            Assert.IsFalse(prediction.Modifiers.Any(m => m.Label == ConcealmentRules.AmbushLabel));
            Assert.AreEqual(critical - 20, prediction.CriticalChance);
        }

        [UnityTest]
        public IEnumerator Defense_HasNoDiscreetApproach()
        {
            yield return StartMission(MissionType.Defense, 5180);
            Assert.IsNull(SquadConcealment.Active);
            Assert.IsFalse(Object.FindAnyObjectByType<EnemyAwareness>().IsSquadConcealed);
        }
    }
}
