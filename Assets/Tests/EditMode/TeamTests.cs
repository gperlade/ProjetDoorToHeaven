using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Équipes SG (étape 126) : former, rappeler, porter un nom en mission.</summary>
    public sealed class TeamTests
    {
        private CampaignState state;

        [SetUp]
        public void SetUp()
        {
            state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            foreach (string name in new[] { "Moreau", "Diaz", "Novak", "Okafor", "Tanaka", "Weber" })
            {
                CampaignRules.AddSoldier(state, name, "Class_Soldat", string.Empty, string.Empty);
            }
            CampaignArmory.EnsureSquad(state, 4);
        }

        private int Id(int index) => state.soldiers[index].id;

        private void Choose(params int[] indices)
        {
            for (int slot = 0; slot < state.squadSlots.Count; slot++)
            {
                state.squadSlots[slot] = slot < indices.Length ? Id(indices[slot]) : 0;
            }
        }

        [Test]
        public void ATeam_IsSaved_ThenCalledBack_AndASoldierHasOnlyOne()
        {
            Assert.IsFalse(CampaignTeams.HasAny(state));
            Choose(0, 1, 2, 3);
            Assert.IsTrue(CampaignTeams.Save(state, 1));
            Choose(4, 5);
            Assert.IsTrue(CampaignTeams.Save(state, 2));
            Assert.AreEqual("SG-1", CampaignTeams.FormatMark(state, Id(0)));
            Assert.AreEqual("SG-2", CampaignTeams.FormatMark(state, Id(5)));

            Assert.IsTrue(CampaignTeams.Call(state, 1));
            CollectionAssert.AreEqual(new[] { Id(0), Id(1), Id(2), Id(3) }, state.squadSlots);
            Assert.IsTrue(CampaignTeams.Call(state, 2));
            CollectionAssert.AreEqual(new[] { Id(4), Id(5), 0, 0 }, state.squadSlots, "les places vides restent libres");
            Assert.IsFalse(CampaignTeams.Call(state, 3), "équipe jamais formée");
            CollectionAssert.AreEqual(new[] { Id(4), Id(5), 0, 0 }, state.squadSlots, "rien n'a changé");

            // Diaz passe chez SG-2 : il n'est plus dans SG-1.
            Choose(4, 5, 1);
            CampaignTeams.Save(state, 2);
            Assert.AreEqual(2, CampaignTeams.Find(state, Id(1)));
            CollectionAssert.AreEqual(new[] { Id(0), Id(2), Id(3) }, CampaignTeams.Get(state, 1).soldierIds);

            Choose();
            Assert.IsFalse(CampaignTeams.Save(state, 1), "personne de choisi : l'équipe est gardée");
            Assert.AreEqual(3, CampaignTeams.Get(state, 1).soldierIds.Count);

            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            CollectionAssert.AreEqual(CampaignTeams.Get(state, 2).soldierIds, CampaignTeams.Get(loaded, 2).soldierIds);
        }

        [Test]
        public void AbsentMembers_LeaveTheirPlace_AndTheDeadLeaveTheTeam()
        {
            Choose(0, 1, 2, 3);
            CampaignTeams.Save(state, 1);
            state.soldiers[1].status = SoldierStatus.Wounded;
            state.soldiers[2].status = SoldierStatus.Captured;
            state.soldiers[3].status = SoldierStatus.Dead;
            var absent = new List<SoldierRecord>();
            Assert.IsTrue(CampaignTeams.Call(state, 1, absent));
            CollectionAssert.AreEqual(new[] { Id(0), 0, 0, 0 }, state.squadSlots);
            Assert.AreEqual(2, absent.Count, "le mort ne compte plus");
            Assert.AreEqual("Moreau — absents : Diaz (blessé), Novak (aux mains de l'ennemi)", CampaignTeams.FormatMembers(state, 1, null));
            CollectionAssert.AreEqual(new[] { Id(0), Id(1), Id(2) }, CampaignTeams.Get(state, 1).soldierIds, "un prisonnier garde sa place");

            state.soldiers[0].status = SoldierStatus.Away;
            Assert.IsFalse(CampaignTeams.Call(state, 1), "personne ne peut partir");
            state.soldiers.RemoveAt(0); // renvoyé
            Assert.AreEqual(2, CampaignTeams.Get(state, 1).soldierIds.Count);
        }

        [Test]
        public void MoreThanHalfOfTheSquad_CarriesTheName()
        {
            Choose(0, 1, 2, 3);
            CampaignTeams.Save(state, 1);
            Assert.AreEqual(1, CampaignTeams.FindTogether(state, new[] { Id(0), Id(1), Id(2), Id(4) }));
            Assert.AreEqual(0, CampaignTeams.FindTogether(state, new[] { Id(0), Id(1), Id(4), Id(5) }), "la moitié ne suffit pas");
            Assert.AreEqual(1, CampaignTeams.FindTogether(state, new[] { Id(0), Id(1) }));
            Assert.AreEqual(0, CampaignTeams.FindTogether(state, new[] { Id(0) }), "seul, on n'est pas une équipe");
            Assert.AreEqual(0, CampaignTeams.FindTogether(new CampaignState(), new[] { 1, 2 }), "ancienne sauvegarde");
        }

        [Test]
        public void TheMission_GoesToTheTeamRecord_TheReport_AndTheHistory()
        {
            // Premier départ : l'équipe choisie devient SG-1 ; ensuite, plus rien d'automatique.
            CampaignTeams.NameFirstTeam(state, new[] { Id(0) });
            Assert.IsFalse(CampaignTeams.HasAny(state), "un soldat seul");
            Choose(0, 1, 2, 3);
            CampaignTeams.NameFirstTeam(state, new[] { Id(0), Id(1), Id(2), Id(3) });
            Assert.AreEqual(4, CampaignTeams.Get(state, 1).soldierIds.Count);
            Choose(4, 5);
            CampaignTeams.NameFirstTeam(state, new[] { Id(4), Id(5) });
            Assert.AreEqual(0, CampaignTeams.Find(state, Id(4)));

            var report = new MissionReport { victory = true, turns = 9, missionType = MissionType.Elimination, destination = "G4K-731", endReason = MissionEndReason.ZoneSecured };
            report.sentSoldierIds.AddRange(new[] { Id(0), Id(1), Id(2), Id(3) });
            report.deadSoldierIds.Add(Id(1));
            CampaignRules.ApplyMissionResult(state, report, 1);
            Assert.AreEqual(1, report.teamNumber);
            Assert.AreEqual("RAPPORT DE MISSION — G4K-731 — SG-1", MissionReportText.FormatTitle(report));
            Assert.AreEqual("1 mission, 1 victoire", CampaignTeams.FormatRecord(CampaignTeams.Get(state, 1)));
            Assert.AreEqual(3, CampaignTeams.Get(state, 1).soldierIds.Count, "le mort quitte l'équipe");
            StringAssert.Contains("SG-1 : ", CampaignHistory.FormatMission(state, state.missionLog[0], null));

            var other = new MissionReport { victory = false, turns = 9, destination = "G4K-731", endReason = MissionEndReason.Withdrawn };
            other.sentSoldierIds.AddRange(new[] { Id(4), Id(5) });
            CampaignRules.ApplyMissionResult(state, other, 1);
            Assert.AreEqual(0, other.teamNumber);
            StringAssert.Contains("Équipe : ", CampaignHistory.FormatMission(state, state.missionLog[1], null));
            Assert.AreEqual("RAPPORT DE MISSION — G4K-731", MissionReportText.FormatTitle(other));
        }
    }
}
