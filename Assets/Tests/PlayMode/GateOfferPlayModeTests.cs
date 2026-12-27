using System.Collections;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests.PlayMode
{
    /// <summary>
    /// Fenêtre de la porte (étape 168) : le type de mission de chaque monde se lit dans la liste, et la récompense dans le détail, sans passer
    /// sur les symboles de l'adresse. Fenêtre PERSONNEL : une ligne sans PROMOTION utilise la place du bouton.
    /// </summary>
    public sealed class GateOfferPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheGate_NamesTheMissionOfEachWorld_AndWhatItPays()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            state.ship = new ShipSighting
            {
                address = new DiscoveredAddress { designation = "G9H-573", description = "Vaisseau goa'uld en orbite. Un ha'tak de la flotte de Montu.",
                    address = new[] { 2, 5, 9, 14, 21, 30 } },
                hoursLeft = 23
            };
            var gate = Object.FindAnyObjectByType<GateScreenHud>();
            gate.Open("G9H-573");
            yield return null;
            Canvas.ForceUpdateCanvases();
            PersonnelRow[] rows = Object.FindObjectsByType<PersonnelRow>().Where(row => row.name.StartsWith("GateDestinationRow")).ToArray();
            Assert.Greater(rows.Length, 2);
            foreach (PersonnelRow row in rows)
            {
                Assert.AreEqual(2, row.Label.text.Split('\n').Length, row.Label.text);
            }
            Assert.IsTrue(rows.Any(row => row.Label.text.Contains("HA'TAK</color>")));

            Text message = GameObject.Find("GateMessage").GetComponent<Text>();
            StringAssert.Contains("À gagner :", message.text);
            StringAssert.Contains("hyperpropulseur", message.text);
            var corners = new Vector3[4];
            message.rectTransform.GetWorldCorners(corners);
            float top = corners[1].y;
            Text glyph = GameObject.Find("GlyphName7").GetComponent<Text>(); // « 7. Terre » et « point d'origine »
            glyph.rectTransform.GetWorldCorners(corners);
            float bottom = corners[1].y - glyph.preferredHeight * glyph.rectTransform.lossyScale.y;
            Assert.LessOrEqual(top, bottom + 1f, "le texte ne monte pas sur les noms des symboles");
        }

        [UnityTest]
        public IEnumerator ASoldierWithoutPromotion_HasAWiderLine()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            SoldierRecord ready = state.soldiers[0], calm = state.soldiers[1];
            ready.rank = 1;
            ready.skills.Clear();
            calm.rank = 0;
            Assert.Greater(CampaignProgression.GetPendingChoices(ready), 0);
            Object.FindAnyObjectByType<PersonnelHud>().Open();
            yield return null;
            PersonnelRow[] rows = Object.FindObjectsByType<PersonnelRow>().Where(row => row.name.StartsWith("SoldierRow")).ToArray();
            PersonnelRow promoted = rows.First(row => row.Label.text.Contains(ready.FullName));
            PersonnelRow ordinary = rows.First(row => row.Label.text.Contains(calm.FullName));
            Assert.IsTrue(promoted.TertiaryButton.gameObject.activeSelf);
            Assert.IsFalse(ordinary.TertiaryButton.gameObject.activeSelf);
            Assert.Greater(ordinary.Label.rectTransform.rect.width, promoted.Label.rectTransform.rect.width + 100f);
            foreach (PersonnelRow row in new[] { promoted, ordinary })
            {
                float left = new[] { row.PrimaryButton, row.SecondaryButton, row.TertiaryButton, row.FourthButton }.Where(b => b.gameObject.activeSelf)
                    .Min(b => GetX((RectTransform)b.transform, 0));
                Assert.LessOrEqual(GetX(row.Label.rectTransform, 2), left, "le texte s'arrête avant les boutons");
            }
        }

        private static float GetX(RectTransform rect, int corner)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return corners[corner].x;
        }
    }
}
