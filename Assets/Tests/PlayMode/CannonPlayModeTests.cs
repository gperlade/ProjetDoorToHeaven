using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Canon de défense goa'uld (étape 94), en mode Play : corps, tour ennemi, sabotage, piratage, tir pour l'escouade, sauvegarde.</summary>
    public sealed class CannonPlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Tirages toujours égaux à la plus petite valeur (réussite), ou à la plus grande (échec).</summary>
        private sealed class FixedRoll : IRandomSource
        {
            private readonly bool lowest;

            public FixedRoll(bool lowestValue) => lowest = lowestValue;

            public int Range(int minInclusive, int maxExclusive) => lowest ? minInclusive : maxExclusive - 1;
        }

        private static EnemyAwareness Awareness => Object.FindAnyObjectByType<EnemyAwareness>();

        private static Unit FindCannon()
        {
            foreach (Unit enemy in Object.FindAnyObjectByType<EnemyAwareness>().Enemies)
            {
                if (UnitEnemyType.IsStationary(enemy))
                {
                    return enemy;
                }
            }
            Assert.Fail("aucun canon sur la carte");
            return null;
        }

        private Unit FindSoldier(bool hacker)
        {
            foreach (Unit unit in SquadUnits())
            {
                if (UnitClass.CanHack(unit) == hacker)
                {
                    return unit;
                }
            }
            Assert.Fail("aucun soldat de ce genre dans l'escouade");
            return null;
        }

        private void Prepare(Unit soldier)
        {
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            Object.FindAnyObjectByType<SquadVision>().Refresh();
        }

        /// <summary>Partie d'essai avec un Scientifique ; avec une campagne en cours, la scène joue la mission de la campagne.</summary>
        private static CampaignState BeginCannonMission(int seed)
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, seed);
            state.soldiers[1].classId = "Class_Scientifique";
            state.missionPlan.timeOfDay = TimeOfDay.Day;
            state.missionPlan.threatLevel = 3;
            state.missionPlan.cannons = 1;
            return state;
        }

        /// <summary>Laisse le canon et un autre ennemi, qui attend sur place.</summary>
        private static void KeepCannonAndOneGuard(Unit cannon, out Unit guard)
        {
            guard = null;
            foreach (Unit enemy in Enemies())
            {
                if (enemy == cannon)
                {
                    continue;
                }
                if (guard == null)
                {
                    guard = enemy;
                }
                else
                {
                    enemy.MarkEliminated();
                }
            }
            SetBehavior(new List<Unit> { guard }, EnemyGroupBehavior.Assault);
        }

        [UnityTest]
        public IEnumerator TheCannon_NeverMoves_ShootsOnce_AndIsSabotagedByHand()
        {
            yield return StartMission(MissionType.Elimination, 9401, 3, plan => plan.cannons = 1);
            Unit cannon = FindCannon();
            StringAssert.StartsWith("Canon de défense ", cannon.DisplayName);
            Assert.IsNotNull(cannon.GetComponent<CannonView>());
            Assert.IsNull(cannon.GetComponentInChildren<Animator>(), "le modèle humain est éteint");
            Assert.AreEqual(0, cannon.GetComponent<UnitMovement>().MovementRange);
            KeepCannonAndOneGuard(cannon, out Unit guard);
            guard.MarkEliminated();

            // Un soldat à découvert devant le canon en alerte : un tir, puis la vigilance.
            List<GridPosition> lane = FindOpenLane(8);
            Unit soldier = FindSoldier(false);
            Assert.IsTrue(cannon.PlaceAt(lane[0]));
            Assert.IsTrue(soldier.PlaceAt(lane[6]));
            Prepare(soldier);
            Object.FindAnyObjectByType<ShotController>().SetRandomSource(new FixedRoll(false)); // tout rate
            Awareness.AlertForTests(cannon.GetComponent<EnemyGroupMember>().GroupId, true);
            int shotsFired = 0;
            Object.FindAnyObjectByType<EnemyTurnController>().ShotAnnounced += (shooter, target, chance) => shotsFired += shooter == cannon ? 1 : 0;
            yield return EndTurn();
            Assert.AreEqual(1, shotsFired);
            Assert.IsTrue(cannon.GetComponent<UnitOverwatch>().IsActive, "il surveille après son tir");
            Assert.AreEqual(lane[0], cannon.GridPosition);

            // Au contact, un soldat qui n'est pas Scientifique le met hors service.
            Assert.IsTrue(soldier.PlaceAt(lane[1]));
            Prepare(soldier);
            yield return null;
            Assert.AreEqual(CannonInteraction.SabotageLabel, interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(cannon.IsEliminated);
            Assert.IsFalse(cannon.IsHacked);
            Assert.AreSame(soldier, cannon.GetComponent<Health>().LastAttacker);
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
        }

        [UnityTest]
        public IEnumerator TheScientist_HacksTheCannon_WhichThenShootsForTheSquad()
        {
            CampaignState state = BeginCannonMission(9402);
            yield return StartMission(MissionType.Elimination, 9402, 3);
            Unit cannon = FindCannon(), scientist = FindSoldier(true);
            KeepCannonAndOneGuard(cannon, out Unit guard);
            List<GridPosition> lane = FindOpenLane(8);
            Assert.IsTrue(cannon.PlaceAt(lane[2]));
            Assert.IsTrue(scientist.PlaceAt(lane[7]));
            Prepare(scientist);
            var shots = Object.FindAnyObjectByType<ShotController>();
            yield return null;
            StringAssert.StartsWith(CannonInteraction.HackLabel + " (65", interact.Available?.Label);

            // Raté : un point perdu, et le canon est en alerte.
            shots.SetRandomSource(new FixedRoll(false));
            Assert.IsTrue(interact.TryInteract());
            Assert.IsFalse(cannon.IsHacked);
            Assert.IsTrue(Awareness.IsEnemyAlerted(cannon));
            Assert.AreEqual(1, scientist.GetComponent<UnitActionPoints>().Current);

            shots.SetRandomSource(new FixedRoll(true));
            yield return WaitUntil(() => interact.CanInteract, "le second essai est refusé");
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(cannon.IsHacked);
            Assert.IsTrue(cannon.IsPlacedOnGrid, "il reste sur sa case");
            Assert.IsFalse(TargetFinder.IsInPlay(cannon));
            Assert.AreSame(cannon, grid.GetCell(lane[2]).Occupant);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "il reste un garde");
            Assert.IsFalse(cannon.transform.Find("HealthBar").gameObject.activeSelf, "la barre de vie est cachée");

            // Le garde, en alerte et vu, est la cible du canon juste après le tour du joueur. Un tir parfait l'abat.
            Assert.IsTrue(guard.PlaceAt(lane[0]));
            guard.GetComponent<Health>().TakeDamage(guard.GetComponent<Health>().Current - 1);
            guard.GetComponent<UnitArmor>().Configure(null);
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            Awareness.AlertForTests(guard.GetComponent<EnemyGroupMember>().GroupId, true);
            Unit shotAt = null;
            Object.FindAnyObjectByType<EnemyTurnController>().HackedShotAnnounced += (shooter, target, chance) => shotAt = target;
            yield return WaitUntil(() => turns.CanEndTurn, "réaction sans fin");
            guard.PlaceAt(lane[0]);
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            Assert.IsTrue(turns.EndTurn());
            yield return WaitUntil(() => mission.Outcome != MissionOutcome.InProgress, "le canon n'a pas abattu le garde");
            Assert.AreSame(guard, shotAt);
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);

            yield return WaitUntil(() => state.missionReportPending, "le bilan n'est pas arrivé");
            Assert.IsEmpty(state.lastMission.capturedEnemies, "un canon n'est pas un prisonnier");
            Assert.AreEqual(2, state.lastMission.FindResult(2).kills, "le canon et le garde comptent pour le Scientifique");
        }

        [UnityTest]
        public IEnumerator AHackedCannon_IsStillThere_AfterASave()
        {
            BeginCannonMission(9403);
            yield return StartMission(MissionType.Elimination, 9403, 3);
            Unit cannon = FindCannon(), scientist = FindSoldier(true);
            PlaceNextTo(scientist, cannon.GridPosition);
            Prepare(scientist);
            yield return null;
            Assert.AreEqual(CannonInteraction.HackLabel, interact.Available?.Label, "à coup sûr au contact");
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(cannon.IsHacked);
            string cannonName = cannon.name, scientistName = scientist.name;
            GridPosition cell = cannon.GridPosition;
            yield return WaitUntil(() => turns.CanEndTurn, "réaction sans fin");

            UnitSnapshot saved = UnitSnapshots.Capture(cannon);
            Assert.IsTrue(saved.hacked && saved.placed && saved.detained);
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Unit restored = GameObject.Find(cannonName).GetComponent<Unit>();
            Assert.IsTrue(restored.IsHacked);
            Assert.IsTrue(restored.gameObject.activeInHierarchy);
            Assert.AreEqual(cell, restored.GridPosition);
            Assert.AreEqual(scientistName, restored.Captor.name);
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(restored));
        }
    }
}
