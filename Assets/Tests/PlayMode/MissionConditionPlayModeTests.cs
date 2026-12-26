using System.Collections;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Conditions de mission en mode Play (étape 93) : chaque effet dans la vraie scène, et la météo à l'écran.</summary>
    public sealed class MissionConditionPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Gravity_AndFog_ChangeMovementAndSight()
        {
            yield return StartMission(MissionType.Elimination, 9301);
            Assert.AreEqual(MissionCondition.None, MissionConditions.Current);
            int movement = SquadUnits()[0].GetComponent<UnitMovement>().MovementRange, enemyMovement = LastEnemy().GetComponent<UnitMovement>().MovementRange;
            Assert.AreEqual(20f, Object.FindAnyObjectByType<SquadVision>().VisionRangeInCells, 0.01f);

            yield return StartMission(MissionType.Elimination, 9301, 1, plan => plan.condition = MissionCondition.LowGravity);
            Assert.AreEqual(movement + 2, SquadUnits()[0].GetComponent<UnitMovement>().MovementRange);
            Assert.AreEqual(enemyMovement + 2, LastEnemy().GetComponent<UnitMovement>().MovementRange, "Même effet pour l'ennemi.");
            StringAssert.Contains("Faible gravité", FindObjectiveText());

            yield return StartMission(MissionType.Elimination, 9301, 1, plan => plan.condition = MissionCondition.Fog);
            Assert.AreEqual(12f, Object.FindAnyObjectByType<SquadVision>().VisionRangeInCells, 0.01f);
            Assert.AreEqual(12f, Object.FindAnyObjectByType<EnemyAwareness>().VisionRangeInCells, 0.01f);
            Assert.AreEqual(movement, SquadUnits()[0].GetComponent<UnitMovement>().MovementRange, "La gravité est redevenue normale.");
        }

        [UnityTest]
        public IEnumerator ASandstorm_SpoilsLongShots_AndTheRainFalls()
        {
            yield return StartMission(MissionType.Elimination, 9302, 1, plan =>
            {
                plan.environmentId = EnvironmentChoice.Desert;
                plan.condition = MissionCondition.Sandstorm;
            });
            Assert.IsNotNull(Object.FindAnyObjectByType<WeatherView>().Particles);
            Unit soldier = SquadUnits()[0], enemy = LastEnemy();
            var prediction = new ShotPrediction();
            prediction.Compute(grid, soldier, soldier.GetComponent<Combatant>(), enemy);
            bool found = false;
            foreach (HitModifier modifier in prediction.Modifiers)
            {
                found |= modifier.Label == "Tempête de sable" && modifier.Value == -15;
            }
            Assert.IsTrue(found, "L'ennemi est à plus de 8 cases.");

            yield return StartMission(MissionType.Elimination, 9302, 1, plan => plan.condition = MissionCondition.Rain);
            WeatherView rain = Object.FindAnyObjectByType<WeatherView>();
            for (float end = Time.realtimeSinceStartup + 3f; rain.Particles.particleCount == 0 && Time.realtimeSinceStartup < end;)
            {
                yield return null;
            }
            Assert.Greater(rain.Particles.particleCount, 0);
            Assert.IsTrue(rain.GetComponent<AudioSource>().loop);
        }

        [UnityTest]
        public IEnumerator ASolarFlare_CutsReinforcements_AndADepotIsDangerous()
        {
            yield return StartMission(MissionType.Recovery, 9303, 6);
            int containers = ExplosiveCover.Active.Count, enemies = Enemies().Count;
            Assert.Greater(Object.FindAnyObjectByType<ReinforcementController>().WaveCount, 0);

            yield return StartMission(MissionType.Recovery, 9303, 6, plan => plan.condition = MissionCondition.SolarFlare);
            Assert.AreEqual(0, Object.FindAnyObjectByType<ReinforcementController>().WaveCount);
            Assert.IsTrue(Object.FindAnyObjectByType<EnemyAwareness>().IsRadioSilent);
            Assert.AreEqual(enemies, Enemies().Count);

            yield return StartMission(MissionType.Recovery, 9303, 6, plan => plan.condition = MissionCondition.AmmoDepot);
            Assert.Greater(ExplosiveCover.Active.Count, containers);

            yield return StartMission(MissionType.Recovery, 9303, 6, plan => plan.condition = MissionCondition.Garrison);
            Assert.Greater(Enemies().Count, enemies);
        }

        private static string FindObjectiveText()
        {
            foreach (Text text in Object.FindAnyObjectByType<UI.ObjectiveHud>().GetComponentsInChildren<Text>())
            {
                if (text.text.Contains("gravité"))
                {
                    return text.text;
                }
            }
            return string.Empty;
        }
    }
}
