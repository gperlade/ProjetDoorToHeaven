using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Fiches des ennemis vaincus (étape 116).</summary>
    public sealed class CampaignArchivesTests
    {
        private static EnemyForceData Forces => AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");

        [Test]
        public void EveryEnemyType_HasItsAdvice()
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:EnemyTypeData", new[] { "Assets/Data/Enemies" }))
            {
                var type = AssetDatabase.LoadAssetAtPath<EnemyTypeData>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotEmpty(EnemyAdvice.Get(type.Key), type.Key);
                Assert.LessOrEqual(EnemyAdvice.Get(type.Key).Length, 200, type.Key);
                count++;
            }
            Assert.GreaterOrEqual(count, 15);
            Assert.IsEmpty(EnemyAdvice.Get("inconnu"));
            Assert.IsEmpty(EnemyAdvice.Get(null));
        }

        [Test]
        public void AllTypes_AreListedOnce_AndFoundByKey()
        {
            List<EnemyTypeData> types = Forces.GetAllTypes();
            CollectionAssert.AllItemsAreUnique(types);
            CollectionAssert.AllItemsAreNotNull(types);
            foreach (string key in new[] { "jaffa", "officier", "zat", "unas", "goauld", "kull", "elite", "ashrak", "canon", "infiltre", "pretre", "tireur", "replicateur", "mere" })
            {
                Assert.IsNotNull(Forces.Find(key), key);
                Assert.IsTrue(types.Contains(Forces.Find(key)), key);
            }
            Assert.IsNull(Forces.Find("inconnu"));
        }

        [Test]
        public void OnlyDefeatedTypes_AreKnown_AndNewOnesAreCounted()
        {
            var state = new CampaignState();
            List<EnemyTypeData> types = Forces.GetAllTypes();
            Assert.IsEmpty(CampaignArchives.GetKnown(state, types));
            Assert.IsEmpty(CampaignArchives.GetKnown(null, types));
            DefeatedEnemy.Add(state.defeatedEnemies, "unas", 2);
            DefeatedEnemy.Add(state.defeatedEnemies, "jaffa", 5);
            List<EnemyTypeData> known = CampaignArchives.GetKnown(state, types);
            Assert.AreEqual(2, known.Count);
            Assert.AreEqual(2, CampaignArchives.CountUnread(state, types));
            CampaignArchives.MarkRead(state, known[0]);
            CampaignArchives.MarkRead(state, known[0]);
            Assert.AreEqual(1, state.readArchives.Count);
            Assert.AreEqual(1, CampaignArchives.CountUnread(state, types));
            state.readArchives = null; // sauvegarde d'avant l'étape 116
            Assert.AreEqual(2, CampaignArchives.CountUnread(state, types));
        }

        [Test]
        public void Sheet_ShowsValues_AbilitiesAndLoot()
        {
            EnemyTypeData jaffa = Forces.Find("jaffa");
            string text = CampaignArchives.FormatEnemy(jaffa);
            StringAssert.Contains(jaffa.Description, text);
            StringAssert.Contains($"Points de vie : {jaffa.MaxHealth}", text);
            StringAssert.Contains(jaffa.Weapon.DisplayName, text);
            StringAssert.Contains(jaffa.Armor.DisplayName, text);
            StringAssert.Contains("Corps à corps", text);
            StringAssert.Contains(EnemyAdvice.Get("jaffa"), text);
            StringAssert.Contains(jaffa.RecoveredWeapon.DisplayName, CampaignArchives.FormatTrophies(jaffa));

            string cannon = CampaignArchives.FormatEnemy(Forces.Find("canon"));
            StringAssert.Contains("Fixé au sol", cannon);
            string unas = CampaignArchives.FormatEnemy(Forces.Find("unas"));
            StringAssert.DoesNotContain("Visée", unas, "sans arme à distance, la visée ne veut rien dire");
            Assert.IsEmpty(CampaignArchives.FormatTrophies(Forces.Find("unas")), "un unas ne laisse rien");
            Assert.AreEqual("1 vaincu", CampaignArchives.FormatCount(1));
            Assert.AreEqual("3 vaincus", CampaignArchives.FormatCount(3));
        }

        [Test]
        public void ResearchAskingForAnEnemy_IsProposed_UntilDone()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            ResearchData project = null;
            foreach (ResearchData candidate in settings.ResearchProjects)
            {
                if (candidate.RequiredEnemy != null && candidate.RequiredChapters == 0)
                {
                    project = candidate;
                    break;
                }
            }
            Assert.IsNotNull(project, "au moins une recherche demande un ennemi vaincu");
            var state = new CampaignState();
            DefeatedEnemy.Add(state.defeatedEnemies, project.RequiredEnemy.Key, 1);
            Assert.IsNotNull(CampaignArchives.FindResearch(state, project.RequiredEnemy, settings.TechnologyRules, settings.ResearchProjects));
            foreach (ResearchData candidate in settings.ResearchProjects)
            {
                state.research.Add(new ResearchProgress { id = candidate.Id, completed = true });
            }
            Assert.IsNull(CampaignArchives.FindResearch(state, project.RequiredEnemy, settings.TechnologyRules, settings.ResearchProjects));
        }
    }
}
