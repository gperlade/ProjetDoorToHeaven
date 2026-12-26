using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Moral en mission (étape 66), en mode Play : des deux côtés, un point d'action en moins et une visée moins bonne.</summary>
    public sealed class MoralePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator SeeingAComradeFall_CostsOneActionPoint_AndSomeAim()
        {
            BeginCampaign(MissionType.Elimination, 4290);
            yield return StartMission(MissionType.Elimination, 4290);
            MoraleSettings settings = ScriptableObject.CreateInstance<MoraleSettings>();
            settings.SetChances(100, 0, 100, 100);
            RemoveEnemies(2);
            foreach (UnitMorale morale in Object.FindObjectsByType<UnitMorale>())
            {
                Assert.IsNotNull(morale.Settings, morale.name);
                morale.Configure(settings);
            }
            List<Unit> enemies = Enemies();
            Unit guard = enemies[0];
            SetType(guard, "unas"); // au contact seulement : il ne peut blesser personne de loin
            PlaceNextTo(enemies[1], guard.GridPosition);
            Unit soldier = SquadUnits()[0];
            Unit comrade = SquadUnits()[1];

            // Un ennemi voit tomber un des siens : il joue son tour avec un seul point.
            enemies[1].GetComponent<Health>().TakeDamage(99);
            Assert.IsTrue(guard.GetComponent<UnitMorale>().IsActive);
            Assert.IsFalse(soldier.GetComponent<UnitMorale>().IsActive);
            var guardPoints = guard.GetComponent<UnitActionPoints>();
            int firstPoints = -1;
            void Watch(UnitActionPoints points) => firstPoints = firstPoints < 0 && turns.Phase == TurnPhase.Enemy ? points.Current : firstPoints;
            guardPoints.Changed += Watch;
            yield return EndTurn();
            guardPoints.Changed -= Watch;
            Assert.AreEqual(1, firstPoints);
            Assert.IsFalse(guard.GetComponent<UnitMorale>().IsActive);

            // Un soldat voit tomber son camarade.
            PlaceNextTo(comrade, soldier.GridPosition);
            comrade.GetComponent<Health>().TakeDamage(99);
            var shaken = soldier.GetComponent<UnitMorale>();
            Assert.IsTrue(shaken.IsActive);
            Assert.IsFalse(shaken.TryShake(), "l'état ne se cumule pas");
            StringAssert.Contains("Secoué : 1 action de moins à son prochain tour, −10 en visée", UnitMorale.Format(soldier));
            var prediction = new ShotPrediction();
            prediction.Compute(grid, soldier, soldier.GetComponent<Combatant>(), guard);
            Assert.AreEqual(-10, Penalty(prediction));
            selection.Select(soldier);
            yield return null;
            StringAssert.Contains("SECOUÉ", GameObject.Find("UnitNameLabel").GetComponent<UnityEngine.UI.Text>().text);

            // L'état est gardé par la sauvegarde en mission.
            UnitSnapshot saved = UnitSnapshots.Capture(soldier);
            Assert.IsTrue(saved.shakenPending);
            shaken.RestoreState(false, false);
            Assert.IsFalse(shaken.IsActive);
            UnitSnapshots.RestoreStatuses(soldier, saved, _ => null);
            Assert.IsTrue(shaken.IsActive);

            guard.GetComponent<UnitStun>().TryStun();
            yield return EndTurn();
            yield return null;
            Assert.AreEqual(1, soldier.GetComponent<UnitActionPoints>().Current);
            Assert.IsTrue(shaken.IsActive, "la visée reste moins bonne pendant ce tour");
            guard.GetComponent<UnitStun>().TryStun();
            yield return EndTurn();
            yield return null;
            Assert.AreEqual(2, soldier.GetComponent<UnitActionPoints>().Current);
            Assert.IsFalse(shaken.IsActive);
            prediction.Compute(grid, soldier, soldier.GetComponent<Combatant>(), guard);
            Assert.AreEqual(0, Penalty(prediction));
            Object.Destroy(settings);
        }

        private static int Penalty(ShotPrediction prediction)
        {
            int total = 0;
            foreach (HitModifier modifier in prediction.Modifiers)
            {
                total += modifier.Label == UnitMorale.Label ? modifier.Value : 0;
            }
            return total;
        }
    }
}
