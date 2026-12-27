using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Trajet sous surveillance (étape 101) : l'avertissement au survol dit la même chose que le tir qui part ensuite.</summary>
    public sealed class ReactionWarningPlayModeTests : PointerPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator ThePreview_WarnsOfTheReactionShot_ThatReallyComes()
        {
            yield return StartMission(MissionType.Elimination, 5170, 1, plan => plan.site = SiteKind.None);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            view = Camera.main;
            moves = Object.FindAnyObjectByType<UnitMoveController>();
            var reactions = Object.FindAnyObjectByType<ReactionFireController>();
            var warning = Object.FindAnyObjectByType<ReactionWarningHud>();
            Assert.IsNotNull(warning);
            RemoveEnemies(1);
            Unit guard = LastEnemy();
            Unit soldier = SquadUnits()[0];
            List<GridPosition> lane = FindOpenLane(10);
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            Assert.IsTrue(guard.PlaceAt(lane[9]));
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            soldier.GetComponent<UnitActionPoints>().Refill();
            soldier.GetComponent<Health>().SetMaxHealth(30);
            // Un garde au zat assommerait le soldat en route : le test ne doit pas dépendre du tirage.
            WeaponData weapon = guard.GetComponent<Combatant>().Weapon;
            if (weapon.StunsTarget)
            {
                weapon = Object.Instantiate(weapon);
                weapon.SetStunsTarget(false);
                guard.GetComponent<Combatant>().SetWeapon(weapon);
            }

            // Un garde au repos ne menace rien.
            yield return RefreshArea(soldier);
            yield return PointAt(grid.GridToWorld(lane[2]));
            Assert.AreEqual(lane[2], PreviewEnd());
            Assert.AreEqual(0, warning.Threats.Count);
            Assert.IsFalse(warning.GetComponent<Text>().enabled);

            // En vigilance vers le soldat : il tirerait dès la première case.
            guard.GetComponent<UnitOverwatch>().Activate(Vector3.left);
            yield return PointAt(grid.GridToWorld(lane[3]));
            Assert.AreEqual(lane[3], PreviewEnd());
            Assert.AreEqual(1, warning.Threats.Count);
            ReactionThreat threat = warning.Threats[0];
            Assert.AreSame(guard, threat.Shooter);
            Assert.AreEqual(moves.PreviewPath[1], threat.Cell);
            Assert.IsTrue(warning.GetComponent<Text>().enabled);
            StringAssert.Contains($"TIR DE RÉACTION : {guard.DisplayName} ({threat.HitChance} %)", warning.GetComponent<Text>().text);

            // Tourné de l'autre côté : plus rien. Caché dans le brouillard : l'avertissement ne le trahit pas.
            var path = new List<GridPosition> { lane[0], lane[1], lane[2] };
            var results = new List<ReactionThreat>();
            guard.GetComponent<UnitOverwatch>().Activate(Vector3.right);
            reactions.CollectThreats(soldier, path, results);
            Assert.AreEqual(0, results.Count);
            guard.GetComponent<UnitOverwatch>().Activate(Vector3.left);
            guard.GetComponent<UnitVisibility>().SetVisible(false);
            reactions.CollectThreats(soldier, path, results);
            Assert.AreEqual(0, results.Count);
            guard.GetComponent<UnitVisibility>().SetVisible(true);

            // Le tir part vraiment, une seule fois, avec la chance annoncée.
            int shots = 0, announced = -1;
            reactions.ReactionShotAnnounced += (shooter, target, chance) =>
            {
                shots++;
                announced = chance;
            };
            yield return RightClick();
            yield return WaitUntil(() => !moves.IsAnyUnitMoving && !reactions.IsResolving && soldier.GridPosition == lane[3], "le soldat n'est pas arrivé");
            Assert.AreEqual(1, shots);
            Assert.AreEqual(threat.HitChance, announced);
        }

        [Test]
        public void TheText_ListsEveryChance()
        {
            Assert.AreEqual(string.Empty, ReactionWarningHud.Format(new List<ReactionThreat>()));
            var list = new List<ReactionThreat> { new ReactionThreat(null, default, 35), new ReactionThreat(null, default, 20) };
            StringAssert.Contains("2 TIRS DE RÉACTION (35 et 20 %)", ReactionWarningHud.Format(list));
            list.Add(new ReactionThreat(null, default, 5));
            StringAssert.Contains("3 TIRS DE RÉACTION (35, 20 et 5 %)", ReactionWarningHud.Format(list));
        }
    }
}
