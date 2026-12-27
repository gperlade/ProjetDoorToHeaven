using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Le dernier assaut (étape 165) : les alliances, les traités et le Prométhée comptent dans la mission finale.</summary>
    public sealed class FinaleTests
    {
        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
        private static StoryRules Story => Settings.StoryRules;

        private static CampaignState NewState(int chapter)
        {
            return new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, confidence = 50, storyInitialized = true, storyChapter = chapter };
        }

        private static CampaignState Last(params AllyFaction[] friends)
        {
            CampaignState state = NewState(Story.Chapters.Count - 1);
            state.alliances = new AllianceState();
            foreach (AllyFaction faction in friends)
            {
                state.alliances.levels[(int)faction] = CampaignFinale.AllianceLevel;
            }
            return state;
        }

        private static MissionPlan Plan(CampaignState state)
        {
            GateDestination destination = CampaignStory.GetDestination(state, Story);
            return MissionPlanner.CreateCampaignPlan(state, Settings, destination, new System.Random(5));
        }

        [Test]
        public void OnlyTheLastMission_IsTheFinale()
        {
            CampaignState last = Last();
            string address = CampaignStory.GetDestination(last, Story).Designation;
            Assert.IsTrue(CampaignFinale.IsFinale(last, Story, address));
            Assert.IsFalse(CampaignFinale.IsFinale(last, Story, "P3X-111"));
            Assert.IsFalse(CampaignFinale.IsLastChapter(NewState(0), Story));
            Assert.IsFalse(CampaignFinale.IsLastChapter(NewState(Story.Chapters.Count), Story), "campagne finie");
            // Étape 168 : la porte annonce ce que la mission rapporte ; la dernière ne rapporte que la fin de la guerre.
            Assert.AreEqual("la fin de la guerre", MissionOffer.Format(last, CampaignStory.GetDestination(last, Story), Settings.RewardRules, Story));
            CampaignState earlier = NewState(Story.Chapters.Count - 2);
            StringAssert.Contains("la suite de l'histoire", MissionOffer.Format(earlier, CampaignStory.GetDestination(earlier, Story), Settings.RewardRules, Story));

            // Le chapitre d'avant se termine : deux nouvelles, le chapitre puis les réponses des alliés.
            CampaignState before = NewState(Story.Chapters.Count - 2);
            StoryChapterData chapter = CampaignStory.GetCurrent(before, Story);
            Assert.IsTrue(chapter.IsMission);
            CampaignStory.ApplyMission(before, new MissionReport { victory = true, destination = chapter.Destination.Designation }, Story);
            CollectionAssert.AreEqual(new[] { StoryNewsType.Chapter, StoryNewsType.Finale }, before.storyNews.Select(news => news.type).ToArray());
            StringAssert.Contains("termine la campagne", StoryText.FormatNewsBody(before.storyNews[1], before, Story));
        }

        [Test]
        public void EachFriend_BringsSomething()
        {
            Assert.AreEqual(FinaleHelp.None, Plan(Last()).finaleHelp);
            CampaignState state = Last(AllyFaction.Tokra, AllyFaction.FreeJaffa, AllyFaction.Asgard);
            for (int i = 0; i < CampaignFinale.Treaties; i++)
            {
                state.treaties.Add(new Treaty { designation = "P3X-11" + i });
            }
            MissionPlan plan = Plan(state);
            Assert.AreEqual(FinaleHelp.Tokra | FinaleHelp.FreeJaffa | FinaleHelp.Asgard | FinaleHelp.Worlds, plan.finaleHelp);
            Assert.AreEqual(4, CampaignFinale.CountReady(state, Story));
            state.prometheus = new PrometheusState { stage = CampaignPrometheus.Weapons, engine = true };
            Assert.AreEqual(5, CampaignFinale.CountReady(state, Story));
            Assert.IsTrue(Plan(state).shipCover, "la mission finale se passe à bord");
            Assert.AreEqual(plan.finaleHelp, JsonUtility.FromJson<MissionPlan>(JsonUtility.ToJson(plan)).finaleHelp);

            var modifiers = new List<SkillModifier>();
            CampaignFinale.CollectModifiers(plan, modifiers);
            Assert.AreEqual(1, SkillTreeRules.Sum(modifiers, PerkType.Armor));
            Assert.AreEqual(1, SkillTreeRules.Sum(modifiers, PerkType.Grenades));
            modifiers.Clear();
            CampaignFinale.CollectModifiers(new MissionPlan(), modifiers);
            Assert.IsEmpty(modifiers);
        }

        [Test]
        public void TheFreeJaffa_KeepOneGroupBusy_ButNeverTheThroneRoom()
        {
            MissionPlan alone = Plan(Last()), helped = Plan(Last(AllyFaction.FreeJaffa));
            List<string> many = CampaignProbe.GetEnemies(alone, null, out _, out _), few = CampaignProbe.GetEnemies(helped, null, out _, out _);
            Assert.Less(few.Count, many.Count);
            CollectionAssert.Contains(few, "montu");
            CollectionAssert.Contains(few, "kull");
        }

        [Test]
        public void TheTokra_EmptyHalfOfTheShield()
        {
            var montu = new GameObject("Montu");
            try
            {
                UnitEnergyShield shield = montu.AddComponent<UnitEnergyShield>();
                var type = montu.AddComponent<UnitEnemyType>();
                var data = AssetDatabase.LoadAssetAtPath<EnemyTypeData>("Assets/Data/Enemies/EnemyType_Montu.asset");
                type.Configure(data);
                int full = data.EnergyShield;
                CampaignFinale.WeakenShield(montu, true, new MissionPlan());
                Assert.AreEqual(full, shield.Current);
                CampaignFinale.WeakenShield(montu, false, new MissionPlan { finaleHelp = FinaleHelp.Tokra });
                Assert.AreEqual(full, shield.Current, "seulement le sien");
                CampaignFinale.WeakenShield(montu, true, new MissionPlan { finaleHelp = FinaleHelp.Tokra });
                Assert.AreEqual((full + 1) / 2, shield.Current);
                type.Apply(); // appliqué de nouveau quand le personnage est activé
                Assert.AreEqual((full + 1) / 2, shield.Current);
            }
            finally
            {
                Object.DestroyImmediate(montu);
            }
        }

        [Test]
        public void TheList_SaysWhatIsMissing()
        {
            CampaignState state = Last(AllyFaction.Tokra);
            state.treaties.Add(new Treaty { designation = "P3X-111" });
            string text = CampaignFinale.FormatSupports(state, Story);
            StringAssert.Contains("<color=#8CFF8C><b>Tok'ra</b>", text);
            StringAssert.Contains("<b>Jaffas libres</b> : palier 0 de l'alliance, il faut le palier 2", text);
            StringAssert.Contains("1 traité signé, il en faut 3", text);
            StringAssert.Contains("son armement n'est pas terminé", text);
            Assert.AreEqual(5, text.Split('\n').Length);
            StringAssert.Contains("1 sur 5", CampaignFinale.FormatDestination(state, Story));
        }
    }
}
