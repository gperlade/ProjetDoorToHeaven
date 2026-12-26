using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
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
    /// <summary>Ashrak en mode Play (étape 89) : invisible, il attend l'alerte, frappe sa cible, puis tout le monde le voit.</summary>
    public sealed class AshrakPlayModeTests : MissionPlayModeTestBase
    {
        private static void Hunt(MissionPlan plan) => plan.ashrak = true;

        private static UnitCloak FindAshrak()
        {
            UnitCloak cloak = Object.FindAnyObjectByType<UnitCloak>();
            Assert.IsNotNull(cloak, "l'Ashrak est sur la carte");
            return cloak;
        }

        /// <summary>L'Ashrak reste seul, avec le dernier garde de la carte, qui ne bouge pas et ne voit personne.</summary>
        private void KeepOnly(UnitCloak ashrak)
        {
            foreach (Unit enemy in Enemies())
            {
                if (enemy != ashrak.Unit)
                {
                    enemy.MarkEliminated();
                }
            }
        }

        [UnityTest]
        public IEnumerator HeIsInvisible_UntilASoldierIsClose()
        {
            yield return StartMission(MissionType.Recovery, 4244, 3, Hunt);
            UnitCloak ashrak = FindAshrak();
            Assert.AreEqual("Ashrak", ashrak.Unit.DisplayName);
            KeepOnly(ashrak);
            List<GridPosition> lane = FindOpenLane(9);
            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(ashrak.Unit.PlaceAt(lane[8]));
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            foreach (Unit other in SquadUnits())
            {
                if (other != soldier)
                {
                    other.MarkEliminated();
                }
            }
            var vision = Object.FindAnyObjectByType<SquadVision>();
            var targeting = Object.FindAnyObjectByType<TargetingController>();
            vision.Refresh();
            Assert.IsTrue(vision.IsCellSeen(lane[8]), "la case est bien en vue");
            Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(ashrak.Unit));
            Assert.IsTrue(UnitCloak.IsHidden(ashrak.Unit));
            var targets = new List<Unit>();
            TargetFinder.FindVisibleTargets(grid, soldier, new[] { ashrak.Unit }, 20f, ~0, targets);
            Assert.IsEmpty(targets, "impossible à viser");

            // Il ne donne pas l'alerte : l'équipe reste dissimulée.
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.CheckForVisibleSoldiers();
            Assert.IsFalse(awareness.IsAlerted);

            Assert.IsTrue(soldier.PlaceAt(lane[4]));
            vision.Refresh();
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(ashrak.Unit), "deviné à 4 cases");
            Assert.IsTrue(ashrak.IsUp, "l'appareil marche toujours");
            Assert.IsTrue(soldier.PlaceAt(lane[3]));
            vision.Refresh();
            Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(ashrak.Unit), "à 5 cases, plus rien");

            // Une grenade l'atteint : l'appareil est déréglé, tout le monde le voit.
            DamageRules.ApplyDamage(ashrak.Unit, 2, false, false, soldier);
            Assert.IsFalse(ashrak.IsUp);
            Assert.IsTrue(ashrak.IsJammed);
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(ashrak.Unit));
            Assert.IsFalse(UnitCloak.IsHidden(ashrak.Unit));
        }

        [UnityTest]
        public IEnumerator OnceTheFightStarts_HeStrikesHisPrey_AndIsSeen()
        {
            yield return StartMission(MissionType.Recovery, 4244, 3, Hunt);
            UnitCloak ashrak = FindAshrak();
            KeepOnly(ashrak);
            List<GridPosition> lane = FindOpenLane(9);
            List<Unit> squad = SquadUnits();
            Unit prey = squad[1];
            Assert.IsTrue(squad[0].PlaceAt(lane[1]));
            Assert.IsTrue(prey.PlaceAt(lane[0]));
            Assert.IsTrue(ashrak.Unit.PlaceAt(lane[8]));
            ashrak.SetPrey(prey);
            foreach (Unit soldier in squad)
            {
                soldier.GetComponent<Health>().SetMaxHealth(30);
                if (soldier != squad[0] && soldier != prey)
                {
                    soldier.MarkEliminated();
                }
            }
            string announced = null;
            var enemyTurn = Object.FindAnyObjectByType<EnemyTurnController>();
            enemyTurn.HunterAnnounced += unit => announced = unit.DisplayName;
            var struck = new List<Unit>();
            enemyTurn.MeleeAnnounced += (attacker, target, attack) => struck.Add(target);

            yield return EndTurn();
            Assert.IsNull(announced, "personne n'a donné l'alerte : il attend");
            Assert.AreEqual(lane[8], ashrak.Unit.GridPosition);

            // L'alerte est donnée ailleurs : il entre en chasse et frappe sa cible, pas le soldat devant elle.
            Object.FindAnyObjectByType<EnemyAwareness>().AlertForTests(1);
            yield return EndTurn();
            Assert.AreEqual("Ashrak", announced);
            Assert.AreEqual(1, struck.Count, "une seule frappe");
            Assert.AreSame(prey, struck[0]);
            Assert.Less(prey.GetComponent<Health>().Current, 30);
            Assert.IsFalse(ashrak.IsUp);
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(ashrak.Unit), "il vient de frapper : visible pendant tout le tour du joueur");

            // Personne ne le touche : il se camoufle et frappe encore. Touché ensuite, il reste visible.
            yield return EndTurn();
            Assert.AreEqual(2, struck.Count);
            DamageRules.ApplyDamage(ashrak.Unit, 1, false, false, prey);
            Assert.IsTrue(ashrak.IsJammed);
            yield return EndTurn();
            Assert.IsFalse(ashrak.IsJammed, "réparé pour la fois suivante");
            Assert.AreEqual(3, struck.Count);
        }

        [UnityTest]
        public IEnumerator FarAway_HeApproachesWithoutBeingNoticed()
        {
            yield return StartMission(MissionType.Recovery, 4244, 3, Hunt);
            UnitCloak ashrak = FindAshrak();
            KeepOnly(ashrak);
            List<Unit> squad = SquadUnits();
            ashrak.SetPrey(squad[0]);
            GridPosition start = ashrak.Unit.GridPosition;
            Object.FindAnyObjectByType<EnemyAwareness>().AlertForTests(1);
            float before = Vector3.Distance(ashrak.transform.position, squad[0].transform.position);
            Assert.Greater(before, 22f, "trop loin pour frapper ce tour-ci");
            yield return EndTurn();
            Assert.AreNotEqual(start, ashrak.Unit.GridPosition);
            Assert.Less(Vector3.Distance(ashrak.transform.position, squad[0].transform.position), before);
            foreach (Unit soldier in squad)
            {
                Assert.Greater(Vector3.Distance(ashrak.transform.position, soldier.transform.position), UnitCloak.RevealRadius, "hors de la zone où on le devine");
            }
            Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(ashrak.Unit));
            Assert.AreEqual("UN ASHRAK EST ICI, INVISIBLE — il vient pour Bravo", EnemyActionAnnouncer.FormatHunter("Bravo"));

            // Sauvegarde en mission : l'état du camouflage est gardé.
            DamageRules.ApplyDamage(ashrak.Unit, 1, false, false, squad[0]);
            UnitSnapshot saved = UnitSnapshots.Capture(ashrak.Unit);
            Assert.IsFalse(saved.cloaked);
            Assert.IsTrue(saved.cloakJammed);
            ashrak.RestoreState(true, false);
            Assert.IsTrue(ashrak.IsUp);
        }

        [UnityTest]
        public IEnumerator Overwatch_CatchesHimAtTheLastMoment()
        {
            yield return StartMission(MissionType.Recovery, 4244, 3, Hunt);
            UnitCloak ashrak = FindAshrak();
            KeepOnly(ashrak);
            List<GridPosition> lane = FindOpenLane(9);
            List<Unit> squad = SquadUnits();
            Assert.IsTrue(squad[0].PlaceAt(lane[0]));
            Assert.IsTrue(ashrak.Unit.PlaceAt(lane[8]));
            squad[0].GetComponent<Health>().SetMaxHealth(30);
            for (int i = 1; i < squad.Count; i++)
            {
                squad[i].MarkEliminated();
            }
            var distances = new List<float>();
            Object.FindAnyObjectByType<ReactionFireController>().ReactionShotAnnounced += (shooter, target, chance)
                => distances.Add(Vector3.Distance(target.transform.position, shooter.transform.position));
            squad[0].GetComponent<UnitOverwatch>().Activate(Vector3.right);
            Object.FindAnyObjectByType<EnemyAwareness>().AlertForTests(1);
            yield return EndTurn();
            Assert.AreEqual(1, distances.Count, "un tir de réaction");
            Assert.LessOrEqual(distances[0], UnitCloak.RevealRadius + 0.6f, "seulement de près");
        }
    }
}
