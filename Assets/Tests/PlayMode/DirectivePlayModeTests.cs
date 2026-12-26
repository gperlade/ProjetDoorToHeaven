using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Fenêtre des directives dans la vraie scène de la base (étape 98).</summary>
    public sealed class DirectivePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheWindow_OpensAfterTheNews_AndCanWait()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            state.directives.offers = new List<DirectiveType> { DirectiveType.Healing, DirectiveType.Funding, DirectiveType.Rest };
            state.pendingReports.Add(new FundingReport { year = 2027, month = 1 });
            yield return LoadBase();

            var hud = Object.FindAnyObjectByType<DirectiveHud>();
            Assert.IsFalse(hud.IsOpen, "le bilan passe d'abord");
            ContinueNews();
            Assert.IsTrue(hud.IsOpen);
            StringAssert.Contains("RENFORT MÉDICAL", hud.Texts[0].text);

            GameObject.Find("DirectiveLaterButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(hud.IsOpen);
            Assert.IsTrue(CampaignDirectives.IsPending(state));

            // Le choix attend dans la liste À FAIRE.
            var agenda = Object.FindAnyObjectByType<AgendaHud>();
            agenda.Refresh(state);
            int row = new List<AgendaItem>(agenda.Items).FindIndex(item => item.Target == AgendaTarget.Directive);
            agenda.Rows[row].onClick.Invoke();
            Assert.IsTrue(hud.IsOpen);
            hud.Buttons[2].onClick.Invoke();
            Assert.IsFalse(hud.IsOpen);
            Assert.AreEqual(DirectiveType.Rest, state.directives.active);
            Assert.IsFalse(new List<AgendaItem>(agenda.Items).Exists(item => item.Target == AgendaTarget.Directive), "la liste est à jour");
            Assert.IsTrue(System.Array.Exists(Object.FindObjectsByType<Text>(), text => text.text.Contains("Permissions élargies")), "écrite dans les chantiers");
        }
    }
}
