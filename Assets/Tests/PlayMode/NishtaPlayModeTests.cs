using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Nish'ta en mission (étape 119) : le prêtre prend le soldat humain le plus gradé, qui tire sur les siens ; il revient à lui quand on le
    /// secoue, quand le zat le touche, quand le prêtre tombe ou au bout de deux tours.
    /// </summary>
    public sealed class NishtaPlayModeTests : MissionPlayModeTestBase
    {
        private sealed class LowestRoll : IRandomSource
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
        }

        private sealed class HighestRoll : IRandomSource
        {
            public int Range(int minInclusive, int maxExclusive) => maxExclusive - 1;
        }

        private Unit priest;
        private Unit victim;
        private List<Unit> squad;
        private List<GridPosition> lane;

        /// <summary>Un prêtre et l'escouade sur une ligne dégagée ; tous les tirs manquent. La victime est la plus gradée des humains.</summary>
        private IEnumerator MeetThePriest()
        {
            yield return StartMission(MissionType.Elimination, 4263, 4);
            RemoveEnemies(1);
            priest = LastEnemy();
            SetType(priest, PriestRules.Key);
            lane = FindOpenLane(9);
            squad = SquadUnits();
            Assert.GreaterOrEqual(squad.Count, 3);
            Assert.IsTrue(priest.PlaceAt(lane[0]));
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(squad[i].PlaceAt(lane[6 + i]));
                Rank(squad[i]).Configure(i, false, "Essai", "Ess");
                squad[i].GetComponent<Health>().SetMaxHealth(40);
            }
            victim = squad[1];
            Rank(squad[2]).Configure(5, true, "Jaffa", "Jaf"); // le plus gradé, mais son symbiote le protège
            Object.FindAnyObjectByType<ShotController>().SetRandomSource(new HighestRoll());
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(priest), true);
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
            Assert.IsTrue(priest.PlaceAt(lane[0]));
            priest.GetComponent<UnitSuppression>().Apply(1); // il reste sur sa case
            Object.FindAnyObjectByType<EnemySkillController>().SetRandomSource(new LowestRoll());
            Time.timeScale = 20f;
        }

        private static UnitRank Rank(Unit unit) => unit.TryGetComponent(out UnitRank rank) ? rank : unit.gameObject.AddComponent<UnitRank>();

        [UnityTest]
        public IEnumerator ThePriest_TurnsTheBestSoldier_WhoShootsHisComrades_ForTwoTurns()
        {
            yield return MeetThePriest();
            selection.Select(victim);
            var announced = new List<Unit>();
            Object.FindAnyObjectByType<EnemyTurnController>().ControlledShotAnnounced += (soldier, target, chance) =>
            {
                Assert.AreSame(victim, soldier);
                Assert.AreNotSame(victim, target);
                announced.Add(target);
            };
            yield return EndTurn();
            Assert.IsTrue(victim.IsControlled, "le plus gradé des humains ; le Jaffa est insensible");
            var state = victim.GetComponent<UnitNishta>();
            Assert.AreSame(priest, state.Priest);
            Assert.AreEqual(2, state.TurnsLeft);
            Assert.IsEmpty(announced, "il n'a pas encore joué : le joueur a un tour pour réagir");

            // Il n'est plus commandé, ni visé, mais compte toujours parmi les soldats sur le terrain.
            Assert.AreNotSame(victim, selection.SelectedUnit);
            selection.Select(victim);
            Assert.AreNotSame(victim, selection.SelectedUnit);
            Assert.IsFalse(TargetFinder.IsInPlay(victim));
            Assert.IsTrue(TargetFinder.IsExposed(victim), "une explosion le blesse toujours");
            Assert.AreEqual(squad.Count, mission.GetStatus().SoldiersInField);
            var view = Object.FindAnyObjectByType<NishtaView>();
            Assert.AreEqual(1, view.ShownCount);
            yield return null;
            Assert.AreEqual("SOUS NISH'TA · 2 tours", view.GetComponentInChildren<UnityEngine.UI.Text>().text);
            Assert.IsTrue(System.Array.Exists(Object.FindObjectsByType<UnityEngine.UI.Text>(), text => text.text == SquadListHud.ControlledText));

            yield return EndTurn();
            Assert.AreEqual(1, announced.Count, "un tir par tour ennemi");
            Assert.IsTrue(victim.IsControlled);
            Assert.AreEqual(1, state.TurnsLeft);
            yield return EndTurn();
            Assert.AreEqual(2, announced.Count);
            Assert.IsFalse(victim.IsControlled, "le gaz ne fait plus effet");
            Assert.AreEqual(2, victim.GetComponent<UnitActionPoints>().Current, "il a tout son tour");
            Assert.IsTrue(UnitNishta.IsImmune(victim));
            Assert.AreEqual(0, view.ShownCount);
            selection.Select(victim);
            Assert.AreSame(victim, selection.SelectedUnit);
        }

        [UnityTest]
        public IEnumerator AComrade_ShakesHim_AndHeKeepsOneAction()
        {
            yield return MeetThePriest();
            yield return EndTurn();
            Assert.IsTrue(victim.IsControlled);
            Unit friend = squad[0];
            selection.Select(friend);
            Assert.IsTrue(friend.PlaceAt(lane[4])); // trop loin, et sans zat
            yield return null;
            Assert.IsFalse(interact.CanInteract);
            Assert.IsTrue(friend.PlaceAt(lane[6]));
            yield return null;
            Assert.IsTrue(interact.CanInteract);
            Assert.AreEqual(NishtaInteraction.ShakeLabel, interact.Available.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsFalse(victim.IsControlled);
            Assert.AreEqual(UnitNishta.PointsWhenFreed, victim.GetComponent<UnitActionPoints>().Current);
            Assert.AreEqual(1, friend.GetComponent<UnitActionPoints>().Current);

            // Immunisé : le prêtre en prend un autre, ou personne.
            Assert.IsFalse(NishtaRules.CanAffect(victim));
            Assert.AreSame(friend, NishtaRules.ChooseVictim(squad, soldier => true));
            Assert.IsNull(NishtaRules.ChooseVictim(new List<Unit> { friend, squad[2] }, soldier => true), "il faut laisser deux camarades debout");
        }

        [UnityTest]
        public IEnumerator AZatShot_FreesHimFromAfar()
        {
            yield return MeetThePriest();
            yield return EndTurn();
            Unit friend = squad[0];
            Assert.IsTrue(friend.PlaceAt(lane[2]));
            WeaponData zat = priest.GetComponent<Combatant>().Weapon;
            Assert.IsTrue(zat.StunsTarget);
            friend.GetComponent<Combatant>().SetWeapon(zat);
            selection.Select(friend);
            int before = victim.GetComponent<Health>().Current;
            Assert.IsTrue(interact.CanInteract);
            Assert.AreEqual(NishtaInteraction.ZatLabel, interact.Available.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsFalse(victim.IsControlled);
            Assert.AreEqual(before, victim.GetComponent<Health>().Current, "sans le blesser");
        }

        [UnityTest]
        public IEnumerator ThePriestsDeath_FreesHim_AndResistanceIsPossible()
        {
            yield return MeetThePriest();
            Object.FindAnyObjectByType<EnemySkillController>().SetRandomSource(new HighestRoll());
            int resisted = 0;
            Object.FindAnyObjectByType<EnemySkillController>().SkillUsed += (user, target, skill, effect) =>
            {
                Assert.AreEqual(SkillKind.Nishta, skill.Kind);
                Assert.AreEqual(0, effect);
                resisted++;
            };
            yield return EndTurn();
            Assert.AreEqual(1, resisted);
            Assert.IsFalse(victim.IsControlled, "il a résisté");

            UnitNishta.Take(victim, priest, 2);
            Assert.IsTrue(victim.IsControlled);
            priest.GetComponent<Health>().TakeDamage(50, squad[0]);
            Assert.IsFalse(victim.IsControlled);
        }

        [UnityTest]
        public IEnumerator AloneOnTheField_HeComesToHisSenses()
        {
            yield return MeetThePriest();
            UnitNishta.Take(victim, priest, 5);
            foreach (Unit soldier in squad)
            {
                if (soldier != victim)
                {
                    soldier.GetComponent<Health>().TakeDamage(80, priest);
                }
            }
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            yield return EndTurn();
            Assert.IsFalse(victim.IsControlled, "sinon le joueur n'aurait plus personne à commander");
            selection.Select(victim);
            Assert.AreSame(victim, selection.SelectedUnit);
        }
    }
}
