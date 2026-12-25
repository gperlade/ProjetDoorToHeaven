using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Difficulté choisie au début d'une campagne (étape 52) : budget, financement, menace, invasion, ennemis, anciennes sauvegardes.</summary>
    public sealed class DifficultyTests
    {
        private CampaignSettings settings;

        [SetUp]
        public void SetUp()
        {
            CampaignSession.End();
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(settings);
        }

        [TearDown]
        public void TearDown() => CampaignSession.End();

        [Test]
        public void FourLevels_FromTheEasiestToTheHardest()
        {
            CollectionAssert.AreEqual(new[] { CampaignDifficulty.Rookie, CampaignDifficulty.Veteran, CampaignDifficulty.Commander, CampaignDifficulty.Legend },
                settings.DifficultyLevels.Select(level => level.id).ToArray());
            for (int i = 1; i < settings.DifficultyLevels.Length; i++)
            {
                DifficultyLevel easier = settings.DifficultyLevels[i - 1], harder = settings.DifficultyLevels[i];
                Assert.Less(harder.startingBudgetPercent, easier.startingBudgetPercent, harder.name);
                Assert.Less(harder.fundingPercent, easier.fundingPercent, harder.name);
                Assert.Less(harder.threatTimePercent, easier.threatTimePercent, harder.name);
                Assert.Less(harder.invasionTimePercent, easier.invasionTimePercent, harder.name);
                Assert.Greater(harder.enemyAim, easier.enemyAim, harder.name);
                Assert.GreaterOrEqual(harder.enemyHealth, easier.enemyHealth, harder.name);
                Assert.AreEqual(DifficultyRules.GetName(harder.id), harder.name);
            }
            DifficultyLevel normal = settings.GetDifficulty(CampaignDifficulty.Veteran);
            Assert.AreEqual(100, normal.fundingPercent);
            Assert.AreEqual(0, normal.enemyAim);
        }

        [Test]
        public void OldSave_IsVeteran()
        {
            Assert.AreEqual(CampaignDifficulty.Veteran, JsonUtility.FromJson<CampaignState>("{\"budget\":5}").difficulty);
            Assert.AreEqual(0, JsonUtility.FromJson<MissionPlan>("{\"seed\":5}").enemyAimBonus);
            Assert.AreEqual(CampaignDifficulty.Veteran, DifficultyRules.Find(null, CampaignDifficulty.Legend).id, "liste vide : difficulté normale");
        }

        [Test]
        public void Budget_Funding_Invasion_FollowTheCampaignInProgress()
        {
            CampaignState normal = CampaignRules.CreateNew(settings);
            CampaignSession.Begin(normal);
            long funding = settings.FundingRules.BaseFunding;
            int hours = settings.StoryRules.HoursPerSegment;
            Assert.AreEqual(4, settings.StoryRules.Support.Soldiers);

            CampaignState legend = CampaignRules.CreateNew(settings, null, CampaignDifficulty.Legend);
            Assert.Less(legend.budget, normal.budget);
            Assert.AreEqual(funding, settings.FundingRules.BaseFunding, "la campagne en cours est encore la première");
            CampaignSession.Begin(legend);
            Assert.AreEqual(funding * 85 / 100, settings.FundingRules.BaseFunding);
            Assert.Less(settings.StoryRules.HoursPerSegment, hours);
            Assert.IsNull(settings.StoryRules.Support, "Légende : aucun renfort");

            CampaignSession.End();
            Assert.AreEqual(funding, settings.FundingRules.BaseFunding);
            Assert.AreEqual(hours, settings.StoryRules.HoursPerSegment);
        }

        [Test]
        public void Threat_ComesFasterOnHarderLevels()
        {
            int previous = 0;
            foreach (DifficultyLevel level in settings.DifficultyLevels)
            {
                int threat = CampaignThreat.GetLevel(new CampaignState { day = 90, missionsWon = 6, difficulty = level.id }, settings);
                Assert.Greater(threat, previous, level.name);
                previous = threat;
            }
        }

        [Test]
        public void Mission_KeepsTheBonusOfTheEnemies()
        {
            CampaignState state = CampaignRules.CreateNew(settings, null, CampaignDifficulty.Legend);
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, settings, settings.Destinations[0], new System.Random(3));
            Assert.AreEqual(10, plan.enemyAimBonus);
            Assert.AreEqual(1, plan.enemyHealthBonus);

            var type = AssetDatabase.LoadAssetAtPath<EnemyTypeData>("Assets/Data/Enemies/EnemyType_Jaffa.asset");
            var enemy = new GameObject("Enemy", typeof(Unit), typeof(Health), typeof(Combatant), typeof(UnitEnemyType));
            enemy.GetComponent<UnitEnemyType>().Configure(type, plan.enemyAimBonus, plan.enemyHealthBonus);
            Assert.AreEqual(type.MaxHealth + 1, enemy.GetComponent<Health>().Max);
            Assert.AreEqual(type.Aim + 10, enemy.GetComponent<Combatant>().Aim);
            enemy.GetComponent<UnitEnemyType>().Configure(type, -10, -50);
            Assert.AreEqual(1, enemy.GetComponent<Health>().Max, "au moins 1 point de vie");
            Object.DestroyImmediate(enemy);
        }

        [Test]
        public void Texts_ShowTheEffects()
        {
            Assert.AreEqual("Budget de départ 1 000 000 $", DifficultyRules.FormatEffects(settings.GetDifficulty(CampaignDifficulty.Veteran), 1000000));
            Assert.AreEqual("Budget de départ 800 000 $ · financement −15 % · visée des ennemis +10 · PV des ennemis +1",
                DifficultyRules.FormatEffects(settings.GetDifficulty(CampaignDifficulty.Legend), 1000000));
        }
    }
}
