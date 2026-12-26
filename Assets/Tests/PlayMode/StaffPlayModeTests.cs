using System.Collections;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Spécialistes civils dans la vraie scène de la base (étape 108) : ligne À FAIRE, bouton de la fiche d'une salle.</summary>
    public sealed class StaffPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheAgendaRow_ShowsARoom_WhoseButtonAssignsThenHires()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            state.budget = 60000;
            var agenda = Object.FindAnyObjectByType<AgendaHud>();
            agenda.Refresh(state);
            int row = agenda.Items.ToList().FindIndex(item => item.Target == AgendaTarget.Staff);
            Assert.GreaterOrEqual(row, 0);
            agenda.Rows[row].onClick.Invoke();
            yield return null;

            var selection = Object.FindAnyObjectByType<BaseRoomSelection>();
            var staff = Object.FindAnyObjectByType<RoomStaffHud>();
            Assert.IsNotNull(selection.Selected);
            BaseRoomRecord room = selection.Selected.Room;
            Assert.IsTrue(staff.Button.gameObject.activeInHierarchy);
            staff.Button.onClick.Invoke();
            yield return null;
            Assert.IsTrue(room.specialist);
            Assert.AreSame(room, selection.Selected.Room, "la fiche reste ouverte");
            Assert.AreEqual("RETIRER LE SPÉCIALISTE", staff.ButtonText);
            Assert.IsFalse(agenda.Items.Any(item => item.Target == AgendaTarget.Staff));

            // Une autre salle : plus personne de libre, on engage. Une caserne n'a pas de bouton.
            BaseRoomRecord generator = state.facility.rooms.First(other => other.type == RoomType.Generator && other != room);
            var construction = Object.FindAnyObjectByType<BaseConstructionController>();
            selection.Select(construction.FindRoom(generator));
            StringAssert.StartsWith("ENGAGER", staff.ButtonText);
            staff.Button.onClick.Invoke();
            yield return null;
            Assert.IsTrue(generator.specialist);
            Assert.AreEqual(10000, state.budget);
            selection.Select(construction.FindRoom(state.facility.rooms.First(other => other.type == RoomType.Barracks)));
            Assert.IsFalse(staff.Button.gameObject.activeSelf);
        }
    }
}
