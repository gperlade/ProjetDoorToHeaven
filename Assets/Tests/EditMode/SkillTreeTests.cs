using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Arbres de compétences, spécialisations et nouvelles compétences actives (étape 37).</summary>
    public sealed class SkillTreeTests
    {
        private readonly List<Object> created = new List<Object>();
        private SkillData specialA;
        private SkillData specialB;
        private SkillTreeNode[] tree;

        [SetUp]
        public void SetUp()
        {
            specialA = CreateSkill(SkillKind.AimedShot, 1, 3, 0, 15);
            specialB = CreateSkill(SkillKind.Suppression, 1, 2, 0, 30);
            tree = new[]
            {
                new SkillTreeNode("r1a", "R1 A", "Effet A.", 1, 0, null, new SkillModifier(PerkType.Aim, 5)),
                new SkillTreeNode("r1b", "R1 B", "Effet B.", 1, 0, null, new SkillModifier(PerkType.Health, 1)),
                new SkillTreeNode("r2a", "R2 A", "", 2, 0, null, new SkillModifier(PerkType.Ammo, 1)),
                new SkillTreeNode("r2b", "R2 B", "", 2, 0, null, new SkillModifier(PerkType.Defense, 10)),
                new SkillTreeNode("r3a", "Spé A", "", 3, 1, specialA),
                new SkillTreeNode("r3b", "Spé B", "", 3, 2, specialB),
                new SkillTreeNode("r4a1", "R4 A1", "", 4, 1, null, new SkillModifier(PerkType.SkillPower, 10, SkillKind.AimedShot)),
                new SkillTreeNode("r4a2", "R4 A2", "", 4, 1, null, new SkillModifier(PerkType.Damage, 1)),
                new SkillTreeNode("r4b1", "R4 B1", "", 4, 2, null, new SkillModifier(PerkType.Grenades, 1)),
                new SkillTreeNode("r4b2", "R4 B2", "", 4, 2, null, new SkillModifier(PerkType.SkillPower, 10, SkillKind.Suppression)),
                new SkillTreeNode("r5a1", "R5 A1", "", 5, 1, null, new SkillModifier(PerkType.CriticalChance, 15)),
                new SkillTreeNode("r5a2", "R5 A2", "", 5, 1, null, new SkillModifier(PerkType.SkillCooldown, 1, SkillKind.AimedShot)),
                new SkillTreeNode("r5b1", "R5 B1", "", 5, 2, null, new SkillModifier(PerkType.Armor, 1)),
                new SkillTreeNode("r5b2", "R5 B2", "", 5, 2, null, new SkillModifier(PerkType.SkillCooldown, 1, SkillKind.Suppression))
            };
        }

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

        /// <summary>Règles de test : la classe « Soldat » a l'arbre, la classe « Jaffa » n'en a pas (compétences réservées).</summary>
        private ProgressionRules Rules()
        {
            PromotionStep[] soldier = CampaignProgression.CreatePlaceholderPromotions("soldat", new[] { 0, 1, 0, 1, 0 }, new[] { 4, 4, 4, 4, 4 });
            PromotionStep[] jaffa = CampaignProgression.CreatePlaceholderPromotions("jaffa", new[] { 1, 0, 1, 0, 1 }, new[] { 2, 2, 2, 2, 2 });
            return ProgressionRules.CreateDefault(
                classId => classId == "Jaffa" ? SoldierOrigin.Jaffa : SoldierOrigin.Earth,
                classId => classId == "Jaffa" ? jaffa : soldier,
                classId => classId == "Soldat" ? tree : null);
        }

        private static SoldierRecord Soldier(int rank, string classId = "Soldat", params string[] skills)
        {
            return new SoldierRecord { id = 1, name = "Ren Nakamura", classId = classId, rank = rank, xp = 0, skills = new List<string>(skills) };
        }

        private static List<string> Ids(List<SkillTreeNode> nodes)
        {
            var ids = new List<string>();
            foreach (SkillTreeNode node in nodes)
            {
                ids.Add(node.id);
            }
            return ids;
        }

        // ------------------------------------------------------------------
        // Règles de l'arbre
        // ------------------------------------------------------------------

        [Test]
        public void Validate_AcceptsTheExpectedShape_AndReportsErrors()
        {
            var errors = new List<string>();
            Assert.IsTrue(SkillTreeRules.Validate(tree, 3, 5, errors), string.Join(" ", errors));

            var broken = new List<SkillTreeNode>(tree)
            {
                new SkillTreeNode("r1a", "Doublon", "", 1, 0, null),
                new SkillTreeNode("r2c", "Trop tôt", "", 2, 1, null)
            };
            broken[4] = new SkillTreeNode("r3a", "Spé A sans compétence", "", 3, 1, null);
            Assert.IsFalse(SkillTreeRules.Validate(broken, 3, 5, errors));
            Assert.IsTrue(errors.Exists(e => e.Contains("double")), "Identifiant en double signalé.");
            Assert.IsTrue(errors.Exists(e => e.Contains("compétence active")), "Spécialisation sans compétence active signalée.");
            Assert.IsTrue(errors.Exists(e => e.Contains("avant le rang")), "Spécialisation trop tôt signalée.");
        }

        [Test]
        public void Options_OfferBothSpecializations_ThenOnlyTheChosenOne()
        {
            var options = new List<SkillTreeNode>();
            var acquired = new List<string> { "r1a", "r2b" };
            SkillTreeRules.GetOptions(tree, acquired, 3, options);
            CollectionAssert.AreEqual(new[] { "r3a", "r3b" }, Ids(options));
            Assert.AreEqual(0, SkillTreeRules.GetSpecializationBranch(tree, acquired));

            acquired.Add("r3b");
            Assert.AreEqual(2, SkillTreeRules.GetSpecializationBranch(tree, acquired));
            SkillTreeRules.GetOptions(tree, acquired, 4, options);
            CollectionAssert.AreEqual(new[] { "r4b1", "r4b2" }, Ids(options));
            Assert.AreSame(specialB, SkillTreeRules.GetActiveSkill(tree, acquired));
        }

        [Test]
        public void NodeState_ShowsAcquiredAvailableLockedAndNotChosen()
        {
            var acquired = new List<string> { "r1a" };
            Assert.AreEqual(SkillNodeState.Acquired, SkillTreeRules.GetNodeState(tree, tree[0], acquired, 2));
            Assert.AreEqual(SkillNodeState.NotChosen, SkillTreeRules.GetNodeState(tree, tree[1], acquired, 2), "L'autre choix du rang 1.");
            Assert.AreEqual(SkillNodeState.Available, SkillTreeRules.GetNodeState(tree, tree[2], acquired, 2));
            Assert.AreEqual(SkillNodeState.Locked, SkillTreeRules.GetNodeState(tree, tree[2], acquired, 1), "Grade pas encore atteint.");
            Assert.AreEqual(SkillNodeState.Locked, SkillTreeRules.GetNodeState(tree, tree[4], acquired, 2));

            acquired.AddRange(new[] { "r2a", "r3a" });
            Assert.AreEqual(SkillNodeState.NotChosen, SkillTreeRules.GetNodeState(tree, tree[5], acquired, 3), "L'autre spécialisation.");
            Assert.AreEqual(SkillNodeState.NotChosen, SkillTreeRules.GetNodeState(tree, tree[8], acquired, 3), "Suite de l'autre spécialisation.");
            Assert.AreEqual(SkillNodeState.Locked, SkillTreeRules.GetNodeState(tree, tree[6], acquired, 3));
            Assert.AreEqual(SkillNodeState.Available, SkillTreeRules.GetNodeState(tree, tree[6], acquired, 4));
        }

        // ------------------------------------------------------------------
        // Progression du soldat
        // ------------------------------------------------------------------

        [Test]
        public void Progression_ChoosesInOrder_AndGivesTheSpecialization()
        {
            ProgressionRules rules = Rules();
            SoldierRecord soldier = Soldier(2);
            Assert.IsTrue(CampaignProgression.HasSkillTree(soldier, rules));
            Assert.AreEqual(2, CampaignProgression.GetPendingChoices(soldier));
            Assert.IsFalse(CampaignProgression.TryChooseNode(soldier, "r2a", rules), "Le rang 1 se choisit d'abord.");
            Assert.IsTrue(CampaignProgression.TryChooseNode(soldier, "r1b", rules));
            Assert.IsTrue(CampaignProgression.TryChooseSkill(soldier, false, rules), "Deuxième choix proposé au rang 2.");
            CollectionAssert.AreEqual(new[] { "r1b", "r2b" }, soldier.skills);
            Assert.AreEqual(0, CampaignProgression.GetPendingChoices(soldier));
            Assert.IsFalse(CampaignProgression.TryChooseNode(soldier, "r3a", rules), "Rien à choisir.");

            soldier.rank = 3;
            var options = new List<SkillTreeNode>();
            Assert.IsTrue(CampaignProgression.TryGetChoiceOptions(soldier, rules, options));
            CollectionAssert.AreEqual(new[] { "r3a", "r3b" }, Ids(options));
            Assert.IsTrue(CampaignProgression.TryChooseNode(soldier, "r3a", rules));
            Assert.AreSame(specialA, CampaignProgression.GetSpecialSkill(soldier, rules));
            Assert.AreEqual("Spé A", CampaignProgression.GetSpecializationName(soldier, rules));
            Assert.AreEqual("Spécialisation : Spé A — Compétences : R1 B, R2 B, Spé A", CampaignProgression.FormatSkills(soldier, rules));

            var modifiers = new List<SkillModifier>();
            CampaignProgression.CollectModifiers(soldier, rules, modifiers);
            Assert.AreEqual(1, SkillTreeRules.Sum(modifiers, PerkType.Health));
            Assert.AreEqual(10, SkillTreeRules.Sum(modifiers, PerkType.Defense));
            Assert.AreEqual(0, SkillTreeRules.Sum(modifiers, PerkType.Aim));
        }

        [Test]
        public void Progression_WithoutTree_KeepsPlaceholderSkills()
        {
            ProgressionRules rules = Rules();
            SoldierRecord jaffa = Soldier(1, "Jaffa");
            Assert.IsFalse(CampaignProgression.HasSkillTree(jaffa, rules));
            Assert.IsTrue(CampaignProgression.TryChooseSkill(jaffa, true, rules));
            CollectionAssert.AreEqual(new[] { "comp_active_jaffa_1" }, jaffa.skills);
            Assert.IsFalse(CampaignProgression.MigratePlaceholderSkills(jaffa, rules), "Sans arbre, rien à convertir.");
            StringAssert.Contains("encore à créer", CampaignProgression.FormatPromotionChoice(Soldier(1, "Jaffa"), rules));
        }

        [Test]
        public void Migration_ReplacesPlaceholdersByTreeChoices()
        {
            ProgressionRules rules = Rules();
            SoldierRecord soldier = Soldier(3, "Soldat", "comp_passive_soldat_1", "comp_active_soldat_2", "comp_passive_soldat_3");
            Assert.IsTrue(CampaignProgression.MigratePlaceholderSkills(soldier, rules));
            CollectionAssert.AreEqual(new[] { "r1b", "r2a", "r3b" }, soldier.skills, "Active : premier choix ; passive : deuxième.");
            Assert.IsFalse(CampaignProgression.MigratePlaceholderSkills(soldier, rules), "Déjà converti.");

            var state = new CampaignState();
            state.soldiers.Add(Soldier(1, "Soldat", "comp_active_soldat_1"));
            state.soldiers.Add(Soldier(1, "Jaffa", "comp_active_jaffa_1"));
            Assert.AreEqual(1, CampaignProgression.MigratePlaceholderSkills(state, rules));
            CollectionAssert.AreEqual(new[] { "r1a" }, state.soldiers[0].skills);
            CollectionAssert.AreEqual(new[] { "comp_active_jaffa_1" }, state.soldiers[1].skills);
        }

        [Test]
        public void PromotionChoice_ListsTheOptions_AndAnnouncesTheSpecialization()
        {
            ProgressionRules rules = Rules();
            string first = CampaignProgression.FormatPromotionChoice(Soldier(1), rules);
            StringAssert.Contains("Choisissez une compétence (choix définitif).", first);
            StringAssert.Contains("• <b>R1 A</b> — Effet A.", first);
            StringAssert.Contains("• <b>R1 B</b> — Effet B.", first);

            string specialization = CampaignProgression.FormatPromotionChoice(Soldier(3, "Soldat", "r1a", "r2a"), rules);
            StringAssert.Contains("Choisissez sa spécialisation", specialization);
            StringAssert.Contains("Spé B", specialization);
        }

        // ------------------------------------------------------------------
        // Combat : emplacements, effets permanents, effets temporaires
        // ------------------------------------------------------------------

        private GameObject CreateSoldier(SkillData classSkill)
        {
            SoldierClassData classData = Track(ScriptableObject.CreateInstance<SoldierClassData>());
            classData.Configure("Classe", 5, null);
            classData.SetActiveSkill(classSkill);
            GameObject soldier = Track(new GameObject("Soldier"));
            soldier.AddComponent<Unit>();
            soldier.AddComponent<UnitClass>().Configure(classData);
            return soldier;
        }

        [Test]
        public void UnitSkills_SpecialSlotIsIndependent_AndPerksChangeTheValues()
        {
            SkillData heal = CreateSkill(SkillKind.Heal, 1, 0, 2, 3);
            SkillData shield = CreateSkill(SkillKind.Shield, 1, 3, 0, 25, 6f);
            GameObject soldier = CreateSoldier(heal);
            UnitSkills skills = soldier.AddComponent<UnitSkills>();
            Assert.IsNull(skills.SpecialSkill);
            skills.SetSpecialSkill(shield);
            Assert.AreSame(shield, skills.GetSkill(UnitSkills.SpecialSlot));
            Assert.AreEqual(UnitSkills.SpecialSlot, skills.FindSlot(shield));
            Assert.AreEqual(UnitSkills.ClassSlot, skills.FindSlot(heal));

            skills.MarkUsed(UnitSkills.SpecialSlot, 2);
            Assert.IsFalse(skills.IsReady(UnitSkills.SpecialSlot, 3));
            Assert.IsTrue(skills.IsReady(UnitSkills.ClassSlot, 3), "L'autre emplacement n'est pas touché.");
            Assert.AreEqual(3, skills.GetRestTurnsLeft(UnitSkills.SpecialSlot, 3));

            soldier.AddComponent<UnitPerks>().Configure(new[]
            {
                new SkillModifier(PerkType.SkillPower, 10, SkillKind.Shield),
                new SkillModifier(PerkType.SkillCooldown, 1, SkillKind.Shield),
                new SkillModifier(PerkType.SkillRange, 4, SkillKind.Shield),
                new SkillModifier(PerkType.SkillUses, 1, SkillKind.Heal)
            }, null, string.Empty);
            Assert.AreEqual(35, skills.GetPower(UnitSkills.SpecialSlot));
            Assert.AreEqual(2, skills.GetCooldown(UnitSkills.SpecialSlot));
            Assert.AreEqual(10f, skills.GetRange(UnitSkills.SpecialSlot));
            Assert.AreEqual(3, skills.GetUsesPerMission(UnitSkills.ClassSlot));
            Assert.AreEqual(3, skills.UsesLeft);
            Assert.IsTrue(skills.IsReady(UnitSkills.SpecialSlot, 5), "Repos réduit à 2 tours : de nouveau prête au tour 5.");
        }

        [Test]
        public void Perks_ChangeAmmoMovementArmorReactionAndRegeneration()
        {
            WeaponData rifle = Track(ScriptableObject.CreateInstance<WeaponData>());
            rifle.Configure("Fusil", 2, 4, 20f);
            rifle.ConfigureTraits(4, 10, false, 0, 0, 6f);
            ArmorData vest = Track(ScriptableObject.CreateInstance<ArmorData>());
            vest.Configure("Gilet", 1, string.Empty);

            GameObject soldier = Track(new GameObject("Soldier"));
            Unit unit = soldier.AddComponent<Unit>();
            soldier.AddComponent<Combatant>().Configure(rifle, 70);
            UnitAmmo ammo = soldier.AddComponent<UnitAmmo>();
            UnitMovement movement = soldier.AddComponent<UnitMovement>();
            UnitArmor armor = soldier.AddComponent<UnitArmor>();
            Assert.AreEqual(4, ammo.Max);
            Assert.AreEqual(7, movement.MovementRange);
            Assert.AreEqual(0, armor.Max);
            Assert.AreEqual(15, PassiveRules.GetReactionPenalty(unit, 15));

            soldier.AddComponent<UnitPerks>().Configure(new[]
            {
                new SkillModifier(PerkType.Ammo, 1), new SkillModifier(PerkType.Mobility, 1), new SkillModifier(PerkType.Armor, 1),
                new SkillModifier(PerkType.ReactionAim, 10), new SkillModifier(PerkType.Regeneration, 1)
            }, new[] { "Chargeur" }, string.Empty);
            Assert.AreEqual(5, ammo.Max);
            Assert.AreEqual(8, movement.MovementRange);
            Assert.AreEqual(0, armor.Max, "Sans armure, le point d'armure ne compte pas.");
            armor.Configure(vest);
            Assert.AreEqual(2, armor.Max);
            Assert.AreEqual(5, PassiveRules.GetReactionPenalty(unit, 15));
            Assert.AreEqual(1, PassiveRules.GetRegeneration(unit));
        }

        [Test]
        public void UnitBuffs_SameEffectIsReplaced_OthersAddUp()
        {
            GameObject soldier = Track(new GameObject("Soldier"));
            Unit unit = soldier.AddComponent<Unit>();
            Assert.AreEqual(0, UnitBuffs.GetTotal(unit, BuffType.Defense), "Sans composant : aucun effet.");

            UnitBuffs buffs = UnitBuffs.GetOrAdd(unit);
            Assert.AreSame(buffs, UnitBuffs.GetOrAdd(unit));
            buffs.Apply(BuffType.Defense, 25, 0, 1, "Bouclier personnel");
            Assert.AreEqual(25, buffs.GetTotal(BuffType.Defense));
            buffs.Apply(BuffType.Defense, 35, 0, 1, "Bouclier personnel");
            Assert.AreEqual(35, buffs.GetTotal(BuffType.Defense), "Le même effet ne se cumule pas.");
            buffs.Apply(BuffType.Defense, 20, 0, 1, "Kel'no'reem");
            buffs.Apply(BuffType.Marked, 15, 15, 2, "Analyse tactique");
            Assert.AreEqual(55, buffs.GetTotal(BuffType.Defense));
            Assert.AreEqual(15, buffs.GetSecondaryTotal(BuffType.Marked));
            Assert.AreEqual(0, buffs.GetTotal(BuffType.Aim));

            var active = new List<ActiveBuff>();
            buffs.GetActive(active);
            Assert.AreEqual(3, active.Count);
            Assert.AreEqual(buffs.CurrentTurn + 1, active[0].ExpiresAtTurn, "Effet d'un tour : fin au début du tour suivant.");

            var shield = new ActiveBuff(BuffType.Defense, 25, 0, 4, "Bouclier personnel");
            Assert.IsTrue(shield.IsActiveAt(3));
            Assert.IsFalse(shield.IsActiveAt(4));
            Assert.AreEqual("Bouclier personnel : +25 en défense", UnitDetailsFormatter.FormatBuff(shield));
            Assert.AreEqual("Analyse tactique : les tirs contre lui ont +15 pour toucher et +15 % de critique",
                UnitDetailsFormatter.FormatBuff(new ActiveBuff(BuffType.Marked, 15, 15, 4, "Analyse tactique")));
        }

        [Test]
        public void AreaAndHitChance_IncludeTheNewSkills()
        {
            Assert.IsTrue(SkillRules.IsWithinArea(new GridPosition(5, 5), new GridPosition(7, 7), 2f));
            Assert.IsFalse(SkillRules.IsWithinArea(new GridPosition(5, 5), new GridPosition(8, 5), 2f));
            Assert.IsTrue(SkillRules.IsWithinArea(new GridPosition(5, 5), new GridPosition(5, 5), 0f));
            Assert.IsFalse(SkillRules.IsWithinArea(new GridPosition(5, 5), new GridPosition(5, 6), 0f));

            var modifiers = new List<HitModifier>();
            int chance = HitChanceCalculator.Calculate(70, CoverLevel.None, 0f, modifiers,
                extraModifiers: new[] { new HitModifier("Tir ajusté", 15), new HitModifier("Défense", -10), new HitModifier("Rien", 0) });
            Assert.AreEqual(75, chance);
            Assert.IsTrue(modifiers.Exists(m => m.Label == "Tir ajusté" && m.Value == 15));
            Assert.IsTrue(modifiers.Exists(m => m.Label == "Défense" && m.Value == -10));
            Assert.IsFalse(modifiers.Exists(m => m.Label == "Rien"), "Un effet nul n'est pas affiché.");
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        [Test]
        public void Texts_DescribeModifiersButtonsAndNodes()
        {
            Assert.AreEqual("+5 % de précision", SkillTreeText.FormatModifier(new SkillModifier(PerkType.Aim, 5)));
            Assert.AreEqual("+2 cases de déplacement", SkillTreeText.FormatModifier(new SkillModifier(PerkType.Mobility, 2)));
            Assert.AreEqual("Tir ajusté : repos −1 tour",
                SkillTreeText.FormatModifier(new SkillModifier(PerkType.SkillCooldown, 1, SkillKind.AimedShot)));
            Assert.AreEqual("+10 % de précision, +1 PV, Soins : +1 de puissance", SkillTreeText.FormatSummary(new[]
            {
                new SkillModifier(PerkType.Aim, 5), new SkillModifier(PerkType.Health, 1), new SkillModifier(PerkType.Aim, 5),
                new SkillModifier(PerkType.SkillPower, 1, SkillKind.Heal)
            }));
            Assert.AreEqual(string.Empty, SkillTreeText.FormatSummary(null));

            Assert.AreEqual("BOUCLIER PERSONNEL\n<size=16>(8)</size>", SkillHud.FormatButtonLabel("Bouclier personnel", -1, 0, "8"));
            Assert.AreEqual("8", SkillHud.GetSlotKey(UnitSkills.SpecialSlot));
            Assert.AreEqual("TIR AJUSTÉ", TargetingHud.FormatAimTitle(AimPurpose.AimedShot));
            Assert.AreEqual("ANALYSE TACTIQUE", TargetingHud.FormatAimTitle(AimPurpose.Mark));
            Assert.IsFalse(TargetIconsHud.ShowsHitChance(AimPurpose.Mark));
            Assert.IsTrue(TargetIconsHud.ShowsHitChance(AimPurpose.AimedShot));

            Assert.AreEqual("+25 DÉFENSE", FloatingTextView.FormatSkillEffect(CreateSkill(SkillKind.Shield, 1, 3, 0, 25), 25));
            Assert.AreEqual("ANALYSÉ", FloatingTextView.FormatSkillEffect(CreateSkill(SkillKind.Mark, 1, 3, 0, 15), 15));
            Assert.AreEqual("+1 PA", FloatingTextView.FormatSkillEffect(CreateSkill(SkillKind.SecondWind, 0, 0, 1, 1), 1));

            Assert.AreEqual("À CHOISIR", SoldierSheetHud.FormatState(SkillNodeState.Available));
            string label = SoldierSheetHud.FormatNodeLabel(tree[4], SkillNodeState.Acquired);
            StringAssert.Contains("<b>Spé A</b>", label);
            StringAssert.Contains("(8)", label);
            StringAssert.Contains("ACQUISE", label);
            string details = SoldierSheetHud.FormatNodeDetails(tree[0], SkillNodeState.Available, "Soldat de 1re classe");
            StringAssert.Contains("R1 A", details);
            StringAssert.Contains("Effet A.", details);
            StringAssert.Contains("Choix définitif.", details);
        }
    }
}
