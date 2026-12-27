using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests.PlayMode
{
    /// <summary>Mondes alliés (étape 150) dans la fenêtre ALLIANCES de la base.</summary>
    public sealed class TreatyPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheSecondPage_ListsTheAlliedWorlds()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            state.treaties.Add(new Treaty { designation = "G1A-111", description = "Forêt tempérée. Un village isolé.", gift = TreatyGift.Research, level = 2, signedDay = 3 });
            var window = Object.FindAnyObjectByType<AllianceHud>();
            window.Open();
            GameObject columns = GameObject.Find("AllianceColumn_1");
            Assert.IsNotNull(columns, "les peuples d'abord");
            Assert.IsNull(GameObject.Find("TreatyPage"));
            Assert.IsNull(GameObject.Find("TreatyTestButton"));
            var page = GameObject.Find("AlliancePageButton").GetComponent<Button>();
            Assert.AreEqual("MONDES ALLIÉS (1)", page.GetComponentInChildren<Text>().text);

            page.onClick.Invoke();
            Assert.IsFalse(columns.activeInHierarchy);
            string list = GameObject.Find("TreatyText").GetComponent<Text>().text;
            StringAssert.Contains("Érudits : laboratoires +10 %", list);
            StringAssert.Contains("alliance scellée", list);
            StringAssert.Contains("1 sur 6", GameObject.Find("AllianceInfo").GetComponent<Text>().text);
            Assert.AreEqual("PEUPLES", page.GetComponentInChildren<Text>().text);

            // Outil de test : un traité de plus à chaque clic, jusqu'au maximum, puis des alliances scellées ; la liste tient dans la page.
            var test = GameObject.Find("TreatyTestButton").GetComponent<Button>();
            for (int i = 0; i < 12; i++)
            {
                state.discoveredAddresses.Add(new DiscoveredAddress { designation = "G" + i + "T-500", description = "Littoral battu par les vents. Traces d'un ancien champ de bataille." });
                test.onClick.Invoke();
            }
            Assert.AreEqual(6, state.treaties.Count);
            Canvas.ForceUpdateCanvases();
            var text = GameObject.Find("TreatyText").GetComponent<Text>();
            Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height, "six mondes tiennent");

            page.onClick.Invoke();
            Assert.IsTrue(columns.activeInHierarchy);
            window.Close();
            window.Open();
            Assert.IsTrue(columns.activeInHierarchy, "toujours les peuples d'abord");
            window.Close();
            CampaignSession.End();
        }
    }
}
