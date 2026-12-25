using System.Collections;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Comptoir d'échange (étape 58) dans la vraie base : bouton gris au début, panier, vente et achat.</summary>
    public sealed class TradePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Base_SellsTheBasket_AndBuysAnOffer()
        {
            CampaignSession.End();
            yield return LoadBase();
            var window = Object.FindAnyObjectByType<TradeHud>();
            var open = GameObject.Find("TradeButton").GetComponent<Button>();
            Assert.IsFalse(open.interactable, "la base ne connaît pas encore le comptoir");
            window.Open();
            Assert.IsFalse(window.IsOpen);

            // Le comptoir se fait connaître : une nouvelle à lire, puis le bouton marche.
            CampaignState state = CampaignSession.Current;
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            state.day = 25;
            CampaignTrade.Progress(state, settings.StoryRules, new System.Random(3));
            yield return LoadBase();
            window = Object.FindAnyObjectByType<TradeHud>();
            open = GameObject.Find("TradeButton").GetComponent<Button>();
            Assert.IsTrue(open.interactable);
            state.naquadah = 6;
            state.trade.demand = CampaignTrade.TriniumId;
            state.trade.offers.Clear();
            state.trade.offers.Add(new TradeOffer { type = TradeOfferType.Trinium, quantity = 12, price = 60000 });
            open.onClick.Invoke();
            Assert.IsTrue(window.IsOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<BaseClock>().IsPaused);

            var sell = GameObject.Find("TradeSellButton").GetComponent<Button>();
            Assert.IsFalse(sell.interactable, "panier vide");
            Click("+");
            Click("+");
            Click("−");
            Assert.AreEqual("VENDRE : +4 000 $", Normalize(sell.GetComponentInChildren<Text>().text));
            Click("TOUT");
            long budget = state.budget;
            sell.onClick.Invoke();
            Assert.AreEqual(budget + 6 * 4000, state.budget);
            Assert.AreEqual(0, state.naquadah);
            StringAssert.Contains(CampaignRules.FormatBudget(state.budget), GameObject.Find("BudgetLabel").GetComponent<Text>().text);

            Click("ACHETER");
            Assert.AreEqual(12, state.trinium);
            Assert.AreEqual(budget + 6 * 4000 - 60000, state.budget);
            Assert.IsTrue(state.trade.offers[0].sold);
            window.Close();
            Assert.IsFalse(window.IsOpen);
        }

        /// <summary>Clique le premier bouton visible du comptoir qui porte ce texte.</summary>
        private static void Click(string text)
        {
            foreach (Button button in GameObject.Find("TradePanel").GetComponentsInChildren<Button>())
            {
                Text label = button.GetComponentInChildren<Text>();
                if (label != null && label.text == text)
                {
                    Assert.IsTrue(button.interactable, text);
                    button.onClick.Invoke();
                    return;
                }
            }
            Assert.Fail("bouton introuvable : " + text);
        }

        /// <summary>Espaces insécables des montants remplacées par des espaces ordinaires.</summary>
        private static string Normalize(string text) => text.Replace('\u00A0', ' ').Replace('\u202F', ' ');
    }
}
