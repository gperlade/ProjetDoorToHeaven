using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Défense de la base en mode Play (étape 56) : vagues par la porte, grenade incapacitante, gardes, générateur, fin de mission.</summary>
    public sealed class BaseDefensePlayModeTests : MissionPlayModeTestBase
    {
        private DefenseObjective device;
        private ReinforcementController waves;
        private StargateView gate;

        private IEnumerator StartBaseDefense(int seed, int threatLevel = 1, bool securityPost = false)
        {
            yield return StartMission(MissionType.BaseDefense, seed, threatLevel, plan => plan.securityPost = securityPost);
            device = builder.Objective as DefenseObjective;
            waves = Object.FindAnyObjectByType<ReinforcementController>();
            gate = Object.FindAnyObjectByType<StargateView>();
            Assert.IsNotNull(device);
            Assert.IsNotNull(gate);
            Time.timeScale = 20f;
        }

        [UnityTest]
        public IEnumerator Waves_ComeThroughTheGate_AndStunWhoeverWaitsInFrontOfIt()
        {
            yield return StartBaseDefense(4243);
            Assert.IsFalse(builder.UsesTestMap);
            Assert.AreEqual(EnvironmentChoice.Base, builder.Environment.Id, "reconstruire la scène CombatTest");
            Assert.IsEmpty(Enemies());
            Assert.IsTrue(waves.UsesGate);
            Assert.AreEqual(3, waves.WaveCount);
            Assert.IsFalse(gate.IsOpen, "l'équipe est chez elle : la porte est fermée");
            Assert.IsFalse(extraction.HasGate, "pas de retour par la porte");
            Assert.AreEqual(BaseDefenseRules.GuardCount, builder.Guards.Count);
            Assert.IsNull(builder.Iris, "pas de poste de sécurité");
            List<Unit> squad = SquadUnits();
            foreach (Unit guard in builder.Guards)
            {
                CollectionAssert.Contains(squad, guard, "le joueur commande les gardes");
                Assert.IsTrue(TargetFinder.IsInPlay(guard));
            }

            yield return EndTurn();
            Assert.IsTrue(waves.IsIncoming);
            Assert.IsTrue(gate.IsDialing, "les chevrons préviennent un tour avant");
            Assert.IsFalse(gate.IsOpen);

            // Un soldat attend devant l'anneau, un autre au même endroit mais derrière la vitre de la salle de contrôle.
            Vector2Int arrival = BaseMapPlanner.GetArrivalCell(builder.Layout);
            Unit careless = squad[0];
            Unit careful = squad[1];
            Assert.IsTrue(careless.PlaceAt(new GridPosition(arrival.x + 2, arrival.y + 3)));
            careful.GetComponent<Health>().SetMaxHealth(200);
            careless.GetComponent<Health>().SetMaxHealth(200);
            int before = careless.GetComponent<Health>().Current;
            var explosions = new List<GrenadeExplosion>();
            Object.FindAnyObjectByType<GrenadeThrower>().Exploded += explosions.Add;
            yield return EndTurn();
            Assert.IsNotEmpty(explosions);
            Assert.IsTrue(explosions[0].IsStun);
            CollectionAssert.AreEqual(new[] { careless }, explosions[0].Victims);
            Assert.AreEqual(0, explosions[0].Damage);
            Assert.IsTrue(UnitStun.IsStunned(careless));
            Assert.AreEqual(0, careless.GetComponent<UnitActionPoints>().Current, "il perd son tour");
            Assert.IsFalse(UnitStun.IsStunned(careful));
            Assert.LessOrEqual(careless.GetComponent<Health>().Current, before);

            List<Unit> arrived = Enemies();
            Assert.GreaterOrEqual(arrived.Count, 2);
            Assert.IsFalse(gate.IsOpen, "la porte se referme");
            Assert.IsFalse(gate.IsDialing);
            Assert.AreEqual(2, waves.WavesLeft);
        }

        /// <summary>Étape 72 : ferme l'iris avec un soldat placé à côté de la console.</summary>
        private void CloseIris()
        {
            Unit soldier = SquadUnits()[0];
            PlaceNextTo(soldier, builder.Iris.Cell);
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            Assert.AreEqual("FERMER L'IRIS", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
        }

        [UnityTest]
        public IEnumerator Iris_StopsOneAnnouncedWave_AndOnlyOne()
        {
            yield return StartBaseDefense(4243, 1, true);
            Assert.AreEqual(BaseDefenseRules.GetGuardCount(true), builder.Guards.Count);
            Assert.IsNotNull(builder.Iris);
            Assert.IsFalse(builder.Iris.IsUsable, "aucune vague annoncée");
            yield return EndTurn();
            Assert.IsTrue(builder.Iris.IsUsable);
            CloseIris();
            Assert.IsTrue(gate.IsIrisClosed);
            Assert.IsFalse(gate.IsDialing);
            Assert.IsFalse(waves.IsIncoming);
            Assert.AreEqual(2, waves.WavesLeft);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);

            // La commande est grillée, y compris après une sauvegarde.
            DoorToHeaven.Campaign.ReinforcementSnapshot saved = waves.Capture();
            Assert.IsTrue(saved.irisUsed);
            waves.RestoreState(saved);
            Assert.IsTrue(waves.IsIrisUsed);
            for (int turn = 0; turn < 3; turn++)
            {
                Assert.IsFalse(waves.IsIncoming);
                yield return EndTurn();
                Assert.IsEmpty(Enemies(), "personne n'est passé");
            }
            Assert.IsTrue(waves.IsIncoming, "la vague suivante arrive à son heure");
            Assert.IsTrue(gate.IsDialing);
            Assert.IsFalse(gate.IsIrisClosed);
            Assert.IsFalse(builder.Iris.IsUsable);
        }

        [UnityTest]
        public IEnumerator Iris_ClosedOnTheLastWave_WinsTheMission()
        {
            yield return StartBaseDefense(78, 1, true);
            foreach (Unit soldier in SquadUnits())
            {
                soldier.GetComponent<Health>().SetMaxHealth(500);
            }
            for (int turn = 0; turn < 16 && !(waves.IsIncoming && waves.WavesLeft == 1); turn++)
            {
                foreach (Unit enemy in Enemies())
                {
                    enemy.GetComponent<Health>().TakeDamage(999, SquadUnits()[0]);
                }
                yield return EndTurn();
            }
            foreach (Unit enemy in Enemies())
            {
                enemy.GetComponent<Health>().TakeDamage(999, SquadUnits()[0]);
            }
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            CloseIris();
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.IsTrue(mission.IsZoneSecured);
        }

        [UnityTest]
        public IEnumerator LostDevice_DoesNotEndTheMission_ButBeatingEveryWaveDoes()
        {
            yield return StartBaseDefense(77, 2);
            EnemyAwareness awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            Assert.IsNotEmpty(awareness.Enemies);
            device.TakeDamage(99, awareness.Enemies[0]);
            Assert.IsTrue(device.IsDestroyed);
            Assert.IsTrue(mission.IsObjectiveFailed);
            Assert.IsFalse(device.ShouldLeave);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "les vagues arrivent quand même");
            Assert.AreEqual(3, waves.WavesLeft);
            StringAssert.Contains("repousser les derniers", device.Describe());

            foreach (Unit soldier in SquadUnits())
            {
                soldier.GetComponent<Health>().SetMaxHealth(500);
            }
            for (int turn = 0; turn < 16 && mission.Outcome == MissionOutcome.InProgress; turn++)
            {
                foreach (Unit enemy in Enemies())
                {
                    enemy.GetComponent<Health>().TakeDamage(999, SquadUnits()[0]);
                }
                if (mission.Outcome == MissionOutcome.InProgress)
                {
                    yield return EndTurn();
                }
            }
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ZoneSecured, mission.EndReason);
            Assert.AreEqual(0, waves.WavesLeft);
        }

        [UnityTest]
        public IEnumerator Attackers_FindTheirWayToTheGenerator()
        {
            yield return StartBaseDefense(12);
            var enemyTurn = Object.FindAnyObjectByType<EnemyTurnController>();
            var strikes = new List<int>();
            enemyTurn.ObjectiveStrikeAnnounced += (unit, damage) => strikes.Add(damage);
            // L'escouade ne tire pas et ne tombe pas : les attaquants doivent la contourner.
            foreach (Unit soldier in SquadUnits())
            {
                soldier.GetComponent<Health>().SetMaxHealth(500);
            }
            for (int turn = 0; turn < 12 && strikes.Count == 0; turn++)
            {
                yield return EndTurn();
            }
            Assert.IsNotEmpty(strikes, "un attaquant atteint le générateur, portes comprises");
            Assert.Less(device.Health, device.MaxHealth);
        }
    }
}
