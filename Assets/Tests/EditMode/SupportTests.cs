using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Renfort du commandement (étape 50) : des volontaires gratuits quand il ne reste presque plus de soldats, une fois par mois au plus.</summary>
    public sealed class SupportTests
    {
        private const int Day = 24;
        private const string Armor = "Armor_TacticalVest";

        private static readonly RecruitmentRules Recruitment = new RecruitmentRules(25000, 3 * Day, 4, new[] { "Class_Soldat", "Class_Scientifique" });

        private static StoryRules Rules(int soldiers = 4) =>
            new StoryRules(null, 8, 12, 20, 1, string.Empty, null, new SupportRules(soldiers, 30, Armor, Recruitment));

        private static CampaignState NewState(int soldiers)
        {
            var list = new List<(string, string)>();
            for (int i = 0; i < soldiers; i++)
            {
                list.Add(("Soldat " + i, "Class_Soldat"));
            }
            return CampaignRules.CreateNew(500000, 2027, 1, 1, list);
        }

        [Test]
        public void EnoughSoldiers_NoSupport()
        {
            CampaignState state = NewState(4);
            Assert.AreEqual(0, CampaignSupport.Progress(state, 100 * Day, Rules(), new Random(1)));
            Assert.AreEqual(0, state.storyNews.Count);
            Assert.AreEqual(0, CampaignSupport.Progress(NewState(0), Day, new StoryRules(null, 8, 12, 20, 1)), "renfort désactivé");
        }

        [Test]
        public void TooFewSoldiers_VolunteersArrive_FreeAndWithAnArmor()
        {
            CampaignState state = NewState(5);
            state.soldiers[0].status = state.soldiers[1].status = state.soldiers[2].status = SoldierStatus.Dead;
            state.soldiers[3].status = SoldierStatus.Wounded; // un blessé compte : il reviendra
            long budget = state.budget;

            Assert.AreEqual(2, CampaignSupport.Progress(state, 1, Rules(), new Random(1)));
            Assert.AreEqual(2, state.incomingRecruits.Count);
            Assert.AreEqual(budget, state.budget);
            Assert.AreEqual(2, CampaignArmory.GetStock(state, Armor));
            Assert.AreEqual(StoryNewsType.Support, state.storyNews.Single().type);
            Assert.AreEqual(4, state.soldiers.Select(s => s.name).Concat(state.incomingRecruits.Select(r => r.name)).Distinct().Count() - 3);

            CampaignRecruitment.Progress(state, 3 * Day, null);
            Assert.AreEqual(4, state.LivingSoldierCount);
        }

        [Test]
        public void Support_ComesAtMostOnceAMonth()
        {
            CampaignState state = NewState(0);
            Assert.AreEqual(4, CampaignSupport.Progress(state, 1, Rules(), new Random(1)));
            state.incomingRecruits.Clear();
            Assert.AreEqual(0, CampaignSupport.Progress(state, 29 * Day, Rules(), new Random(1)));
            Assert.AreEqual(4, CampaignSupport.Progress(state, Day, Rules(), new Random(1)));
            Assert.AreEqual(2, state.storyNews.Count);
        }

        [Test]
        public void Support_ComesWithTheRestOfTheTime_ButNotAfterTheEnd()
        {
            CampaignState state = NewState(1);
            CampaignRules.AdvanceHours(state, 1, null, story: Rules());
            Assert.AreEqual(3, state.incomingRecruits.Count);

            CampaignState over = NewState(1);
            over.campaignLost = true;
            CampaignRules.AdvanceHours(over, 1, null, story: Rules());
            Assert.AreEqual(0, over.incomingRecruits.Count);
        }

        [Test]
        public void Texts_AreClear_AndTheGameUsesTheSupport()
        {
            var news = new StoryNews { type = StoryNewsType.Support, chapter = 1 };
            StoryRules rules = Rules();
            Assert.AreEqual("RENFORT DU COMMANDEMENT", StoryText.FormatNewsTitle(news, rules));
            StringAssert.Contains("<b>1 volontaire</b> arrivera dans 3 j, sans frais. Une armure est", StoryText.FormatNewsBody(news, null, rules));
            news.chapter = 3;
            StringAssert.Contains("<b>3 volontaires</b> arriveront dans 3 j", StoryText.FormatNewsBody(news, null, rules));

            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(settings);
            Assert.AreEqual(4, settings.StoryRules.Support.Soldiers);
            Assert.IsNotNull(settings.ArmoryRules.Find(settings.StoryRules.Support.ArmorId), "l'armure des volontaires est dans le catalogue");
        }
    }
}
