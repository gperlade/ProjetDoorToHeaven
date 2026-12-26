using System;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Séquelles des soldats (étape 96) : qui en garde une, soins, effets et textes.</summary>
    public sealed class TraumaTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        private static MedicalRules NewRules(int downed = 100, int wounded = 0, int exhausted = 0, int captive = 100)
        {
            return new MedicalRules(48, 2, null, new FatigueRules(), new TraumaRules
            {
                DownedChance = downed, WoundedChance = wounded, ExhaustedChance = exhausted, CaptiveChance = captive
            });
        }

        private static CampaignState NewState(int soldiers = 3)
        {
            var state = new CampaignState { budget = 100000 };
            for (int i = 0; i < soldiers; i++)
            {
                state.soldiers.Add(new SoldierRecord { id = i + 1, name = "Soldat " + (i + 1), classId = "Class_Soldat" });
            }
            return state;
        }

        private static MissionReport NewReport(params SoldierMissionResult[] results)
        {
            return new MissionReport { soldierResults = results.ToList(), sentSoldierIds = results.Select(result => result.soldierId).ToList() };
        }

        private static SoldierMissionResult Result(int id, int missing = 0, bool downed = false)
        {
            return new SoldierMissionResult { soldierId = id, maxHealth = 6, missingHealth = missing, downed = downed };
        }

        [Test]
        public void Chance_ComesFromTheWoundAndTheFatigue_NeverTwice()
        {
            TraumaRules rules = new TraumaRules();
            SoldierRecord soldier = NewState(1).soldiers[0];
            Assert.AreEqual(0, CampaignTrauma.GetChance(soldier, Result(1, 2), false, rules), "deux points sur six : rien");
            Assert.AreEqual(12, CampaignTrauma.GetChance(soldier, Result(1, 3), false, rules), "la moitié");
            Assert.AreEqual(35, CampaignTrauma.GetChance(soldier, Result(1, 6, true), false, rules), "à terre");
            Assert.AreEqual(45, CampaignTrauma.GetChance(soldier, Result(1, 6, true), true, rules), "à terre et épuisé");
            Assert.AreEqual(10, CampaignTrauma.GetChance(soldier, Result(1), true, rules), "épuisé seulement");
            soldier.trauma = SoldierTrauma.OldWound;
            Assert.AreEqual(0, CampaignTrauma.GetChance(soldier, Result(1, 6, true), true, rules), "il en a déjà une");
            soldier.trauma = SoldierTrauma.None;
            soldier.hardened = true;
            Assert.AreEqual(0, CampaignTrauma.GetChance(soldier, Result(1, 6, true), true, rules), "endurci");
        }

        [Test]
        public void AMission_LeavesOneTraumaAtMost_AndSaysSo()
        {
            var seen = new HashSet<SoldierTrauma>();
            for (int seed = 0; seed < 60; seed++)
            {
                CampaignState state = NewState();
                MissionReport report = NewReport(Result(1, 6, true), Result(2, 6, true), Result(3));
                CampaignTrauma.ApplyMission(state, report, NewRules(), new Random(seed));
                SoldierRecord marked = state.soldiers.Single(soldier => soldier.trauma != SoldierTrauma.None);
                Assert.AreNotEqual(3, marked.id, "il est revenu indemne");
                StringAssert.Contains(marked.ShortName, report.traumaNews);
                StringAssert.Contains(TraumaEffects.GetLabel(marked.trauma), report.traumaNews);
                seen.Add(marked.trauma);
            }
            Assert.AreEqual(TraumaEffects.Count, seen.Count, "toutes les séquelles existent");
        }

        [Test]
        public void AFreedSoldier_CanKeepATrauma_ButNotTheUnharmed()
        {
            CampaignState state = NewState();
            MissionReport report = NewReport(Result(1), Result(2));
            CampaignTrauma.ApplyMission(state, report, NewRules(), new Random(1));
            Assert.IsEmpty(report.traumaNews);
            report.captiveSoldierId = 3;
            report.captiveOutcome = CaptiveOutcome.Freed;
            CampaignTrauma.ApplyMission(state, report, NewRules(), new Random(1));
            Assert.AreNotEqual(SoldierTrauma.None, state.soldiers[2].trauma);
            Assert.DoesNotThrow(() => CampaignTrauma.ApplyMission(state, report, MedicalRules.Default), "réglages sans séquelles");
        }

        [Test]
        public void Treatment_CostsMoneyAndDays_ThenHardensTheSoldier()
        {
            CampaignState state = NewState();
            SoldierRecord soldier = state.soldiers[0];
            MedicalRules rules = NewRules();
            Assert.AreEqual(TreatmentCheck.NoTrauma, CampaignTrauma.TryTreat(state, soldier, rules));
            soldier.trauma = SoldierTrauma.FrayedNerves;
            state.budget = 9999;
            Assert.AreEqual(TreatmentCheck.NotEnoughBudget, CampaignTrauma.TryTreat(state, soldier, rules));
            state.budget = 15000;
            Assert.AreEqual(TreatmentCheck.Ok, CampaignTrauma.TryTreat(state, soldier, rules));
            Assert.AreEqual(5000, state.budget);
            Assert.IsFalse(soldier.IsAvailable);
            StringAssert.Contains("soigne sa séquelle", CampaignMedical.FormatWound(soldier, true, rules));

            CampaignMedical.Progress(state, 11 * Day, rules); // sans lit : deux fois plus long que 6 jours
            Assert.AreEqual(SoldierTrauma.FrayedNerves, soldier.trauma);
            CampaignMedical.Progress(state, Day, rules);
            Assert.IsTrue(soldier.IsAvailable);
            Assert.AreEqual(SoldierTrauma.None, soldier.trauma);
            Assert.IsTrue(soldier.hardened);
            StringAssert.StartsWith("Endurci", CampaignTrauma.FormatSheet(soldier));
        }

        [Test]
        public void AnOrdinaryWound_DoesNotCureATrauma()
        {
            CampaignState state = NewState();
            SoldierRecord soldier = state.soldiers[0];
            soldier.trauma = SoldierTrauma.OldWound;
            CampaignMedical.ApplyWound(soldier, 1, NewRules());
            Assert.AreEqual(TreatmentCheck.Unavailable, CampaignTrauma.Check(state, soldier, new TraumaRules()));
            CampaignMedical.Progress(state, 30 * Day, NewRules());
            Assert.IsTrue(soldier.IsAvailable);
            Assert.AreEqual(SoldierTrauma.OldWound, soldier.trauma);
            Assert.IsFalse(soldier.hardened);
        }

        [Test]
        public void EveryTrauma_HasANameAndAnEffect_AndTheProjectUsesThem()
        {
            for (int i = 1; i <= TraumaEffects.Count; i++)
            {
                Assert.IsNotEmpty(TraumaEffects.GetLabel((SoldierTrauma)i));
                Assert.IsNotEmpty(TraumaEffects.GetEffect((SoldierTrauma)i));
            }
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.AreEqual(35, settings.MedicalRules.Trauma.DownedChance);
            Assert.AreEqual(6, settings.MedicalRules.Trauma.TreatmentDays);
        }
    }
}
