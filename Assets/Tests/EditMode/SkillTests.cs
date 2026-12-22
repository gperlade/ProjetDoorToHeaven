using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Compétences actives des classes (GameDesign, « Classes et compétences », livraison 14b).</summary>
    public sealed class SkillTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in created)
            {
                if (item != null)
                {
                    Object.DestroyImmediate(item);
                }
            }
            created.Clear();
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }

        private SkillData CreateSkill(SkillKind kind, int cost, int cooldown, int uses, int power, float range = 0f)
        {
            SkillData skill = Track(ScriptableObject.CreateInstance<SkillData>());
            skill.Configure(kind.ToString(), kind, cost, cooldown, uses, power, range, string.Empty);
            return skill;
        }

        private UnitSkills CreateSoldierWithSkill(SkillData skill)
        {
            SoldierClassData classData = Track(ScriptableObject.CreateInstance<SoldierClassData>());
            classData.Configure("Classe", 5, null);
            classData.SetActiveSkill(skill);

            GameObject soldier = Track(new GameObject("Soldier"));
            soldier.AddComponent<Unit>();
            soldier.AddComponent<UnitClass>().Configure(classData);
            return soldier.AddComponent<UnitSkills>();
        }

        [Test]
        public void Cooldown_TwoTurns_UsedOnTurn3_AvailableAgainOnTurn6()
        {
            Assert.IsFalse(SkillRules.IsOffCooldown(3, 2, 3), "Tour d'utilisation.");
            Assert.IsFalse(SkillRules.IsOffCooldown(3, 2, 4));
            Assert.IsFalse(SkillRules.IsOffCooldown(3, 2, 5));
            Assert.IsTrue(SkillRules.IsOffCooldown(3, 2, 6));

            Assert.AreEqual(2, SkillRules.GetRestTurnsLeft(3, 2, 3));
            Assert.AreEqual(2, SkillRules.GetRestTurnsLeft(3, 2, 4));
            Assert.AreEqual(1, SkillRules.GetRestTurnsLeft(3, 2, 5));
            Assert.AreEqual(0, SkillRules.GetRestTurnsLeft(3, 2, 6));
        }

        [Test]
        public void Cooldown_NeverUsedOrZero_IsAlwaysAvailable()
        {
            Assert.IsTrue(SkillRules.IsOffCooldown(SkillRules.NeverUsed, 3, 1));
            Assert.AreEqual(0, SkillRules.GetRestTurnsLeft(SkillRules.NeverUsed, 3, 1));
            Assert.IsTrue(SkillRules.IsOffCooldown(3, 0, 4), "Sans repos : de nouveau disponible au tour suivant.");
            Assert.IsTrue(SkillRules.IsOffCooldown(3, 1, 5), "Repos d'1 tour : utilisée au tour 3, disponible au tour 5.");
            Assert.IsFalse(SkillRules.IsOffCooldown(3, 1, 4));
        }

        [Test]
        public void UnitSkills_HealIsLimitedToTwoUsesPerMission()
        {
            UnitSkills skills = CreateSoldierWithSkill(CreateSkill(SkillKind.Heal, 1, 0, 2, 3));

            Assert.AreEqual(2, skills.UsesLeft);
            Assert.IsTrue(skills.IsReady(1));
            skills.MarkUsed(1);
            Assert.AreEqual(1, skills.UsesLeft);
            Assert.IsTrue(skills.IsReady(2));
            skills.MarkUsed(2);
            Assert.AreEqual(0, skills.UsesLeft);
            Assert.IsFalse(skills.IsReady(5), "Plus d'utilisation dans la mission.");
        }

        [Test]
        public void UnitSkills_CooldownBlocksUntilRestIsOver()
        {
            UnitSkills skills = CreateSoldierWithSkill(CreateSkill(SkillKind.Coordination, 0, 3, 0, 1, 5f));

            Assert.AreEqual(-1, skills.UsesLeft, "Illimité.");
            skills.MarkUsed(2);
            Assert.IsFalse(skills.IsReady(5));
            Assert.AreEqual(1, skills.GetRestTurnsLeft(5));
            Assert.IsTrue(skills.IsReady(6));
        }

        [Test]
        public void Heal_TargetsSelfAndTheEightCellsAround()
        {
            var healer = new GridPosition(5, 5);
            Assert.IsTrue(SkillRules.IsHealNeighbor(healer, healer), "Lui-même.");
            Assert.IsTrue(SkillRules.IsHealNeighbor(healer, new GridPosition(6, 5)));
            Assert.IsTrue(SkillRules.IsHealNeighbor(healer, new GridPosition(4, 6)), "Diagonale.");
            Assert.IsFalse(SkillRules.IsHealNeighbor(healer, new GridPosition(7, 5)));
        }

        [Test]
        public void Heal_NeverExceedsMaximumHealth()
        {
            var points = new HitPoints(5);
            points.ApplyDamage(4);

            Assert.AreEqual(3, points.ApplyHealing(3));
            Assert.AreEqual(4, points.Current);
            Assert.AreEqual(1, points.ApplyHealing(3), "Seulement ce qui manque.");
            Assert.AreEqual(5, points.Current);
            Assert.AreEqual(0, points.ApplyHealing(3));
        }

        [Test]
        public void Heal_HealthNotifiesAndKnowsWhenWounded()
        {
            Health health = Track(new GameObject("Soldier")).AddComponent<Health>();
            int healedEvent = 0;
            health.Healed += (h, amount) => healedEvent = amount;

            Assert.IsFalse(health.IsWounded);
            health.TakeDamage(2);
            Assert.IsTrue(health.IsWounded);
            Assert.AreEqual(2, health.Heal(3));
            Assert.AreEqual(2, healedEvent);
            Assert.IsFalse(health.IsWounded);
        }

        [Test]
        public void Coordination_RestoresOnePointWithoutExceedingTheMaximum()
        {
            var points = new ActionPoints(2);
            Assert.AreEqual(0, points.Restore(1), "Déjà au maximum.");
            points.TrySpend(2);
            Assert.AreEqual(1, points.Restore(1));
            Assert.AreEqual(1, points.Current);
        }

        [Test]
        public void Coordination_RefusesFullAllyOverwatchAndHunker()
        {
            Assert.IsTrue(SkillRules.CanReceiveCoordination(1, 2, false, false));
            Assert.IsFalse(SkillRules.CanReceiveCoordination(2, 2, false, false), "Points au maximum.");
            Assert.IsFalse(SkillRules.CanReceiveCoordination(0, 2, true, false), "En vigilance.");
            Assert.IsFalse(SkillRules.CanReceiveCoordination(0, 2, false, true), "À l'abri.");
        }

        [Test]
        public void Suppression_AppliesPenaltyToTheSuppressedShooter()
        {
            GameObject guard = Track(new GameObject("Guard"));
            Unit unit = guard.AddComponent<Unit>();
            UnitSuppression suppression = guard.AddComponent<UnitSuppression>();
            int changes = 0;
            suppression.StatusChanged += status => changes++;

            Assert.AreEqual(0, UnitSuppression.GetPenalty(unit));
            Unit jaffa = Track(new GameObject("Jaffa")).AddComponent<Unit>();
            suppression.Apply(30, jaffa);
            Assert.IsTrue(suppression.IsActive);
            Assert.AreSame(jaffa, suppression.Source, "Le tireur est retenu pour l'animation des tirs.");
            Assert.AreEqual(30, UnitSuppression.GetPenalty(unit));
            suppression.End();
            Assert.IsFalse(suppression.IsActive);
            Assert.IsNull(suppression.Source);
            Assert.AreEqual(0, UnitSuppression.GetPenalty(unit));
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void Suppression_ReducesHitChanceWithItsOwnLine()
        {
            var modifiers = new List<HitModifier>();
            int chance = HitChanceCalculator.Calculate(65, CoverLevel.None, 0f, modifiers, suppressionPenalty: 30);

            Assert.AreEqual(35, chance);
            Assert.IsTrue(modifiers.Exists(m => m.Label == HitChanceCalculator.SuppressedLabel && m.Value == -30));
            Assert.AreEqual(5, HitChanceCalculator.Calculate(65, CoverLevel.Full, 0f, null, suppressionPenalty: 30), "Minimum 5 %.");
        }

        [Test]
        public void Suppression_GuardCannotMove()
        {
            Assert.AreEqual(EnemyActionKind.Shoot, EnemyDecisionMaker.PreventMoveIfSuppressed(EnemyActionKind.SeekCover, true),
                "Il ne peut pas aller à couvert : il tire depuis sa case.");
            Assert.AreEqual(EnemyActionKind.EndTurn, EnemyDecisionMaker.PreventMoveIfSuppressed(EnemyActionKind.Advance, true),
                "Il ne peut pas avancer : il attend.");
            Assert.AreEqual(EnemyActionKind.Shoot, EnemyDecisionMaker.PreventMoveIfSuppressed(EnemyActionKind.Shoot, true));
            Assert.AreEqual(EnemyActionKind.SeekCover, EnemyDecisionMaker.PreventMoveIfSuppressed(EnemyActionKind.SeekCover, false));
            Assert.AreEqual(EnemyActionKind.Advance, EnemyDecisionMaker.PreventMoveIfSuppressed(EnemyActionKind.Advance, false));
        }

        [Test]
        public void Hud_SkillTexts()
        {
            Assert.AreEqual("SOINS ×2\n<size=16>(6)</size>", SkillHud.FormatButtonLabel("Soins", 2, 0));
            Assert.AreEqual("ASSAUT ÉCLAIR\n<size=16>REPOS 2</size>", SkillHud.FormatButtonLabel("Assaut éclair", -1, 2));
            Assert.AreEqual("TIR DE SUPPRESSION", TargetingHud.FormatAimTitle(AimPurpose.Suppression));
            Assert.AreEqual("VISÉE", TargetingHud.FormatAimTitle(AimPurpose.Shot));

            Assert.AreEqual("+3 PV", FloatingTextView.FormatSkillEffect(CreateSkill(SkillKind.Heal, 1, 0, 2, 3), 3));
            Assert.AreEqual("+1 PA", FloatingTextView.FormatSkillEffect(CreateSkill(SkillKind.Coordination, 0, 3, 0, 1), 1));
            Assert.AreEqual("SUPPRESSION", FloatingTextView.FormatSkillEffect(CreateSkill(SkillKind.Suppression, 1, 1, 0, 30), 30));
            Assert.AreEqual(string.Empty, FloatingTextView.FormatSkillEffect(CreateSkill(SkillKind.AssaultMove, 1, 2, 0, 0), 0));
        }
    }
}
