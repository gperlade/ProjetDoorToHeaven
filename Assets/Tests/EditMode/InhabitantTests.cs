using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Campaign;
using DoorToHeaven.Campaign.Testing;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Habitants cachés (étape 149) : dans quelles missions, à quelles places, ce qu'ils donnent et ce qu'en garde la campagne.</summary>
    public sealed class InhabitantTests
    {
        private static MapLayout Generate(SiteKind site, int seed, int inhabitants, MissionType type = MissionType.Recovery)
        {
            return MapGenerator.Generate(new MapGenerationSettings { Site = site, Mission = type, Inhabitants = inhabitants,
                EnemyGroups = new List<string[]> { new[] { "jaffa", "jaffa" }, new[] { "jaffa" } } }, seed);
        }

        [Test]
        public void Villagers_HideInDifferentHouses_OutOfTheWay()
        {
            int found = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                MapLayout layout = Generate(SiteKind.Village, seed * 37, 3), empty = Generate(SiteKind.Village, seed * 37, 0);
                Assert.AreEqual(empty.ToText(), layout.ToText(), "rien d'autre ne change sur la carte");
                Assert.AreEqual(0, empty.VillagerCells.Count);
                Assert.LessOrEqual(layout.VillagerCells.Count, 3);
                found += layout.VillagerCells.Count;
                var houses = new HashSet<int>();
                foreach (Vector2Int cell in layout.VillagerCells)
                {
                    string context = $"graine {seed * 37}, case {cell}";
                    Assert.IsTrue(layout.IsUnderRoof(cell.x, cell.y), context);
                    Assert.IsTrue(houses.Add(layout.GetStructureAt(cell.x, cell.y)), context + " : deux dans la même maison");
                    Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(cell.x, cell.y), context);
                    Assert.GreaterOrEqual(Vector2Int.Distance(cell, layout.ObjectiveCell), InhabitantRules.MinObjectGap, context);
                    Assert.IsFalse(layout.EnemyStarts.Any(start => start.X == cell.x && start.Z == cell.y), context);
                }
            }
            Assert.Greater(found, 80, "presque toujours au moins deux");
        }

        [Test]
        public void Miners_AreInTheMine_AndOtherPlacesAreEmpty()
        {
            int found = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                MapLayout layout = Generate(SiteKind.NaquadahMine, seed * 53, 3, MissionType.Sabotage);
                found += layout.VillagerCells.Count;
                for (int i = 0; i < layout.VillagerCells.Count; i++)
                {
                    Assert.IsTrue(layout.SiteArea.Contains(layout.VillagerCells[i]));
                    for (int j = 0; j < i; j++)
                    {
                        Assert.GreaterOrEqual(Vector2Int.Distance(layout.VillagerCells[i], layout.VillagerCells[j]), InhabitantRules.MinGap);
                    }
                }
            }
            Assert.Greater(found, 60);
            foreach (SiteKind site in new[] { SiteKind.Temple, SiteKind.JaffaCamp, SiteKind.Fortress, SiteKind.RuinedTemple })
            {
                Assert.AreEqual(0, Generate(site, 91, 3).VillagerCells.Count, site.ToString());
            }
        }

        [Test]
        public void OnlyMissionsWhereTheEnemyHoldsTheGround()
        {
            MissionPlan Plan(MissionType type) => new MissionPlan { seed = 5, type = type, environmentId = EnvironmentChoice.Forest };
            Assert.IsTrue(InhabitantRules.IsPossible(Plan(MissionType.Elimination)));
            Assert.IsTrue(InhabitantRules.IsPossible(Plan(MissionType.Study)));
            foreach (MissionType type in new[] { MissionType.Defense, MissionType.Evacuation, MissionType.BaseDefense, MissionType.Ambush, MissionType.Recapture })
            {
                Assert.IsFalse(InhabitantRules.IsPossible(Plan(type)), type.ToString());
            }
            MissionPlan infested = Plan(MissionType.Elimination), trust = Plan(MissionType.Capture), ship = Plan(MissionType.Recovery);
            infested.infested = true;
            trust.trust = true;
            ship.environmentId = EnvironmentChoice.Ship;
            Assert.IsFalse(InhabitantRules.IsPossible(infested));
            Assert.IsFalse(InhabitantRules.IsPossible(trust));
            Assert.IsFalse(InhabitantRules.IsPossible(ship));
            Assert.IsFalse(InhabitantRules.IsPossible(null));
            Assert.AreEqual(0, JsonUtility.FromJson<MissionPlan>("{\"seed\":5}").inhabitants, "une mission commencée avant n'en a pas");
        }

        [Test]
        public void EachOne_GivesWhatIsMissingMost()
        {
            const InhabitantHelp all = InhabitantHelp.Herbs | InhabitantHelp.Intel | InhabitantHelp.Address;
            Assert.AreEqual(InhabitantHelp.Herbs, InhabitantHelpRules.Choose(InhabitantHelp.None, 4, 5));
            Assert.AreEqual(InhabitantHelp.Intel, InhabitantHelpRules.Choose(InhabitantHelp.None, 1, 5), "une égratignure peut attendre");
            Assert.AreEqual(InhabitantHelp.Intel, InhabitantHelpRules.Choose(InhabitantHelp.Herbs, 4, 5));
            Assert.AreEqual(InhabitantHelp.Address, InhabitantHelpRules.Choose(InhabitantHelp.Herbs, 4, 0));
            Assert.AreEqual(InhabitantHelp.Gift, InhabitantHelpRules.Choose(all, 6, 5));
            Assert.AreEqual(InhabitantHelp.Herbs, InhabitantHelpRules.Choose(InhabitantHelp.Intel | InhabitantHelp.Address, 3, 5));
            Assert.AreEqual(1, InhabitantHelpRules.GetHelpCount(false));
            Assert.AreEqual(2, InhabitantHelpRules.GetHelpCount(true));
            Assert.AreEqual("IL SOIGNE : +3 PV", InhabitantHelpRules.Format(InhabitantHelp.Herbs, 3, false));
            Assert.AreEqual("IL MONTRE 5 ENNEMIS", InhabitantHelpRules.Format(InhabitantHelp.Intel, 5, false));
            Assert.AreEqual("IL MONTRE UN ENNEMI", InhabitantHelpRules.Format(InhabitantHelp.Intel, 1, false));
            Assert.AreEqual("IL DONNE 3 TRINIUM", InhabitantHelpRules.Format(InhabitantHelp.Gift, 0, false));
            Assert.AreEqual("IL DONNE 2 NAQUADAH", InhabitantHelpRules.Format(InhabitantHelp.Gift, 0, true));
        }

        [Test]
        public void TheCampaign_ReceivesTheirGifts_AndTheConfidence()
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, confidence = 50, trinium = 10 };
            var report = new MissionReport { victory = true, inhabitants = new InhabitantReport { total = 3, helped = 3, freed = true, address = true, trinium = 6 } };
            CampaignInhabitants.Apply(state, report, new DiscoveryRules(240, null), new System.Random(4));
            Assert.AreEqual(16, state.trinium);
            Assert.AreEqual(52, state.confidence);
            Assert.AreEqual(1, state.discoveredAddresses.Count);
            Assert.AreEqual(state.discoveredAddresses[0].designation, report.inhabitants.designation);
            Assert.AreEqual($"Village libéré : 3 habitants nous ont aidés (6 trinium, l'adresse {report.inhabitants.designation}) : confiance +2.",
                CampaignInhabitants.FormatReport(report));

            // Un repli : ce que l'un d'eux a donné, sans la confiance d'un lieu libéré.
            report = new MissionReport { inhabitants = new InhabitantReport { total = 3, helped = 1, miners = true, naquadah = 2 } };
            CampaignInhabitants.Apply(state, report, new DiscoveryRules(240, null));
            Assert.AreEqual(52, state.confidence);
            Assert.AreEqual(2, state.naquadah);
            Assert.AreEqual("1 mineur nous a aidés (2 naquadah).", CampaignInhabitants.FormatReport(report));

            // Nos explosions en ont tué deux.
            report = new MissionReport { victory = true, inhabitants = new InhabitantReport { total = 3, victims = 2 } };
            CampaignInhabitants.Apply(state, report, new DiscoveryRules(240, null));
            Assert.AreEqual(48, state.confidence);
            Assert.AreEqual("2 habitants tués par nos explosions : confiance \u22124.", CampaignInhabitants.FormatReport(report));

            report = new MissionReport { victory = true };
            CampaignInhabitants.Apply(state, report, new DiscoveryRules(240, null));
            Assert.IsEmpty(CampaignInhabitants.FormatReport(report), "aucun habitant dans cette mission");
            Assert.AreEqual(48, state.confidence);
        }

        [Test]
        public void TheTestTool_OffersAVillage()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.AreEqual(InhabitantRules.DefaultCount, settings.Inhabitants);
            Assert.AreEqual("village", TestMission.GetSettingName(MissionSetting.Village));
            Assert.AreEqual("village", new TestMission { Setting = MissionSetting.Village }.Format());
        }
    }
}
