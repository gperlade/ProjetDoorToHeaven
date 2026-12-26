using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Caches ennemies (étape 71), en mode Play : prise par un soldat, évacuation, sauvegarde, matériaux dans le rapport.</summary>
    public sealed class CachePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Cache_IsTaken_TheOtherIsEvacuated_AndTheHaulComesHome()
        {
            CampaignState state = BeginCampaign(MissionType.Recovery, 5120);
            int naquadah = state.naquadah, trinium = state.trinium;
            yield return StartMission(MissionType.Recovery, 5120);
            CacheController caches = builder.Caches;
            Assert.IsNotNull(caches);
            Assert.AreEqual(2, caches.Remaining);
            MissionCache first = caches.Caches[0], second = caches.Caches[1];
            Assert.AreEqual(4, first.Naquadah);
            Assert.AreEqual(4, second.Trinium);
            foreach (MissionCache cache in caches.Caches)
            {
                Assert.IsTrue(grid.GetCell(cache.Cell).IsWalkable, "un coffre ne bloque pas sa case");
                Assert.That(cache.transform.position.x, Is.EqualTo(grid.GridToWorld(cache.Cell).x).Within(0.01f));
                Assert.That(cache.transform.position.z, Is.EqualTo(grid.GridToWorld(cache.Cell).z).Within(0.01f));
            }
            RemoveEnemies(1);
            yield return null;
            GameObject marker = GameObject.Find("CacheMarker_1");
            Assert.IsNotNull(marker, "un repère à l'écran par coffre");
            StringAssert.StartsWith("NAQUADAH", marker.GetComponent<UnityEngine.UI.Text>().text);

            // Prise : 1 point d'action, une seule fois.
            Unit soldier = SquadUnits()[0];
            selection.Select(soldier);
            Assert.AreNotEqual(first, interact.Available, "trop loin");
            PlaceNextTo(soldier, first.Cell);
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return null;
            Assert.AreSame(first, interact.Available);
            Assert.AreEqual("PRENDRE LE NAQUADAH", first.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(1, soldier.GetComponent<UnitActionPoints>().Current);
            Assert.IsTrue(first.IsTaken);
            Assert.IsFalse(first.gameObject.activeSelf);
            Assert.AreEqual(1, caches.Remaining);
            Assert.AreNotEqual(first, interact.Available);
            yield return null;
            Assert.IsFalse(marker.activeSelf);
            Assert.AreEqual(second.TurnLimit, caches.NextTurnsLeft, "tour 1 compris");
            Assert.AreEqual((4, 0), caches.GetHaul(false));
            Assert.AreEqual((4, 4), caches.GetHaul(true), "zone sécurisée : l'autre aussi");

            // Évacuation à la fin du dernier tour, pas avant.
            var evacuated = new List<MissionCache>();
            CacheController.Evacuated += evacuated.Add;
            while (turns.TurnNumber < second.TurnLimit)
            {
                yield return EndTurn();
                Assert.IsTrue(second.IsAvailable, "tour " + turns.TurnNumber);
            }
            Assert.AreEqual(1, caches.NextTurnsLeft);
            yield return EndTurn();
            CacheController.Evacuated -= evacuated.Add;
            CollectionAssert.AreEqual(new[] { second }, evacuated);
            Assert.IsTrue(second.IsLost);
            Assert.AreEqual(0, caches.Remaining);
            Assert.AreEqual((4, 0), caches.GetHaul(true), "évacuée : perdue pour de bon");

            // Repli sans l'artefact : la cache prise rentre quand même.
            yield return OpenGate(SquadUnits()[0]);
            List<Unit> squad = SquadUnits();
            foreach (Unit unit in squad)
            {
                yield return LeaveThroughGate(unit);
            }
            yield return WaitUntil(() => mission.Outcome != MissionOutcome.InProgress, "mission non terminée");
            Assert.AreEqual(MissionOutcome.Defeat, mission.Outcome);
            yield return WaitUntil(() => !CampaignSession.IsMissionInProgress, "le bilan n'est pas arrivé");
            MissionReport report = CampaignSession.Current.lastMission;
            Assert.AreEqual(MissionEndReason.Withdrawn, report.endReason);
            Assert.AreEqual(4, report.cacheNaquadah);
            Assert.AreEqual(0, report.cacheTrinium);
            Assert.AreEqual(naquadah + 4, CampaignSession.Current.naquadah);
            Assert.AreEqual(trinium, CampaignSession.Current.trinium);
        }

        [UnityTest]
        public IEnumerator Caches_KeepTheirState_AfterAReload()
        {
            BeginCampaign(MissionType.Elimination, 5121);
            yield return StartMission(MissionType.Elimination, 5121);
            CacheController caches = builder.Caches;
            Assert.IsNotNull(caches);
            RemoveEnemies(1);
            Unit soldier = SquadUnits()[0];
            PlaceNextTo(soldier, caches.Caches[0].Cell);
            selection.Select(soldier);
            Assert.IsTrue(interact.TryInteract());
            var saved = new List<CacheSnapshot>();
            caches.Capture(saved);
            Assert.AreEqual(caches.Caches.Count, saved.Count);
            Assert.IsTrue(saved[0].taken);
            Assert.IsFalse(saved[1].taken || saved[1].lost);

            yield return StartMission(MissionType.Elimination, 5121);
            Assert.AreNotSame(caches, builder.Caches);
            Assert.AreEqual(2, builder.Caches.Remaining);
            builder.Caches.RestoreState(saved);
            Assert.AreEqual(1, builder.Caches.Remaining);
            Assert.IsTrue(builder.Caches.Caches[0].IsTaken);
            Assert.IsTrue(builder.Caches.Caches[1].IsAvailable);
        }

        [UnityTest]
        public IEnumerator Defense_HasNoCache()
        {
            BeginCampaign(MissionType.Defense, 5122);
            yield return StartMission(MissionType.Defense, 5122);
            Assert.IsNull(builder.Caches);
        }
    }
}
