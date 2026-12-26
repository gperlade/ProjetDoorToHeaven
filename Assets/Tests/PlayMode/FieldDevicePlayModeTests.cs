using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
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
    /// <summary>Objets posés en mode Play (étape 90) : lancer sans alerte, fumée pendant la visée, leurre pendant le tour ennemi, balise.</summary>
    public sealed class FieldDevicePlayModeTests : MissionPlayModeTestBase
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void DestroyData()
        {
            foreach (Object data in created)
            {
                Object.Destroy(data);
            }
            created.Clear();
        }

        private GrenadeData Device(FieldDeviceKind kind, int radius, int power, int turnCount = 2)
        {
            var data = ScriptableObject.CreateInstance<GrenadeData>();
            data.ConfigureDevice("Objet d'essai", kind, radius, 12f, power, turnCount);
            created.Add(data);
            return data;
        }

        private IEnumerator Throw(Unit soldier, GridPosition target, GrenadeData data)
        {
            soldier.GetComponent<UnitGrenades>().SetLoadout(data);
            soldier.GetComponent<UnitActionPoints>().Refill();
            var thrower = Object.FindAnyObjectByType<GrenadeThrower>();
            Assert.IsTrue(thrower.StartThrow(soldier, target));
            yield return WaitUntil(() => !thrower.IsThrowing, "lancer sans fin");
        }

        [UnityTest]
        public IEnumerator Smoke_ProtectsForTwoTurns_WithoutRaisingTheAlarm()
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            List<GridPosition> lane = FindOpenLane(7);
            Unit soldier = SquadUnits()[0];
            GridPosition enemyStart = enemy.GridPosition;
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            var before = new ShotPrediction();
            before.ComputeAt(grid, enemy, enemy.GetComponent<Combatant>(), soldier, lane[0], 0);

            yield return Throw(soldier, lane[1], Device(FieldDeviceKind.Smoke, 2, 20));
            Assert.AreEqual(enemyStart, enemy.GridPosition);
            Assert.IsFalse(Object.FindAnyObjectByType<EnemyAwareness>().IsAlerted, "pas d'explosion : personne n'a entendu");
            Assert.AreEqual(0, soldier.GetComponent<UnitGrenades>().Remaining);
            Assert.AreEqual(1, FieldDevices.Active.Devices.Count);
            Assert.AreEqual(1, Object.FindAnyObjectByType<FieldDeviceView>().ShownCount);
            var label = GameObject.Find("FieldDeviceLabel_1").GetComponent<UnityEngine.UI.Text>();
            Assert.AreEqual("FUMÉE · 2 tours", label.text);
            Assert.IsTrue(label.gameObject.activeInHierarchy);
            Vector3 screen = Camera.main.WorldToScreenPoint(grid.GridToWorld(lane[1]) + Vector3.up * 2.3f);
            Assert.AreEqual(screen.x, label.rectTransform.position.x, 30f, "au-dessus du nuage");

            var after = new ShotPrediction();
            after.ComputeAt(grid, enemy, enemy.GetComponent<Combatant>(), soldier, lane[0], 0);
            bool found = false;
            foreach (HitModifier modifier in after.Modifiers)
            {
                found |= modifier.Label == FieldDeviceRules.SmokeLabel && modifier.Value == -20;
            }
            Assert.IsTrue(found, "ligne « Fumée » dans le détail de la visée");
            Assert.LessOrEqual(after.HitChance, before.HitChance);

            yield return EndTurn();
            Assert.AreEqual(20, FieldDevices.GetSmokePenalty(lane[0]), "encore là au deuxième tour");
            yield return EndTurn();
            Assert.IsEmpty(FieldDevices.Active.Devices);
            Assert.AreEqual(0, Object.FindAnyObjectByType<FieldDeviceView>().ShownCount);
        }

        [UnityTest]
        public IEnumerator Decoy_IsShotInsteadOfTheSoldiers_UntilItFades()
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            SetType(enemy, "jaffa");
            List<GridPosition> lane = FindOpenLane(9);
            List<Unit> squad = SquadUnits();
            Unit soldier = squad[0];
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            for (int i = 1; i < squad.Count; i++)
            {
                squad[i].MarkEliminated();
            }
            soldier.GetComponent<Health>().SetMaxHealth(30);
            yield return Throw(soldier, lane[2], Device(FieldDeviceKind.Decoy, 0, 3));
            Assert.IsTrue(enemy.PlaceAt(lane[8]));
            Object.FindAnyObjectByType<EnemyAwareness>().AlertForTests(Object.FindAnyObjectByType<EnemyAwareness>().GetGroupId(enemy), true);
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
            Assert.IsTrue(enemy.PlaceAt(lane[8]));

            int decoyShots = 0, realShots = 0;
            var enemyTurn = Object.FindAnyObjectByType<EnemyTurnController>();
            enemyTurn.DecoyShotAnnounced += unit => decoyShots++;
            enemyTurn.ShotAnnounced += (shooter, target, chance) => realShots++;
            yield return EndTurn();
            Assert.Greater(decoyShots, 0);
            Assert.AreEqual(0, realShots, "le soldat, plus loin sur la même ligne, n'est pas visé");
            Assert.AreEqual(30, soldier.GetComponent<Health>().Current);
            Assert.AreEqual(3 - decoyShots, FieldDevices.Active.Devices.Count > 0 ? FieldDevices.Active.Devices[0].Power : 0);

            // Ses derniers tirs supportés, puis il s'éteint : les soldats redeviennent des cibles.
            while (FieldDevices.Active.Devices.Count > 0)
            {
                FieldDevices.Active.HitDecoy(FieldDevices.Active.Devices[0]);
            }
            Assert.AreEqual(0, Object.FindAnyObjectByType<FieldDeviceView>().ShownCount);
            decoyShots = 0;
            yield return EndTurn();
            Assert.AreEqual(0, decoyShots);
        }

        [UnityTest]
        public IEnumerator Scanner_ShowsAnEnemyNobodySees()
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            var vision = Object.FindAnyObjectByType<SquadVision>();
            vision.Refresh();
            Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(enemy), "trop loin de l'équipe");
            FieldDevices.Active.Deploy(SquadUnits()[0], enemy.GridPosition, Device(FieldDeviceKind.Scanner, 8, 0, 1));
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(enemy));
            Assert.IsTrue(vision.IsCellSeen(enemy.GridPosition));
            Assert.IsFalse(Object.FindAnyObjectByType<EnemyAwareness>().IsAlerted);

            yield return EndTurn();
            Assert.IsEmpty(FieldDevices.Active.Devices, "un seul tour");
            Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(enemy));
        }
    }
}
