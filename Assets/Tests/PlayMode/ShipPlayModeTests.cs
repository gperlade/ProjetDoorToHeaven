using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Audio;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Abordage d'un vaisseau goa'uld en mode Play (étape 84) : la scène, les renforts à l'intérieur, le retour, la fenêtre de la porte.</summary>
    public sealed class ShipPlayModeTests : MissionPlayModeTestBase
    {
        private static void Board(MissionPlan plan) => plan.environmentId = EnvironmentChoice.Ship;

        [UnityTest]
        public IEnumerator TheArmedPrometheus_KeepsReinforcementsAway()
        {
            yield return StartMission(MissionType.Recovery, 4243, 5, plan =>
            {
                Board(plan);
                plan.shipCover = true;
            });
            Assert.AreEqual(0, Object.FindAnyObjectByType<ReinforcementController>().WaveCount);
            Assert.Greater(Enemies().Count, 0, "les gardes du vaisseau sont bien là");
        }

        [UnityTest]
        public IEnumerator Aboard_TheArtifactIsTaken_TheRingsWork_AndTheSquadComesBack()
        {
            yield return StartMission(MissionType.Recovery, 4243, 5, Board);
            Assert.IsFalse(builder.UsesTestMap);
            Assert.AreEqual(EnvironmentChoice.Ship, builder.Environment.Id);
            Assert.AreEqual(SiteKind.GoauldShip, builder.Layout.Site);
            Assert.AreEqual(0, Object.FindAnyObjectByType<GliderController>().PassesLeft, "pas de planeur à l'intérieur");
            Assert.AreEqual(SoundId.AmbienceBase, SoundRules.GetAmbience(builder.Plan));
            Assert.Greater(Enemies().Count, 0);
            Time.timeScale = 20f;

            // Les gardes de l'intérieur jouent leur tour sans erreur, alertés ou non.
            yield return EndTurn();
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(Enemies()[0]));
            foreach (Unit soldier in SquadUnits())
            {
                soldier.GetComponent<Health>().SetMaxHealth(500);
            }
            yield return EndTurn();
            foreach (Unit enemy in Enemies()) // les renforts, pas encore là, restent prévus
            {
                enemy.MarkEliminated();
            }

            Unit carrier = SquadUnits()[0];
            PlaceNextTo(carrier, builder.Objective.Cell);
            carrier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(carrier);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(builder.Objective.ShouldLeave);
            var reinforcements = Object.FindAnyObjectByType<ReinforcementController>();
            yield return EndTurn();
            Assert.IsTrue(reinforcements.IsIncoming, "les anneaux du vaisseau s'allument");
            Vector2Int site = new Vector2Int(reinforcements.Site.X, reinforcements.Site.Z);
            Assert.GreaterOrEqual(builder.Layout.GetStructureAt(site.x, site.y), 0, "dans une salle, pas dans le vide");
            yield return EndTurn();
            Assert.Greater(Enemies().Count, 0, "les renforts arrivent par les anneaux");
            RemoveEnemies(1);

            List<Unit> squad = SquadUnits();
            yield return OpenGate(squad[1]);
            foreach (Unit soldier in squad)
            {
                yield return LeaveThroughGate(soldier);
            }
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
        }

        [UnityTest]
        public IEnumerator TheGateWindow_ShowsTheShip_AndHowLongItStays()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            CampaignShips.Sight(state, settings.StoryRules.Ships, settings.DiscoveryRules);
            string designation = state.ship.address.designation;
            state.storyNews.RemoveAll(news => news.type != StoryNewsType.ShipSighted);
            yield return LoadBase(readNews: false);
            AssertBodyFits("soutes");
            state.storyNews.Clear();
            state.storyChapter = settings.StoryChapters.Length - 1;
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Chapter, chapter = state.storyChapter });
            yield return LoadBase(readNews: false);
            AssertBodyFits("salle du trône");
            state.storyNews.Clear();
            yield return LoadBase();
            var destinations = new List<IGateDestination>();
            settings.GetGateDestinations(state, destinations);
            Assert.AreEqual(designation, destinations.Find(destination => CampaignShips.IsShip(state, destination.Designation)).Designation);
            Object.FindAnyObjectByType<GateScreenHud>().Open(designation);
            yield return null;
            string all = string.Empty;
            foreach (Text text in Object.FindObjectsByType<Text>())
            {
                all += text.text + "\n";
            }
            StringAssert.Contains("HA'TAK<", all); // étiquette courte depuis l'étape 168
            StringAssert.Contains("il repart dans 8 j", all);
            StringAssert.Contains("Intérieur d'un vaisseau goa'uld", all);
            CampaignSession.End();
        }

        private static void AssertBodyFits(string expected)
        {
            Canvas.ForceUpdateCanvases();
            Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
            StringAssert.Contains(expected, body.text);
            Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height, "le texte dépasse de la fenêtre");
        }
    }
}
