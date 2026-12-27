using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Simulation d'entraînement (étape 155) : choix possibles, équipe créée, exercice du jour, rien n'est sauvegardé.</summary>
    public sealed class SimulationTests
    {
        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");

        [Test]
        public void EveryPossibleChoice_GivesTheRequestedMission()
        {
            CampaignSettings settings = Settings;
            foreach (MissionSetting setting in Enum.GetValues(typeof(MissionSetting)))
            {
                foreach (MissionType type in TrainingSimulation.Types)
                {
                    if (!TrainingSimulation.IsPossible(type, setting))
                    {
                        continue;
                    }
                    var setup = new SimulationSetup { Type = type, Setting = setting, Threat = 1 + (int)type % 8, Foes = SimulationFoes.All };
                    CampaignState state = TrainingSimulation.CreateState(setup, settings, 77);
                    MissionPlan plan = TrainingSimulation.CreatePlan(setup, settings, state, new[] { state.soldiers[0].id }, 77);
                    string context = $"{type}, {setting}";
                    Assert.AreEqual(type, plan.type, context);
                    Assert.AreEqual(setup.Threat, plan.threatLevel, context);
                    Assert.AreEqual(setting == MissionSetting.Ship, plan.IsInsideShip, context);
                    Assert.AreEqual(setting == MissionSetting.Replicators, plan.infested, context);
                    if (setting == MissionSetting.Fortress)
                    {
                        Assert.AreEqual(SiteKind.Fortress, plan.site, context);
                    }
                }
            }
        }

        [Test]
        public void TheMission_FollowsTheSetting()
        {
            Assert.AreEqual(MissionType.Elimination, TrainingSimulation.GetNextType(null, MissionSetting.Address, 1));
            Assert.AreEqual(MissionType.BaseDefense, TrainingSimulation.GetNextType(null, MissionSetting.Address, -1));
            Assert.IsNull(TrainingSimulation.GetNextType(MissionType.BaseDefense, MissionSetting.Address, 1), "au hasard fait partie du tour");
            Assert.AreEqual(MissionType.Sabotage, TrainingSimulation.GetNextType(MissionType.Elimination, MissionSetting.Replicators, 1));
            Assert.IsNull(TrainingSimulation.GetNextType(MissionType.Sabotage, MissionSetting.Replicators, 1));

            var setup = new SimulationSetup { Type = MissionType.Escort, Setting = MissionSetting.Ship, Threat = 40, Soldiers = 12 };
            TrainingSimulation.Normalize(setup);
            Assert.IsNull(setup.Type, "pas d'escorte à bord d'un vaisseau");
            Assert.AreEqual(EnemyForceRules.MaxLevel, setup.Threat);
            Assert.AreEqual(SimulationSetup.MaxSoldiers, setup.Soldiers);
        }

        [Test]
        public void TheSquad_IsTrainedAndEquipped_ForItsLevel()
        {
            CampaignSettings settings = Settings;
            foreach (SimulationSquad level in Enum.GetValues(typeof(SimulationSquad)))
            {
                var setup = new SimulationSetup { Soldiers = 6, Squad = level };
                CampaignState state = TrainingSimulation.CreateState(setup, settings, 5);
                Assert.IsTrue(state.simulation);
                Assert.AreEqual(6, state.soldiers.Count);
                var classes = new HashSet<string>();
                foreach (SoldierRecord soldier in state.soldiers)
                {
                    string context = $"{level}, {soldier.classId}";
                    classes.Add(soldier.classId);
                    Assert.AreEqual(0, CampaignProgression.GetPendingChoices(soldier), context);
                    Assert.IsNotNull(settings.ArmoryCatalog.FindWeapon(soldier.weaponId), context);
                    Assert.IsNotNull(settings.ArmoryCatalog.FindItem(soldier.itemId), context);
                    Assert.AreEqual(level != SimulationSquad.Recruits || soldier.classId != "Class_Scientifique" && soldier.classId != "Class_Archeologue", soldier.armorId.Length > 0, context);
                    int expected = level == SimulationSquad.Recruits ? 0 : level == SimulationSquad.Seasoned ? 2 : level == SimulationSquad.Veterans ? 4 : settings.ProgressionRules.MaxRank;
                    Assert.AreEqual(expected, soldier.rank, context);
                }
                Assert.AreEqual(4, classes.Count, "les quatre classes");
                SoldierRecord rifleman = state.soldiers[0], sniper = state.soldiers[4];
                Assert.AreEqual(level >= SimulationSquad.Veterans, rifleman.weaponId.StartsWith("Weapon_Naquadah", StringComparison.Ordinal), rifleman.weaponId);
                Assert.AreEqual(level >= SimulationSquad.Seasoned, sniper.weaponId.EndsWith("SniperRifle", StringComparison.Ordinal), sniper.weaponId);
                Assert.AreEqual(level == SimulationSquad.Elite, CampaignAncients.IsUnlocked(state), "toutes les recherches pour l'élite");
            }

            var small = new SimulationSetup { Soldiers = 4, Support = SimulationSupport.Both };
            CampaignState vehicle = TrainingSimulation.CreateState(small, settings, 5);
            Assert.AreEqual(3, vehicle.soldiers.Count, "le M.A.L.P. prend une place");
            MissionPlan plan = TrainingSimulation.CreatePlan(small, settings, vehicle, new[] { 1 }, 5);
            Assert.IsTrue(plan.vehicle);
            Assert.Greater(plan.airSupport, 0);
        }

        [Test]
        public void TheDailyExercise_IsTheSameAllDay_AndChangesTheNextDay()
        {
            var day = new DateTime(2026, 12, 27, 9, 0, 0);
            SimulationSetup first = TrainingSimulation.CreateForDay(day, out int seed);
            SimulationSetup again = TrainingSimulation.CreateForDay(day.AddHours(10), out int sameSeed);
            Assert.AreEqual(seed, sameSeed);
            Assert.AreEqual(first.Type, again.Type);
            Assert.AreEqual(first.Setting, again.Setting);
            var found = new HashSet<string>();
            for (int i = 0; i < 30; i++)
            {
                SimulationSetup setup = TrainingSimulation.CreateForDay(day.AddDays(i), out int other);
                Assert.IsTrue(setup.Type.HasValue && TrainingSimulation.IsPossible(setup.Type.Value, setup.Setting));
                Assert.AreNotEqual(0, other);
                found.Add($"{setup.Type} {setup.Setting} {setup.Threat}");
            }
            Assert.Greater(found.Count, 20);
        }

        [Test]
        public void NothingIsEverSaved()
        {
            CampaignSettings settings = Settings;
            var setup = new SimulationSetup { Type = MissionType.Recovery };
            try
            {
                TrainingSimulation.Begin(setup, settings, 12);
                Assert.IsTrue(CampaignSession.IsSimulation);
                Assert.IsTrue(CampaignSession.IsMissionInProgress);
                Assert.IsTrue(CampaignSession.CanRestartMission);
                Assert.IsFalse(CampaignSession.IsPersistent);
                Assert.IsFalse(SavePolicy.CanSaveManually(CampaignSession.Current, true));
                StringAssert.Contains("Simulation", PauseMenuHud.FormatInfo(CampaignSession.Current, true, true));
                Assert.AreEqual(4, CampaignSession.PendingSquad.Count);
                Assert.IsTrue(CampaignSession.TryRestartMission(out string scene));
                Assert.AreEqual(settings.MissionScene, scene);
                Assert.IsTrue(CampaignSession.IsSimulation, "recommencée, c'est toujours une simulation");
            }
            finally
            {
                CampaignSession.End();
            }
        }

        [Test]
        public void Texts_FitTheWindow()
        {
            Assert.AreEqual("Victoire en 14 tours : 6 ennemis sur 8 hors de combat, aucune perte.", TrainingSimulation.FormatResult(true, 14, 6, 8, 0));
            Assert.AreEqual("Échec en 1 tour : 1 ennemi sur 8 hors de combat, 2 soldats perdus.", TrainingSimulation.FormatResult(false, 1, 1, 8, 2));
            foreach (MissionType type in TrainingSimulation.Types)
            {
                foreach (MissionCondition condition in TrainingSimulation.Conditions)
                {
                    var setup = new SimulationSetup { Type = type, Condition = condition, Threat = 8, Foes = SimulationFoes.All, Support = SimulationSupport.Both, Soldiers = 6 };
                    string text = TrainingSimulation.Describe(setup, "27 décembre 2026");
                    StringAssert.Contains("2 Soldats, Scientifique, Archéologue, Jaffa, M.A.L.P. armé", text);
                    Assert.Less(text.Length, 1150, text);
                }
            }
        }
    }
}
