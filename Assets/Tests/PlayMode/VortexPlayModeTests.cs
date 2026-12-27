using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Vortex de la porte (étape 142) en mode Play : ouvert par nous au DHD, puis par l'ennemi à la base.</summary>
    public sealed class VortexPlayModeTests : MissionPlayModeTestBase
    {
        private readonly List<Unit> swept = new List<Unit>();

        private void OnSwept(IReadOnlyList<Unit> victims) => swept.AddRange(victims);

        [TearDown]
        public void StopListening()
        {
            GateVortex.Swept -= OnSwept;
            swept.Clear(); // la même instance sert aux deux tests
        }

        private static GridPosition At(Vector2Int cell) => new GridPosition(cell.x, cell.y);

        [UnityTest]
        public IEnumerator Dialing_WaitsForOurSoldiers_ThenSweepsTheEnemies()
        {
            yield return StartMission(MissionType.Elimination, 4263, 2, plan => plan.condition = MissionCondition.None);
            GateVortex vortex = builder.Vortex;
            Assert.IsNotNull(vortex);
            GateVortex.Swept += OnSwept;
            List<Unit> squad = SquadUnits(), enemies = Enemies();
            foreach (Unit soldier in squad)
            {
                Assert.IsTrue(!vortex.Contains(soldier) || soldier.PlaceAt(FreeArrivalCell()));
            }
            Unit dialer = squad[0], careless = squad[1], victim = enemies[0], spared = enemies[1];
            Assert.IsTrue(victim.PlaceAt(At(vortex.Cells[4])));
            Assert.IsTrue(careless.PlaceAt(At(vortex.Cells[6])));
            PlaceNextTo(dialer, new GridPosition(builder.Layout.DialDeviceCell.x, builder.Layout.DialDeviceCell.y));
            Object.FindAnyObjectByType<DoorToHeaven.Vision.SquadVision>().Refresh();
            dialer.GetComponent<UnitActionPoints>().Refill();
            selection.Select(dialer);
            yield return null;
            yield return null;

            var view = Object.FindAnyObjectByType<GateVortexView>();
            Assert.IsTrue(view.IsShown);
            StringAssert.StartsWith("DÉGAGEZ LA PORTE\n" + careless.DisplayName, view.Text);
            Assert.AreEqual("DÉGAGEZ LA PORTE", interact.Available?.Label);
            Assert.IsFalse(interact.CanInteract);
            Assert.IsFalse(interact.TryInteract());
            Assert.IsFalse(extraction.IsGateOpen);
            Assert.AreEqual(dialer.GetComponent<UnitActionPoints>().Max, dialer.GetComponent<UnitActionPoints>().Current, "rien n'est dépensé");

            Assert.IsTrue(careless.PlaceAt(FreeArrivalCell()));
            yield return null;
            yield return null;
            Assert.AreEqual("LE VORTEX EMPORTERA\n1 ennemi", view.Text);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(extraction.IsGateOpen);
            Assert.IsTrue(victim.IsEliminated);
            CollectionAssert.AreEqual(new[] { victim }, swept);
            Assert.AreSame(dialer, victim.GetComponent<Health>().LastAttacker, "il compte pour celui qui a composé");
            Assert.IsTrue(FeatRules.Has(TacticalFeats.Active.Done, TacticalFeat.Vortex));
            Assert.IsFalse(spared.IsEliminated);
            Assert.IsFalse(careless.IsEliminated || careless.IsDowned);
            yield return null;
            Assert.IsFalse(view.IsShown, "la porte est ouverte : plus de danger");
            Assert.IsTrue(careless.PlaceAt(At(vortex.Cells[4])), "on peut de nouveau passer devant");
            yield return LeaveThroughGate(careless);
        }

        [UnityTest]
        public IEnumerator TheEnemysVortex_TakesWhoeverStaysInFront_AfterAWarning()
        {
            yield return StartMission(MissionType.BaseDefense, 4243, 1);
            GateVortex vortex = builder.Vortex;
            Assert.IsNotNull(vortex);
            GateVortex.Swept += OnSwept;
            Time.timeScale = 20f;
            Assert.IsFalse(vortex.IsThreatening);
            yield return EndTurn();
            Assert.IsTrue(vortex.IsThreatening, "les chevrons s'allument");

            List<Unit> squad = SquadUnits();
            Unit careless = squad[0], careful = squad[1];
            Assert.IsTrue(careless.PlaceAt(At(vortex.Cells[4])));
            careful.GetComponent<Health>().SetMaxHealth(200);
            foreach (Unit soldier in squad)
            {
                soldier.GetComponent<UnitActionPoints>().TrySpend(1); // chacun a joué : seul le vortex peut encore prévenir
            }
            yield return null;
            yield return null;
            StringAssert.Contains(careless.DisplayName + " sera emporté", Object.FindAnyObjectByType<GateVortexView>().Text);
            var flow = Object.FindAnyObjectByType<TurnFlowHud>();
            Assert.IsFalse(flow.RequestEndTurn(), "la première demande prévient");
            Assert.IsTrue(turns.IsPlayerTurn);
            int next = turns.TurnNumber + 1;
            Assert.IsTrue(flow.RequestEndTurn(), "la seconde termine le tour");
            yield return WaitUntil(() => turns.TurnNumber == next && turns.IsPlayerTurn, "le tour suivant n'a pas commencé");
            CollectionAssert.AreEqual(new[] { careless }, swept);
            Assert.IsTrue(careless.IsEliminated);
            Assert.IsFalse(careless.IsDowned, "personne à secourir");
            Assert.IsFalse(careful.IsEliminated);
            Assert.GreaterOrEqual(Enemies().Count, 2);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
        }
    }
}
