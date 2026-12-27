using System.Collections;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Le Trust (étape 145), en mode Play : la fenêtre du vol, l'adresse à la porte, puis ses hommes en mission.</summary>
    public sealed class TrustPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator AStrike_IsAnswered_ThenTheGateOffersTheBase()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            TrustRules rules = settings.StoryRules.Trust;

            // Tous les textes tiennent dans la fenêtre.
            foreach (TrustStrikeKind kind in System.Enum.GetValues(typeof(TrustStrikeKind)))
            {
                CampaignTrust.Ensure(state).strikes = kind == TrustStrikeKind.Money ? 1 : 2;
                yield return ShowNews(state, new StoryNews { type = StoryNewsType.TrustStrike, chapter = (int)kind, detail = "Laboratoire : 3 jours de travail effacés" });
            }
            state.trust.stolenMoney = 120000;
            yield return ShowNews(state, new StoryNews { type = StoryNewsType.TrustFound, chapter = 0, detail = "G4K-731" });
            yield return ShowNews(state, new StoryNews { type = StoryNewsType.TrustFound, chapter = 1, detail = "G4K-731" });
            yield return ShowNews(state, new StoryNews { type = StoryNewsType.TrustFallen });

            state.trust = new TrustState();
            state.storyNews.Clear();
            CampaignTrust.Strike(state, rules, settings.TechnologyRules);
            yield return LoadBase(false);
            Assert.IsNull(GameObject.Find("FundingReportContinueButton"), "il faut choisir");
            long budget = state.budget;
            GameObject.Find("DecisionButton_1").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(budget - rules.InvestigationCost, state.budget);
            Assert.IsTrue(CampaignTrust.IsInvestigating(state));
            Assert.IsFalse(Object.FindAnyObjectByType<FundingReportHud>().IsOpen);

            CampaignTrust.Find(state, rules, settings.DiscoveryRules);
            yield return LoadBase();
            Object.FindAnyObjectByType<GateScreenHud>().Open();
            yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude).Any(text => text.text.Contains("LE TRUST")), "l'adresse est marquée");
            CampaignSession.End();
        }

        private static IEnumerator ShowNews(CampaignState state, StoryNews news)
        {
            state.storyNews.Clear();
            state.storyNews.Add(news);
            yield return LoadBase(false);
            Canvas.ForceUpdateCanvases();
            Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
            Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height, news.type + " " + news.chapter);
            GameObject button = GameObject.Find("DecisionButton_1");
            if (button != null)
            {
                Text label = button.GetComponentInChildren<Text>();
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, label.text);
            }
        }

        [UnityTest]
        public IEnumerator ABaseOfTheTrust_IsHeldByHumans_WhoFightWithOurWeapons()
        {
            yield return StartMission(MissionType.Recovery, 5150, 5, plan => TrustForceRules.Prepare(plan, false));
            Assert.IsFalse(builder.UsesTestMap);
            Assert.AreEqual(SiteKind.EarthOutpost, builder.Layout.Site);
            Assert.AreEqual(0, Object.FindAnyObjectByType<GliderController>().PassesLeft);
            Unit[] all = Object.FindObjectsByType<Unit>(FindObjectsInactive.Include).Where(unit => unit.Team == UnitTeam.Enemy).ToArray();
            Assert.IsTrue(all.All(unit => UnitEnemyType.GetData(unit).IsHuman), "renforts compris");
            Assert.IsTrue(all.Any(unit => unit.IsInReserve), "des renforts attendent");
            Unit agent = Enemies().Find(unit => UnitEnemyType.GetData(unit).Key == CampaignTrust.AgentKey);
            Assert.AreEqual("P90", UnitEnemyType.GetData(agent).Weapon.DisplayName);
            Assert.AreEqual(6, agent.GetComponent<Health>().Max, "un point de vie de plus au niveau 5");

            // Un tour ennemi complet, en contact : personne ne se bloque.
            PlaceNextTo(agent, SquadUnits()[0].GridPosition);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(agent), true);
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
            yield return EndTurn();
            Assert.AreEqual(2, turns.TurnNumber);
        }

        [UnityTest]
        public IEnumerator TheHeadquarters_IsHeldByTheDirector_BehindAShield()
        {
            yield return StartMission(MissionType.Elimination, 5151, 6, plan => TrustForceRules.Prepare(plan, true));
            Unit director = Enemies().Find(unit => UnitEnemyType.GetData(unit).Key == CampaignTrust.DirectorKey);
            Assert.IsNotNull(director);
            Assert.AreEqual("Directeur du Trust", director.DisplayName);
            Assert.IsTrue(director.TryGetComponent(out UnitEnergyShield shield) && shield.Current > 0);
            Assert.AreEqual(2, Enemies().Count(unit => unit.GetComponent<EnemyGroupMember>().GroupId == director.GetComponent<EnemyGroupMember>().GroupId
                && UnitEnemyType.GetData(unit).Key == CampaignTrust.CommandoKey));
        }
    }
}
