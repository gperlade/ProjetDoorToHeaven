using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Les Réplicateurs dans la base en mode Play (étape 129) : l'essaim passe la porte, la Mère ferme la marche ; la base à reprendre.</summary>
    public sealed class SwarmAttackPlayModeTests : MissionPlayModeTestBase
    {
        private static List<Unit> Find(string key) => Enemies().FindAll(enemy => UnitEnemyType.GetData(enemy).Key == key);

        [UnityTest]
        public IEnumerator TheSwarm_ComesThroughTheGate_WithoutAShockGrenade()
        {
            yield return StartMission(MissionType.BaseDefense, 4243, 3, plan => { plan.infested = true; plan.swarm = 2; });
            Time.timeScale = 20f;
            var waves = Object.FindAnyObjectByType<ReinforcementController>();
            Assert.IsTrue(waves.UsesGate);
            Assert.AreEqual(3, waves.WaveCount);
            Assert.IsEmpty(Enemies());
            foreach (Unit unit in SquadUnits())
            {
                unit.GetComponent<Health>().SetMaxHealth(200);
            }
            yield return EndTurn();
            Vector2Int arrival = BaseMapPlanner.GetArrivalCell(builder.Layout);
            Unit careless = SquadUnits()[0];
            Assert.IsTrue(careless.PlaceAt(new GridPosition(arrival.x + 2, arrival.y + 3)));
            int blasts = 0;
            Object.FindAnyObjectByType<GrenadeThrower>().Exploded += explosion => blasts++;
            yield return EndTurn();
            Assert.AreEqual(0, blasts, "les Réplicateurs ne lancent rien");
            Assert.IsFalse(UnitStun.IsStunned(careless));
            Assert.AreEqual(4, Find(InfestationRules.ReplicatorKey).Count);
            Assert.AreEqual(Enemies().Count, Find(InfestationRules.ReplicatorKey).Count, "aucun Jaffa");
            Assert.IsEmpty(Find(InfestationRules.MotherKey));

            // Vague après vague, jusqu'à la Mère : la mission est gagnée quand tout est détruit.
            for (int turn = 0; turn < 12 && mission.Outcome == MissionOutcome.InProgress; turn++)
            {
                List<Unit> mothers = Find(InfestationRules.MotherKey);
                Assert.IsTrue(mothers.Count == 0 || waves.WavesLeft == 0, "la Mère vient en dernier");
                foreach (Unit enemy in Enemies())
                {
                    Down(enemy);
                }
                if (mothers.Count > 0)
                {
                    break;
                }
                yield return EndTurn();
            }
            Assert.AreEqual(0, waves.WavesLeft);
            yield return WaitUntil(() => mission.Outcome != MissionOutcome.InProgress, "mission sans fin");
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
        }

        [UnityTest]
        public IEnumerator TheLostBase_IsTheirs_WithTheMotherInside()
        {
            yield return StartMission(MissionType.Recapture, 4243, 3, plan => plan.infested = true);
            Assert.AreEqual(1, Find(InfestationRules.MotherKey).Count);
            Assert.AreEqual(Enemies().Count - 1, Find(InfestationRules.ReplicatorKey).Count);
            Assert.GreaterOrEqual(Enemies().Count, 8);
        }
    }
}
