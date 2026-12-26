using System.Collections;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Liste « À FAIRE » dans la vraie scène de la base (étape 95).</summary>
    public sealed class AgendaPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Rows_OpenTheirWindow_AndLeaveOnceDone()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            state.soldiers[0].rank = 1;
            state.soldiers[0].skills.Clear();
            state.captives.Add(new CapturedSoldier { soldierId = 99, hoursLeft = 30, address = new DiscoveredAddress { designation = "P4X-111" } });
            yield return LoadBase();

            var agenda = Object.FindAnyObjectByType<AgendaHud>();
            Assert.IsTrue(agenda.IsShown);
            Assert.IsTrue(agenda.Items[0].IsUrgent);
            Assert.IsTrue(agenda.Rows[0].gameObject.activeInHierarchy);
            StringAssert.StartsWith("Soldat prisonnier", agenda.Rows[0].GetComponentInChildren<Text>().text);
            agenda.Rows[0].onClick.Invoke();
            var gate = Object.FindAnyObjectByType<GateScreenHud>();
            Assert.IsTrue(gate.IsOpen);
            gate.Close();

            int promotion = agenda.Items.ToList().FindIndex(item => item.Text == "1 promotion à choisir");
            agenda.Rows[promotion].onClick.Invoke();
            var personnel = Object.FindAnyObjectByType<PersonnelHud>();
            Assert.IsTrue(personnel.IsOpen);
            personnel.Close();

            // La base attaquée n'a plus qu'une chose à faire : la liste se cache.
            state.soldiers[0].rank = 0;
            agenda.Refresh(state);
            Assert.IsFalse(agenda.Items.Any(item => item.Text.Contains("promotion")));
            state.baseAttack.underAttack = true;
            agenda.Refresh(state);
            Assert.IsFalse(agenda.IsShown);
        }
    }
}
