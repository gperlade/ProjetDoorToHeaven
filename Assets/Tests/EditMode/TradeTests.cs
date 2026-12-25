using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Comptoir d'échange (étape 58) : ouverture, demande et offres du mois, vente des surplus, achats, textes.</summary>
    public sealed class TradeTests
    {
        private const string Staff = "Weapon_JaffaStaff";
        private const string Rifle = "Weapon_Rifle";
        private const string Vest = "Armor_TriniumVest";

        private static readonly ArmoryRules Armory = new ArmoryRules(new[]
        {
            new ArmoryOffer(Rifle, EquipmentSlot.Weapon, "Fusil", 40000, 0, WeaponCategory.Rifle, "3–5 dégâts"),
            new ArmoryOffer(Staff, EquipmentSlot.Weapon, "Lance jaffa", 0, 0, WeaponCategory.StaffWeapon, "4–6 dégâts"),
            new ArmoryOffer(Vest, EquipmentSlot.Armor, "Gilet au trinium", 0, 0, WeaponCategory.Rifle, "2 points d'armure"),
            new ArmoryOffer("Armor_Reinforced", EquipmentSlot.Armor, "Armure renforcée", 0, 0, WeaponCategory.Rifle, "3 points d'armure")
        }, _ => null, _ => string.Empty, _ => string.Empty, string.Empty, 4);

        private static readonly RecruitmentRules Recruitment = new RecruitmentRules(25000, 72, 4, new[] { "Class_Soldat" });

        private static long GetValue(string id) => id == Rifle ? 40000 : id == Staff ? 16000 : id == Vest ? 40000 : 96000;

        private static TradeRules CreateRules() => new TradeRules
        {
            Equipment = new[] { Staff, Vest, "Armor_Reinforced" }, RecoveredWeapons = new[] { Staff }, EquipmentValue = GetValue,
            Armory = Armory, Recruitment = Recruitment, Discovery = new DiscoveryRules(240, _ => null), VolunteerRank = _ => 1
        };

        private static StoryRules Story(TradeRules rules) => new StoryRules(null, 8, 12, 20, 1, string.Empty, null, null, null, rules);

        private static CampaignState NewState(int day = 25)
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat") });
            state.storyInitialized = true;
            state.day = day;
            return state;
        }

        private static CampaignState OpenState(TradeRules rules, int seed = 1)
        {
            CampaignState state = NewState();
            CampaignTrade.Progress(state, Story(rules), new Random(seed));
            state.storyNews.Clear();
            return state;
        }

        [Test]
        public void Opens_AfterTheFirstDays_ThenRenewsEveryMonth()
        {
            TradeRules rules = CreateRules();
            CampaignState state = NewState(19);
            CampaignTrade.Progress(state, Story(rules), new Random(1));
            Assert.IsFalse(CampaignTrade.IsOpen(state));
            Assert.AreEqual(0, state.storyNews.Count);

            state.day = 20;
            CampaignTrade.Progress(state, Story(rules), new Random(1));
            Assert.IsTrue(CampaignTrade.IsOpen(state));
            Assert.AreEqual(StoryNewsType.Trade, state.storyNews.Single().type);
            Assert.AreEqual("UN COMPTOIR NEUTRE", StoryText.FormatNewsTitle(state.storyNews[0], Story(rules)));
            StringAssert.Contains("COMPTOIR", StoryText.FormatNewsBody(state.storyNews[0], state, Story(rules)));
            Assert.AreEqual(4, state.trade.offers.Count);

            // Le même mois : rien ne change ; le mois suivant : nouvelles offres, sans nouvelle fenêtre.
            List<TradeOffer> offers = state.trade.offers;
            string demand = state.trade.demand;
            CampaignTrade.Progress(state, Story(rules), new Random(2));
            Assert.AreSame(offers, state.trade.offers);
            state.day = 31; // 1er février
            CampaignTrade.Progress(state, Story(rules), new Random(2));
            Assert.AreNotSame(offers, state.trade.offers);
            Assert.AreNotEqual(demand, state.trade.demand, "la demande change");
            Assert.AreEqual(1, state.storyNews.Count);
        }

        [Test]
        public void NoTrade_WhenDisabledOrCampaignOver()
        {
            CampaignState state = NewState();
            CampaignTrade.Progress(state, Story(null), new Random(1));
            Assert.IsFalse(CampaignTrade.IsOpen(state));
            state.campaignLost = true;
            CampaignTrade.Progress(state, Story(CreateRules()), new Random(1));
            Assert.IsFalse(CampaignTrade.IsOpen(state));
        }

        [Test]
        public void Offers_AreVaried_WithoutDuplicates_AndWithoutTheBestEquipment()
        {
            TradeRules rules = CreateRules();
            var seen = new HashSet<TradeOfferType>();
            for (int seed = 0; seed < 60; seed++)
            {
                CampaignState state = OpenState(rules, seed);
                List<TradeOffer> offers = state.trade.offers;
                Assert.AreEqual(4, offers.Count);
                Assert.IsTrue(offers.All(offer => offer.price > 0 && !offer.sold));
                List<string> items = offers.Where(offer => offer.type == TradeOfferType.Equipment).Select(offer => offer.itemId).ToList();
                Assert.AreEqual(items.Count, items.Distinct().Count());
                CollectionAssert.DoesNotContain(items, "Armor_Reinforced", "trop précieuse pour le comptoir");
                Assert.IsFalse(state.trade.demand == CampaignTrade.NaquadahId && offers.Any(offer => offer.type == TradeOfferType.Naquadah));
                seen.UnionWith(offers.Select(offer => offer.type));
            }
            Assert.AreEqual(5, seen.Count);
        }

        [Test]
        public void Sell_PaysTheBasket_AndTheDemandIsWorthMore()
        {
            TradeRules rules = CreateRules();
            CampaignState state = OpenState(rules);
            state.trade.demand = CampaignTrade.TriniumId;
            state.naquadah = 5;
            state.trinium = 4;
            CampaignArmory.AddStock(state, Staff, 2);
            CampaignArmory.AddStock(state, Rifle, 1);
            CollectionAssert.AreEqual(new[] { CampaignTrade.NaquadahId, CampaignTrade.TriniumId, Rifle, Staff }, CampaignTrade.GetSellable(state, rules));
            Assert.AreEqual(4000, CampaignTrade.GetSellPrice(state, CampaignTrade.NaquadahId, rules));
            Assert.AreEqual(3700, CampaignTrade.GetSellPrice(state, CampaignTrade.TriniumId, rules), "2 500 $ + 50 %, à la centaine");
            Assert.AreEqual(4000, CampaignTrade.GetSellPrice(state, Staff, rules), "un quart de sa valeur");
            Assert.AreEqual(10000, CampaignTrade.GetSellPrice(state, Rifle, rules));

            var basket = new Dictionary<string, int> { [CampaignTrade.NaquadahId] = 2, [CampaignTrade.TriniumId] = 99, [Staff] = 1, [Rifle] = 0 };
            long expected = 2 * 4000 + 4 * 3700 + 4000;
            Assert.AreEqual(expected, CampaignTrade.GetTotal(state, basket, rules));
            long budget = state.budget;
            Assert.AreEqual(expected, CampaignTrade.Sell(state, basket, rules));
            Assert.AreEqual(budget + expected, state.budget);
            Assert.AreEqual(3, state.naquadah);
            Assert.AreEqual(0, state.trinium, "jamais plus que le stock");
            Assert.AreEqual(1, CampaignArmory.GetStock(state, Staff));
            Assert.AreEqual(1, CampaignArmory.GetStock(state, Rifle));
        }

        [Test]
        public void Buy_DeliversEachKindOfOffer_Once()
        {
            TradeRules rules = CreateRules();
            CampaignState state = OpenState(rules);
            state.budget = 1000000;
            var recruit = new RecruitCandidate { name = "Mercenaire", classId = "Class_Soldat" };
            var naquadah = new TradeOffer { type = TradeOfferType.Naquadah, quantity = 8, price = 1000 };
            var vest = new TradeOffer { type = TradeOfferType.Equipment, itemId = Vest, price = 60000 };
            var soldier = new TradeOffer { type = TradeOfferType.Soldier, recruit = recruit, rank = 2, price = 80000 };
            var address = new TradeOffer { type = TradeOfferType.Address, price = 40000 };
            state.trade.offers = new List<TradeOffer> { naquadah, vest, soldier, address };

            Assert.AreEqual(TradeCheck.Ok, CampaignTrade.TryBuy(state, naquadah, rules, 1));
            Assert.AreEqual(8, state.naquadah);
            Assert.AreEqual(TradeCheck.AlreadySold, CampaignTrade.TryBuy(state, naquadah, rules, 1));
            Assert.AreEqual(TradeCheck.Ok, CampaignTrade.TryBuy(state, vest, rules, 1));
            Assert.AreEqual(1, CampaignArmory.GetStock(state, Vest));
            Assert.AreEqual(TradeCheck.NoFreeBed, CampaignTrade.TryBuy(state, soldier, rules, 1));
            Assert.AreEqual(TradeCheck.Ok, CampaignTrade.TryBuy(state, soldier, rules, 2));
            Assert.AreEqual((2, "Mercenaire"), (state.incomingRecruits.Single().rank, state.incomingRecruits.Single().name));
            var found = new List<DiscoveredAddress>();
            Assert.AreEqual(TradeCheck.Ok, CampaignTrade.TryBuy(state, address, rules, 2, found, new Random(1)));
            Assert.AreSame(found.Single(), state.discoveredAddresses.Last());
            Assert.AreEqual(1000000 - 1000 - 60000 - 80000 - 40000, state.budget);

            state.budget = 0;
            var poor = new TradeOffer { type = TradeOfferType.Trinium, quantity = 1, price = 1 };
            state.trade.offers.Add(poor);
            Assert.AreEqual(TradeCheck.NotEnoughBudget, CampaignTrade.TryBuy(state, poor, rules, 2));
            Assert.AreEqual(TradeCheck.Closed, CampaignTrade.TryBuy(state, new TradeOffer(), rules, 2), "offre d'un autre mois");
        }

        [Test]
        public void Texts_AreClear()
        {
            TradeRules rules = CreateRules();
            CampaignState state = OpenState(rules);
            state.trade.demand = Staff;
            CampaignArmory.AddStock(state, Staff, 3);
            Assert.AreEqual("Demande du mois : Lance jaffa (+50 %)", CampaignTrade.FormatDemand(state, rules));
            string line = CampaignTrade.FormatSellLine(state, Staff, 2, rules);
            StringAssert.Contains("<b>Lance jaffa</b> — 3 en stock", line);
            StringAssert.Contains("vendre 2", line);
            StringAssert.Contains("demandé ce mois-ci", line);

            var soldier = new TradeOffer { type = TradeOfferType.Soldier, rank = 1, price = 60000, recruit = new RecruitCandidate { name = "Rak'nor", classId = "x" } };
            StringAssert.Contains("Une promotion déjà gagnée", CampaignTrade.FormatOffer(soldier, rules, _ => "Jaffa"));
            soldier.sold = true;
            StringAssert.EndsWith("Vendu", CampaignTrade.FormatOffer(soldier, rules, _ => "Jaffa"));
            StringAssert.Contains("arrive à la base dans 3 j", CampaignTrade.FormatBought(soldier, rules, null));
        }

        /// <summary>Les réglages du jeu : valeurs tirées du catalogue et de l'atelier, armes récupérées connues, jamais de bénéfice à revendre.</summary>
        [Test]
        public void GameSettings_HaveNoWayToMakeMoneyByReselling()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            TradeRules rules = settings.StoryRules.Trade;
            Assert.IsNotNull(rules);
            CollectionAssert.Contains(rules.RecoveredWeapons, Staff);
            CollectionAssert.Contains(rules.RecoveredWeapons, "Weapon_Zat");
            Assert.Greater(rules.Equipment.Count, 5);
            foreach (ArmoryOffer item in settings.ArmoryRules.Offers)
            {
                long value = rules.EquipmentValue(item.Id);
                Assert.Greater(value, 0, item.Id);
                CampaignState state = NewState();
                state.trade.demand = item.Id;
                long best = CampaignTrade.GetSellPrice(state, item.Id, rules);
                if (item.ForSale)
                {
                    Assert.Less(best, item.Price, item.Id);
                }
                foreach (WorkshopRecipe recipe in settings.WorkshopRecipes.Where(recipe => recipe.ProductId == item.Id))
                {
                    long inputs = recipe.Cost + recipe.Naquadah * rules.NaquadahPrice + recipe.Trinium * rules.TriniumPrice;
                    Assert.Less(best * recipe.Quantity, inputs, "fabriquer pour revendre rapporte moins que vendre les matériaux : " + item.Id);
                }
            }
            // Acheter un lot pour le revendre ne rapporte rien non plus, même le mois où il est demandé.
            Assert.GreaterOrEqual(rules.MaterialMarkupPercent, 100 + rules.DemandBonusPercent);
        }
    }
}
