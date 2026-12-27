using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Butin laissé par les ennemis (étape 167) : chances, contenu, durée, rapport, sauvegarde.</summary>
    public sealed class LootTests
    {
        [Test]
        public void TheMoreImportantTheEnemy_TheBetterTheChance()
        {
            Assert.Less(LootRules.GetChance("jaffa"), LootRules.GetChance("elite"));
            Assert.Less(LootRules.GetChance("elite"), LootRules.GetChance("officier"));
            Assert.AreEqual(100, LootRules.GetChance("ashrak"));
            foreach (string never in new[] { "replicateur", "mere", "canon", "unas", "montu", "infiltre", null })
            {
                Assert.AreEqual(0, LootRules.GetChance(never), never);
            }
        }

        [Test]
        public void EveryTypeWithLoot_Exists()
        {
            var keys = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:EnemyTypeData"))
            {
                keys.Add(AssetDatabase.LoadAssetAtPath<EnemyTypeData>(AssetDatabase.GUIDToAssetPath(guid)).Key);
            }
            int found = 0;
            foreach (string key in keys)
            {
                found += LootRules.GetChance(key) > 0 ? 1 : 0;
            }
            Assert.AreEqual(13, found, "une clé de LootRules ne correspond à aucun fichier d'ennemi");
        }

        [Test]
        public void TheDraw_FollowsTheSeed_AndTheChance()
        {
            var kinds = new HashSet<LootKind>();
            int drops = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                Loot loot = LootRules.Draw("officier", "Officier jaffa A", seed, 3);
                Assert.AreEqual(loot.Kind, LootRules.Draw("officier", "Officier jaffa A", seed, 3).Kind, "même mission, même butin");
                drops += loot.Kind != LootKind.None ? 1 : 0;
                kinds.Add(loot.Kind);
            }
            Assert.That(drops, Is.InRange(900, 1100), "une fois sur deux");
            Assert.AreEqual(4, kinds.Count, "les trois contenus, et rien");
        }

        [Test]
        public void TheContent_GrowsWithTheThreat()
        {
            Loot low = LootRules.Create(LootKind.Materials, 1), high = LootRules.Create(LootKind.Materials, 6);
            Assert.Greater(high.Naquadah, low.Naquadah);
            Assert.Greater(high.Trinium, low.Trinium);
            Assert.Greater(LootRules.Create(LootKind.Valuables, 6).Money, LootRules.Create(LootKind.Valuables, 1).Money);
            Assert.AreEqual(LootRules.Tactics, LootRules.Create(LootKind.Documents, 4).Tactics);
            Assert.AreEqual("+3 points de tactique", LootRules.FormatTaken(LootRules.Create(LootKind.Documents, 4)));
        }

        [Test]
        public void TheSquad_HasThreeTurns_WhoeverPlays()
        {
            Assert.AreEqual(6, LootRules.GetLastTurn(4, false, CampaignOption.None), "tours 4, 5 et 6");
            Assert.AreEqual(7, LootRules.GetLastTurn(4, true, CampaignOption.None), "tombé pendant le tour ennemi : tours 5, 6 et 7");
            Assert.Greater(LootRules.GetLastTurn(4, false, CampaignOption.LongTimers), 6);
        }

        [Test]
        public void WhatWasPickedUp_ComesHome_EvenAfterARetreat()
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, budget = 1000, confidence = 50 };
            var report = new MissionReport { victory = false, missionType = MissionType.Elimination, lootNaquadah = 4, lootTrinium = 3, lootTactics = 3, lootMoney = 18000 };
            CampaignMaterials.Collect(state, report);
            Assert.AreEqual(4, state.naquadah);
            Assert.AreEqual(3, state.trinium);
            Assert.AreEqual(3, state.tacticsPoints);
            Assert.AreEqual(19000, state.budget);
            StringAssert.Contains("4 naquadah", LootRules.FormatContent(report.lootNaquadah, report.lootTrinium, report.lootTactics, report.lootMoney));
        }

        [Test]
        public void TheLoot_IsSavedWithTheMission()
        {
            var saved = new MissionSnapshot();
            saved.loot.Add(new LootSnapshot { kind = 2, tactics = 3, cell = new SavedCell(new Grid.GridPosition(4, 5, 1)), lastTurn = 6 });
            MissionSnapshot loaded = JsonUtility.FromJson<MissionSnapshot>(JsonUtility.ToJson(saved));
            Assert.AreEqual(1, loaded.loot.Count);
            Assert.AreEqual(new Grid.GridPosition(4, 5, 1), loaded.loot[0].cell.ToPosition());
            Assert.AreEqual(6, loaded.loot[0].lastTurn);
        }
    }
}
