using DoorToHeaven.AI;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Postures et compétences des ennemis (étape 42) : conditions d'utilisation, repos, valeurs des fichiers, textes.</summary>
    public sealed class EnemySkillTests
    {
        [TestCase(2, 1, false, true)]
        [TestCase(2, 0, false, false)] // personne ne tirera après lui
        [TestCase(1, 1, false, false)] // dernier point : il vaut mieux tirer
        [TestCase(1, 2, false, true)]
        [TestCase(2, 3, true, false)]  // déjà désigné
        [TestCase(0, 3, false, false)]
        public void Mark_IsUsedWhenAlliesFireAfterwards(int points, int allies, bool alreadyMarked, bool expected)
        {
            Assert.AreEqual(expected, EnemySkillRules.ShouldMark(points, allies, alreadyMarked));
        }

        [TestCase(44, false, true)]
        [TestCase(45, false, false)]
        [TestCase(20, true, false)]
        [TestCase(-1, false, false)]
        public void Suppression_IsForWellProtectedSoldiers(int hitChance, bool alreadySuppressed, bool expected)
        {
            Assert.AreEqual(expected, EnemySkillRules.ShouldSuppress(hitChance, alreadySuppressed, 45));
        }

        [TestCase(0, 0, false)]
        [TestCase(1, 49, true)]
        [TestCase(1, 50, false)]
        [TestCase(2, 95, true)]
        public void Shockwave_NeedsTwoSoldiers_OrOneHardToHit(int soldiers, int hitChance, bool expected)
        {
            Assert.AreEqual(expected, EnemySkillRules.ShouldShockwave(soldiers, hitChance, 50));
        }

        [Test]
        public void Overwatch_ReplacesWaiting_OnlyWhenSoldiersAreKnownButUnseen()
        {
            Assert.IsTrue(EnemySkillRules.ShouldWatchInsteadOfWaiting(1, 0, true, true));
            Assert.IsFalse(EnemySkillRules.ShouldWatchInsteadOfWaiting(0, 0, true, true), "plus de point");
            Assert.IsFalse(EnemySkillRules.ShouldWatchInsteadOfWaiting(2, 1, true, true), "un soldat en vue");
            Assert.IsFalse(EnemySkillRules.ShouldWatchInsteadOfWaiting(2, 0, false, true), "il ne sait pas où regarder");
            Assert.IsFalse(EnemySkillRules.ShouldWatchInsteadOfWaiting(2, 0, true, false), "sous suppression");
        }

        [Test]
        public void Overwatch_AfterAnAdvance_IsAMatterOfChance_AndOfCover()
        {
            Assert.IsTrue(EnemySkillRules.ShouldWatchAfterAdvance(true, 1, true, true, 49, 50));
            Assert.IsFalse(EnemySkillRules.ShouldWatchAfterAdvance(true, 1, true, true, 50, 50));
            Assert.IsFalse(EnemySkillRules.ShouldWatchAfterAdvance(true, 1, false, true, 0, 50), "à découvert : il continue");
            Assert.IsFalse(EnemySkillRules.ShouldWatchAfterAdvance(false, 1, true, true, 0, 50), "il n'a pas encore avancé");
            Assert.IsFalse(EnemySkillRules.ShouldWatchAfterAdvance(true, 2, true, true, 0, 50));
        }

        [Test]
        public void Hunker_IsForWoundedEnemies_CoveredAndWithoutAGoodShot()
        {
            Assert.IsTrue(EnemySkillRules.ShouldHunker(2, 5, 40, 1, 1, 0, 30, 45));
            Assert.IsFalse(EnemySkillRules.ShouldHunker(3, 5, 40, 1, 1, 0, 30, 45), "pas assez blessé");
            Assert.IsFalse(EnemySkillRules.ShouldHunker(2, 5, 40, 2, 1, 0, 30, 45), "il tire d'abord");
            Assert.IsFalse(EnemySkillRules.ShouldHunker(2, 5, 40, 1, 1, 1, 30, 45), "à découvert, l'abri ne sert à rien");
            Assert.IsFalse(EnemySkillRules.ShouldHunker(2, 5, 40, 1, 0, 0, 30, 45), "personne ne le voit");
            Assert.IsFalse(EnemySkillRules.ShouldHunker(2, 5, 40, 1, 1, 0, 45, 45), "bon tir possible");
        }

        [Test]
        public void EmptyMagazine_ReloadsBeforeWatching()
        {
            Assert.AreEqual(EnemyActionKind.Reload, EnemyDecisionMaker.ReloadIfMagazineEmpty(EnemyActionKind.Overwatch, false));
            Assert.AreEqual(EnemyActionKind.Overwatch, EnemyDecisionMaker.ReloadIfMagazineEmpty(EnemyActionKind.Overwatch, true));
            Assert.AreEqual(EnemyActionKind.Hunker, EnemyDecisionMaker.ReloadIfMagazineEmpty(EnemyActionKind.Hunker, false));
        }

        [Test]
        public void Skills_RestBetweenTwoUses()
        {
            var type = ScriptableObject.CreateInstance<EnemyTypeData>();
            var mark = ScriptableObject.CreateInstance<SkillData>();
            var enemy = new GameObject("Ennemi");
            try
            {
                mark.Configure("Désignation", SkillKind.Mark, 1, 2, 0, 15, 0f, "désigne un soldat.");
                type.SetSkills(mark);
                var unit = enemy.AddComponent<Unit>();
                Assert.IsNull(EnemySkills.Find(unit, SkillKind.Mark), "sans type, aucune compétence");
                enemy.AddComponent<UnitEnemyType>().Configure(type);
                Assert.AreSame(mark, EnemySkills.Find(unit, SkillKind.Mark));
                Assert.IsNull(EnemySkills.Find(unit, SkillKind.Shockwave));

                Assert.IsFalse(EnemySkills.TryGetReady(unit, SkillKind.Mark, 3, 0, out _), "pas assez de points");
                Assert.IsTrue(EnemySkills.TryGetReady(unit, SkillKind.Mark, 3, 1, out SkillData ready));
                EnemySkills.MarkUsed(unit, ready, 3);
                Assert.IsFalse(EnemySkills.TryGetReady(unit, SkillKind.Mark, 4, 2, out _));
                Assert.IsFalse(EnemySkills.TryGetReady(unit, SkillKind.Mark, 5, 2, out _));
                Assert.IsTrue(EnemySkills.TryGetReady(unit, SkillKind.Mark, 6, 2, out _));
                StringAssert.Contains("Désignation : désigne un soldat.", UnitEnemyType.FormatTraits(type));
            }
            finally
            {
                Object.DestroyImmediate(enemy);
                Object.DestroyImmediate(type);
                Object.DestroyImmediate(mark);
            }
        }

        [TestCase("Officier", SkillKind.Mark)]
        [TestCase("Elite", SkillKind.Suppression)]
        [TestCase("Goauld", SkillKind.Shockwave)]
        public void EnemyFiles_HaveTheirSkill(string file, SkillKind kind)
        {
            var type = AssetDatabase.LoadAssetAtPath<EnemyTypeData>($"Assets/Data/Enemies/EnemyType_{file}.asset");
            Assert.IsNotNull(type);
            Assert.AreEqual(1, type.Skills.Count);
            SkillData skill = type.Skills[0];
            Assert.AreEqual(kind, skill.Kind);
            Assert.Greater(skill.Power, 0);
            Assert.Greater(skill.CooldownTurns, 0, "jamais deux tours de suite");
            Assert.Greater(skill.DurationTurns, 0);
            Assert.IsNotEmpty(FloatingTextView.FormatEnemySkillEffect(skill, 1));
        }

        [Test]
        public void Announcements()
        {
            Assert.AreEqual("Officier C : Désignation sur Bravo", EnemyActionAnnouncer.FormatSkill("Officier C", "Bravo", "Désignation"));
            Assert.AreEqual("Goa'uld H : Onde de choc", EnemyActionAnnouncer.FormatSkill("Goa'uld H", null, "Onde de choc"));
            Assert.AreEqual("Garde A se met en vigilance", EnemyActionAnnouncer.FormatStance("Garde A", EnemyActionKind.Overwatch));
            Assert.AreEqual("Garde A se met à l'abri", EnemyActionAnnouncer.FormatStance("Garde A", EnemyActionKind.Hunker));
        }
    }
}
