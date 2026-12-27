using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Sommation (étape 139) : chances qu'un ennemi se rende, et ennemis à qui on peut le demander.</summary>
    public sealed class SurrenderTests
    {
        [Test]
        public void WithoutAReason_NobodySurrenders()
        {
            Assert.AreEqual(0, SurrenderRules.GetChance(false, false, false, false, 0, 50));
        }

        [Test]
        public void ReasonsAddUp_AndTheSpeakerCounts()
        {
            Assert.AreEqual(20, SurrenderRules.GetChance(false, false, true, false, 0, 0), "isolé");
            Assert.AreEqual(45, SurrenderRules.GetChance(false, true, true, false, 0, 0), "isolé et blessé");
            Assert.AreEqual(65, SurrenderRules.GetChance(false, true, true, false, 0, 20), "à un Jaffa");
            Assert.AreEqual(45, SurrenderRules.GetChance(false, true, true, false, 20, 20), "un garde d'élite hésite plus");
            Assert.AreEqual(SurrenderRules.MaxChance, SurrenderRules.GetChance(true, true, true, true, 0, 20), "jamais gagné d'avance");
        }

        [Test]
        public void BelowTheMinimum_NothingIsProposed()
        {
            Assert.AreEqual(0, SurrenderRules.GetChance(false, false, false, true, 0, 0), "secoué ne suffit pas");
            Assert.AreEqual(20, SurrenderRules.GetChance(false, false, false, true, 0, 10));
            Assert.AreEqual(0, SurrenderRules.GetChance(false, true, false, false, 20, 0));
        }

        [Test]
        public void OnlyJaffasAndHumansSurrender_AndTheirChiefsAreKnown()
        {
            var canSurrender = new List<string>();
            var leaders = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:EnemyTypeData", new[] { "Assets/Data/Enemies" }))
            {
                var type = AssetDatabase.LoadAssetAtPath<EnemyTypeData>(AssetDatabase.GUIDToAssetPath(guid));
                if (type.CanSurrender)
                {
                    canSurrender.Add(type.Key);
                    Assert.IsFalse(type.ImmuneToStun || type.IsUnique, type.Key);
                    StringAssert.Contains("se rendre", UnitEnemyType.FormatTraits(type));
                }
                if (SurrenderRules.IsLeader(type))
                {
                    leaders.Add(type.Key);
                }
            }
            CollectionAssert.AreEquivalent(new[] { "jaffa", "zat", "tireur", "elite", "officier", "agent", "commando", "cellule" }, canSurrender);
            CollectionAssert.AreEquivalent(new[] { "officier", "goauld", "montu", "pretre", "cellule", "directeur" }, leaders);
        }

        [Test]
        public void JaffaAndArchaeologist_SpeakBetter()
        {
            Assert.AreEqual(20, LoadClass("Jaffa").Persuasion);
            Assert.AreEqual(10, LoadClass("Archeologue").Persuasion);
            Assert.AreEqual(0, LoadClass("Soldat").Persuasion);
            Assert.AreEqual(0, LoadClass("Scientifique").Persuasion);
        }

        [Test]
        public void TheAnswer_HasItsLines()
        {
            foreach (SquadVoice voice in new[] { SquadVoice.Military, SquadVoice.Scholar, SquadVoice.Jaffa })
            {
                Assert.IsNotNull(SquadLines.Get("surrender", voice));
                Assert.IsNotNull(SquadLines.Get("refused", voice));
            }
        }

        private static SoldierClassData LoadClass(string name)
        {
            return AssetDatabase.LoadAssetAtPath<SoldierClassData>($"Assets/Data/Classes/Class_{name}.asset");
        }
    }
}
