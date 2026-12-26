using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Binôme en mission (étape 64), en mode Play : bonus quand ils sont proches, et quand l'un des deux tombe.</summary>
    public sealed class BondPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator APair_ShootsBetterSideBySide_AndFightsForItsFallen()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4280);
            state.soldiers[1].nickname = "Boussole";
            state.bonds.Add(new SoldierBond { first = 1, second = 2, points = 12, paired = true });
            yield return StartMission(MissionType.Elimination, 4280);
            List<Unit> squad = SquadUnits();
            Unit shooter = squad[0];
            Unit partner = squad[1];
            PlaceNextTo(partner, shooter.GridPosition);
            Assert.IsTrue(shooter.GetComponent<UnitBond>().IsActive);
            Assert.IsTrue(partner.GetComponent<UnitBond>().IsActive);

            var prediction = new ShotPrediction();
            TacticalGrid grid = Object.FindAnyObjectByType<GridManager>().Grid;
            Unit enemy = Enemies()[0];
            prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), enemy);
            Assert.AreEqual(5, Modifier(prediction, "Binôme"));
            prediction.Compute(grid, enemy, enemy.GetComponent<Combatant>(), shooter);
            Assert.AreEqual(-5, Modifier(prediction, "Binôme de la cible"));
            selection.Select(shooter);
            yield return null;
            StringAssert.Contains("BINÔME", GameObject.Find("UnitNameLabel").GetComponent<UnityEngine.UI.Text>().text);
            StringAssert.Contains("Binôme avec Boussole : +5 en visée, +5 en défense", UnitBond.Format(shooter));

            // Trop loin l'un de l'autre : plus de bonus.
            PlaceNextTo(partner, enemy.GridPosition);
            Assert.IsFalse(shooter.GetComponent<UnitBond>().IsActive);
            prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), enemy);
            Assert.AreEqual(0, Modifier(prediction, "Binôme"));
            yield return null;
            StringAssert.DoesNotContain("BINÔME", GameObject.Find("UnitNameLabel").GetComponent<UnityEngine.UI.Text>().text);

            // Boussole tombe : son binôme se bat pour elle pendant deux tours.
            Health health = partner.GetComponent<Health>();
            health.TakeDamage(health.Max);
            prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), enemy);
            Assert.AreEqual(10, Modifier(prediction, "Pour Boussole"));
            StringAssert.Contains("hors de combat", UnitBond.Format(shooter));
        }

        private static int Modifier(ShotPrediction prediction, string label)
        {
            int total = 0;
            foreach (HitModifier modifier in prediction.Modifiers)
            {
                total += modifier.Label == label ? modifier.Value : 0;
            }
            return total;
        }
    }
}
