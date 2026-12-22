using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Phase de déploiement (GameDesign, section « Phase de déploiement »).</summary>
    public sealed class DeploymentTests
    {
        private sealed class FakeOccupant : IGridOccupant
        {
            public string OccupantName => "Test";
        }

        private GameObject turnObject;

        [TearDown]
        public void TearDown()
        {
            if (turnObject != null)
            {
                Object.DestroyImmediate(turnObject);
            }
        }

        [Test]
        public void Placement_Rules()
        {
            var soldier = new FakeOccupant();
            var other = new FakeOccupant();

            Assert.AreEqual(DeploymentPlacement.Move, DeploymentRules.GetPlacement(true, true, null, false, soldier), "Case libre de la zone.");
            Assert.AreEqual(DeploymentPlacement.Swap, DeploymentRules.GetPlacement(true, true, other, true, soldier), "Autre soldat : échange.");
            Assert.AreEqual(DeploymentPlacement.None, DeploymentRules.GetPlacement(true, true, soldier, true, soldier), "Sa propre case.");
            Assert.AreEqual(DeploymentPlacement.Invalid, DeploymentRules.GetPlacement(false, true, null, false, soldier), "Hors de la zone.");
            Assert.AreEqual(DeploymentPlacement.Invalid, DeploymentRules.GetPlacement(true, false, null, false, soldier), "Case impraticable.");
            Assert.AreEqual(DeploymentPlacement.Invalid, DeploymentRules.GetPlacement(true, true, other, false, soldier), "Occupée par un garde.");
            Assert.AreEqual(DeploymentPlacement.Invalid, DeploymentRules.GetPlacement(true, true, null, false, null), "Aucun soldat sélectionné.");
        }

        [Test]
        public void TurnManager_DeploymentThenTurnOne()
        {
            turnObject = new GameObject("TurnManager");
            TurnManager turns = turnObject.AddComponent<TurnManager>();
            Assert.AreEqual(TurnPhase.Player, turns.Phase, "Sans déploiement : le tour 1 commence tout de suite.");
            Assert.IsFalse(turns.StartMission(), "Pas de déploiement en cours.");

            turns.SetStartsWithDeployment(true);
            Assert.IsTrue(turns.IsDeployment);
            Assert.IsFalse(turns.IsPlayerTurn, "Pendant le déploiement, aucune action de combat.");
            Assert.IsFalse(turns.CanEndTurn);

            int phaseChanges = 0;
            turns.PhaseChanged += phase => phaseChanges++;
            Assert.IsTrue(turns.StartMission());
            Assert.AreEqual(TurnPhase.Player, turns.Phase);
            Assert.AreEqual(1, turns.TurnNumber);
            Assert.AreEqual(1, phaseChanges);
            Assert.IsFalse(turns.EndTurn(), "La touche Entrée qui lance la mission ne termine pas aussi le tour 1.");
            Assert.IsFalse(turns.StartMission(), "Déjà lancée.");
        }
    }
}
