using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Sarcophage goa'uld (étape 115) : découverte, guérison, recharge, dépendance et cure.</summary>
    public sealed class SarcophagusTests
    {
        private CampaignSettings settings;
        private CampaignState state;
        private SoldierRecord soldier;

        private MedicalRules Medical => settings.MedicalRules;

        [SetUp]
        public void SetUp()
        {
            CampaignSession.End();
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            state = CampaignRules.CreateNew(settings, new System.Random(5));
            state.storyNews.Clear();
            soldier = state.soldiers[0];
        }

        [Test]
        public void OnlyALord_OrAShip_CanGiveOne()
        {
            var report = new MissionReport { victory = true };
            report.defeatedEnemies.Add(new DefeatedEnemy { typeKey = "jaffa", count = 4 });
            Assert.AreEqual(0, CampaignSarcophagus.GetChance(state, report, Medical.Sarcophagus));
            report.defeatedEnemies.Add(new DefeatedEnemy { typeKey = "goauld", count = 1 });
            Assert.AreEqual(25, CampaignSarcophagus.GetChance(state, report, Medical.Sarcophagus));
            report.shipTaken = true;
            Assert.AreEqual(60, CampaignSarcophagus.GetChance(state, report, Medical.Sarcophagus));
            CampaignSarcophagus.ApplyMission(state, report, new SarcophagusRules { ShipChance = 100 });
            Assert.IsTrue(CampaignSarcophagus.IsOwned(state));
            Assert.IsNotEmpty(CampaignSarcophagus.FormatReport(report));
            Assert.AreEqual(StoryNewsType.Sarcophagus, state.storyNews.Single().type);
            Assert.AreEqual("LE SARCOPHAGE", StoryText.FormatNewsTitle(state.storyNews[0], settings.StoryRules));
            StringAssert.Contains("40 % au deuxième, 80 % au troisième", CampaignSarcophagus.FormatNewsBody(Medical.Sarcophagus));
            Assert.AreEqual(0, CampaignSarcophagus.GetChance(state, report, Medical.Sarcophagus), "un seul");
            report.victory = false;
            Assert.AreEqual(0, CampaignSarcophagus.GetChance(new CampaignState(), report, Medical.Sarcophagus));
        }

        [Test]
        public void AWoundedSoldier_IsHealedAtOnce_ThenTheMachineRecharges()
        {
            CampaignMedical.ApplyWound(soldier, 4, Medical);
            soldier.fatigueHours = 300;
            Assert.AreEqual(SarcophagusCheck.NotOffered, CampaignSarcophagus.Check(state, soldier, Medical), "pas de sarcophage");
            CampaignSarcophagus.Give(state);
            Assert.AreEqual(SarcophagusCheck.NotOffered, CampaignSarcophagus.Check(state, state.soldiers[1], Medical), "il va bien");
            Assert.AreEqual(SarcophagusCheck.Ok, CampaignSarcophagus.TryUse(state, soldier, Medical));
            Assert.AreEqual(SoldierStatus.Active, soldier.status);
            Assert.AreEqual(0, soldier.woundPoints + soldier.fatigueHours);
            Assert.AreEqual(SoldierTrauma.None, soldier.trauma, "le premier passage est sans danger");

            SoldierRecord other = state.soldiers[1];
            CampaignMedical.ApplyWound(other, 4, Medical);
            Assert.AreEqual(SarcophagusCheck.Recharging, CampaignSarcophagus.TryUse(state, other, Medical));
            StringAssert.Contains("recharge : 10 j", CampaignSarcophagus.FormatButton(state, other, Medical));
            CampaignSarcophagus.Progress(state, 9 * 24);
            Assert.AreEqual(24, state.sarcophagus.rechargeHours);
            CampaignSarcophagus.Progress(state, 48);
            Assert.AreEqual(SarcophagusCheck.Ok, CampaignSarcophagus.Check(state, other, Medical));
            state.facility.rooms.RemoveAll(room => room.type == RoomType.Infirmary);
            Assert.AreEqual(SarcophagusCheck.NoInfirmary, CampaignSarcophagus.Check(state, other, Medical));
            state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(state.sarcophagus.owned);
            Assert.AreEqual(1, state.soldiers[0].sarcophagusUses);
        }

        [Test]
        public void UsedTooOften_ItMakesHimDependent_UntilARealCure()
        {
            CampaignSarcophagus.Give(state);
            soldier.sarcophagusUses = 3; // 120 % : certain
            soldier.hardened = true;
            CampaignMedical.ApplyWound(soldier, 2, Medical);
            Assert.AreEqual(100, CampaignSarcophagus.GetRisk(soldier, Medical.Sarcophagus));
            StringAssert.Contains("dépendance 100 %", CampaignSarcophagus.FormatButton(state, soldier, Medical));
            Assert.AreEqual(SarcophagusCheck.Ok, CampaignSarcophagus.TryUse(state, soldier, Medical));
            Assert.AreEqual(SoldierTrauma.Addiction, soldier.trauma);
            StringAssert.Contains("Dépendance au sarcophage", CampaignTrauma.FormatSheet(soldier));

            Assert.AreEqual(TreatmentCheck.Ok, CampaignTrauma.TryTreat(state, soldier, Medical));
            Assert.AreEqual(SarcophagusCheck.NotOffered, CampaignSarcophagus.Check(state, soldier, Medical), "pas pendant sa cure");
            CampaignMedical.Progress(state, 24 * 20, Medical);
            Assert.AreEqual(SoldierTrauma.None, soldier.trauma);
            Assert.AreEqual(0, soldier.sarcophagusUses, "il repart de zéro");
        }

        [Test]
        public void Addiction_CostsAim_AndIsNeverDrawnByAMission()
        {
            Assert.AreEqual(4, TraumaEffects.Count);
            var unit = new GameObject("Essai").AddComponent<Unit>();
            try
            {
                unit.gameObject.AddComponent<UnitTrauma>().Configure(SoldierTrauma.Addiction, false, false);
                Assert.AreEqual(10, UnitTrauma.GetAimPenalty(unit, 3f, out string label));
                Assert.AreEqual("Dépendance au sarcophage", label);
            }
            finally
            {
                Object.DestroyImmediate(unit.gameObject);
            }
        }

        [Test]
        public void TheList_RemindsOfASafeUse()
        {
            CampaignSarcophagus.Give(state);
            CampaignMedical.ApplyWound(soldier, 4, Medical);
            var items = new System.Collections.Generic.List<AgendaItem>();
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsTrue(items.Any(item => item.Text == "Sarcophage prêt : 1 blessé"));
            soldier.sarcophagusUses = 1;
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsFalse(items.Any(item => item.Text.Contains("Sarcophage")), "plus sans risque");
        }
    }
}
