using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests.PlayMode
{
    /// <summary>Habitants cachés dans un village (étape 149), en mode Play : les trouver, leur parler, ne pas les faire sauter.</summary>
    public sealed class InhabitantPlayModeTests : MissionPlayModeTestBase
    {
        private const int Seed = 37;

        private static void InVillage(MissionPlan plan)
        {
            plan.site = SiteKind.Village;
            plan.inhabitants = 3;
        }

        /// <summary>Un soldat qui n'est pas Archéologue (ou qui l'est).</summary>
        private Unit FindSpeaker(bool scholar)
        {
            Unit speaker = SquadUnits().Find(unit => UnitClass.CanDecipher(unit) == scholar);
            Assert.IsNotNull(speaker);
            return speaker;
        }

        private IEnumerator GoTo(Unit soldier, Villager person)
        {
            PlaceNextTo(soldier, person.Cell);
            soldier.GetComponent<UnitActionPoints>().Refill();
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            selection.Select(soldier);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Inhabitants_AreFound_ThenHelpTheSquad()
        {
            yield return StartMission(MissionType.Elimination, Seed, 1, InVillage);
            InhabitantController inhabitants = builder.Inhabitants;
            Assert.IsNotNull(inhabitants);
            Assert.AreEqual(3, inhabitants.People.Count);
            Assert.AreEqual("Habitants : 3 à trouver", inhabitants.FormatHud());
            foreach (Villager person in inhabitants.People)
            {
                Assert.IsFalse(person.IsShown, "caché");
                Assert.IsTrue(grid.GetCell(person.Cell).IsOccupied, "sa case est prise");
            }
            var labels = Object.FindAnyObjectByType<InhabitantLabels>();
            Assert.AreEqual(3, labels.Labels.Count);
            foreach (Unit enemy in Enemies())
            {
                enemy.GetComponent<Health>().SetMaxHealth(100);
            }

            // Un soldat blessé s'approche : il voit l'habitant, qui le soigne.
            Unit soldier = FindSpeaker(false);
            Health health = soldier.GetComponent<Health>();
            health.TakeDamage(3);
            int wounded = health.Current;
            yield return GoTo(soldier, inhabitants.People[0]);
            Assert.IsTrue(inhabitants.People[0].IsShown, "trouvé");
            Assert.GreaterOrEqual(inhabitants.Waiting, 1);
            Assert.IsTrue(labels.Labels[0].enabled);
            Assert.AreEqual("HABITANT\n▼", labels.Labels[0].text);
            Assert.AreSame(inhabitants, interact.Available);
            Assert.AreEqual("PARLER À L'HABITANT", interact.Available.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(1, soldier.GetComponent<UnitActionPoints>().Current);
            Assert.AreEqual(Mathf.Min(health.Max, wounded + InhabitantHelpRules.HerbsHealing), health.Current);
            Assert.AreEqual(VillagerState.Saved, inhabitants.People[0].State);
            Assert.AreEqual(1, inhabitants.Met);
            Assert.IsFalse(grid.GetCell(inhabitants.People[0].Cell).IsOccupied, "il s'enfuit");
            yield return null;
            Assert.IsFalse(labels.Labels[0].enabled);

            // Le deuxième montre tous les ennemis que l'équipe ne voit pas.
            var ghosts = Object.FindAnyObjectByType<EnemyGhostView>();
            yield return GoTo(soldier, inhabitants.People[1]);
            int hidden = 0;
            foreach (UnitVisibility enemy in Object.FindAnyObjectByType<SquadVision>().Enemies)
            {
                hidden += InhabitantController.CanBeShown(enemy) ? 1 : 0;
            }
            Assert.Greater(hidden, 0);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(hidden, ghosts.ActiveGhostCount);

            // L'Archéologue parle sa langue : une adresse et des matériaux.
            yield return GoTo(FindSpeaker(true), inhabitants.People[2]);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsEmpty(inhabitants.FormatHud(), "plus personne à trouver");
            InhabitantReport report = inhabitants.CreateReport(false, true);
            Assert.AreEqual(3, report.helped);
            Assert.IsTrue(report.address);
            Assert.AreEqual(InhabitantHelpRules.GiftTrinium, report.trinium);
            Assert.IsFalse(report.freed, "il reste des ennemis");
            Assert.IsFalse(inhabitants.CreateReport(false, false).address, "personne n'est rentré le dire");
        }

        [UnityTest]
        public IEnumerator KilledByTheGlider_IsNotOurFault()
        {
            yield return StartMission(MissionType.Elimination, Seed, 1, InVillage);
            InhabitantController inhabitants = builder.Inhabitants;
            Villager person = inhabitants.People[0];
            yield return GoTo(SquadUnits()[0], person);
            Object.FindAnyObjectByType<GrenadeThrower>().Strafe(person.Cell, 1, 0, _ => true, UnitTeam.Player);
            Assert.AreEqual(VillagerState.Lost, person.State);
            Assert.AreEqual(0, inhabitants.Victims);
        }

        [UnityTest]
        public IEnumerator InCampaign_AnExplosionKills_ASaveRemembers_AndTheOthersComeOut()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, Seed);
            InVillage(CampaignSession.PendingMissionPlan);
            yield return StartMission(MissionType.Elimination, Seed, 1, InVillage);
            InhabitantController inhabitants = builder.Inhabitants;
            Unit soldier = SquadUnits()[0];
            Villager victim = inhabitants.People[0], other = inhabitants.People[1];
            var thrower = Object.FindAnyObjectByType<GrenadeThrower>();

            // Tant que personne ne l'a vu, une explosion ne le tue pas et rien ne le trahit.
            Assert.IsEmpty(InhabitantController.FormatBlastWarning(new[] { victim.Cell }));
            thrower.Detonate(soldier, victim.Cell, 1, 0);
            Assert.AreEqual(VillagerState.Waiting, victim.State);

            yield return GoTo(soldier, victim);
            Assert.AreEqual("<color=#FF8A70>ATTENTION : 1 habitant serait tué</color>", InhabitantController.FormatBlastWarning(new[] { victim.Cell }));
            thrower.Strafe(victim.Cell, 1, 1, _ => false, source: soldier);
            Assert.AreEqual(VillagerState.Waiting, victim.State, "un tir venu du ciel n'atteint personne sous un toit");
            thrower.Detonate(soldier, victim.Cell, 1, 0);
            Assert.AreEqual(VillagerState.Lost, victim.State);
            Assert.AreEqual(1, inhabitants.Victims);
            Assert.IsEmpty(InhabitantController.FormatBlastWarning(new[] { victim.Cell }));

            // Sauvegarde : un tué, un trouvé, un caché.
            yield return GoTo(soldier, other);
            var saved = JsonUtility.FromJson<InhabitantSnapshot>(JsonUtility.ToJson(inhabitants.Capture()));
            CollectionAssert.AreEqual(new List<int> { (int)VillagerState.Lost, (int)VillagerState.Waiting, (int)VillagerState.Waiting }, saved.states);
            Assert.IsTrue(saved.found[1]);
            Assert.AreEqual(1, saved.victims);
            other.SetShown(false);
            inhabitants.RestoreState(saved);
            Assert.IsTrue(other.IsShown);

            int trinium = state.trinium, addresses = state.discoveredAddresses.Count;
            foreach (Unit enemy in Enemies())
            {
                Down(enemy);
            }
            yield return WaitUntil(() => state.missionReportPending, "le bilan n'est pas arrivé");
            InhabitantReport report = state.lastMission.inhabitants;
            Assert.AreEqual(3, report.total);
            Assert.AreEqual(2, report.helped, "la zone est sûre : les deux autres sortent");
            Assert.AreEqual(1, report.victims);
            Assert.IsFalse(report.freed);
            Assert.AreEqual(-InhabitantHelpRules.VictimConfidence, report.confidence);
            Assert.GreaterOrEqual(state.trinium, trinium + InhabitantHelpRules.GiftTrinium);
            Assert.Greater(state.discoveredAddresses.Count, addresses);
            Assert.IsNotEmpty(report.designation);
        }
    }
}
