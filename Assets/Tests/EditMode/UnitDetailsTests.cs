using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Fenêtre de détail du personnage (F1) et sélection des gardes (GameDesign, « Fenêtre de détail »).</summary>
    public sealed class UnitDetailsTests
    {
        private GameObject soldierObject;
        private GameObject enemyObject;
        private Unit soldier;
        private Unit enemy;
        private WeaponData weapon;
        private SoldierClassData classData;
        private PassiveData passive;

        [SetUp]
        public void SetUp()
        {
            weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.Configure("Lance", 3, 5, 12f);
            weapon.ConfigureTraits(4, 10, false, -10, 0, 0f);
            classData = ScriptableObject.CreateInstance<SoldierClassData>();
            passive = ScriptableObject.CreateInstance<PassiveData>();

            soldierObject = new GameObject("Soldier");
            soldier = soldierObject.AddComponent<Unit>();
            soldierObject.AddComponent<Health>();
            soldierObject.AddComponent<Combatant>().Configure(weapon, 70);

            enemyObject = new GameObject("Enemy");
            enemy = enemyObject.AddComponent<Unit>();
            enemy.Configure("Garde A", Color.red, null, UnitTeam.Enemy);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(soldierObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(weapon);
            Object.DestroyImmediate(classData);
            Object.DestroyImmediate(passive);
        }

        [Test]
        public void Window_ShowsAimTargetFirst_ThenSelectedGuard_ThenSoldier_OnlyDuringPlayerTurns()
        {
            Assert.AreSame(enemy, UnitDetailsHud.ChooseUnitToShow(enemy, null, soldier), "En visée : la cible.");
            Assert.AreSame(enemy, UnitDetailsHud.ChooseUnitToShow(null, enemy, soldier), "Sinon le garde sélectionné.");
            Assert.AreSame(soldier, UnitDetailsHud.ChooseUnitToShow(null, null, soldier));

            Assert.IsTrue(UnitDetailsHud.CanOpenDuring(TurnPhase.Player));
            Assert.IsTrue(UnitDetailsHud.CanOpenDuring(TurnPhase.Deployment));
            Assert.IsFalse(UnitDetailsHud.CanOpenDuring(TurnPhase.Enemy));
            Assert.IsFalse(UnitDetailsHud.CanOpenDuring(TurnPhase.MissionOver));
        }

        [Test]
        public void Sheet_ReadsSoldier_WithFinalAimAndAimBonusSources()
        {
            passive.Configure("Discipline", PassiveKind.Discipline, 0f, "Aucun malus en tir de réaction.");
            classData.Configure("Soldat", 7, weapon);
            classData.SetPassive(passive);
            soldierObject.AddComponent<UnitClass>().Configure(classData);
            soldierObject.AddComponent<UnitSuppression>().Apply(20);

            var sheet = new UnitDetailsSheet();
            sheet.Read(soldier, 1, 15, 20f);

            Assert.AreEqual("Soldat", sheet.ClassName);
            Assert.IsTrue(sheet.IsSuppressed);
            // 70 − 10 (arme) − 20 (suppression) ; la Discipline ne compte qu'en tir de réaction.
            Assert.AreEqual(40, sheet.FinalAim);
            Assert.AreEqual("\u221210 (Lance), +15 en tir de réaction (Discipline), \u221220 (sous suppression)",
                UnitDetailsFormatter.FormatAimBonuses(sheet));

            string left = UnitDetailsFormatter.FormatLeftColumn(sheet);
            StringAssert.Contains("Visée : 40", left);
            StringAssert.Contains("Vue : 20 cases", left);
            string right = UnitDetailsFormatter.FormatRightColumn(sheet);
            StringAssert.Contains("<b>Lance</b> : dégâts 3 à 5, portée 12 cases", right);
            StringAssert.Contains("Sous suppression : \u221220 en visée, ne peut pas se déplacer", right);
            StringAssert.Contains("COMPÉTENCE</b></color>\naucune", right);
        }

        [Test]
        public void Sheet_AtNight_ShowsTheShorterVision()
        {
            // Étape 40c : la nuit, la vue de l'escouade passe de 20 à 14 cases ; la fiche le signale.
            var sheet = new UnitDetailsSheet();
            sheet.Read(soldier, 1, 15, 14f, night: true);
            Assert.IsTrue(sheet.VisionReducedByNight);
            StringAssert.Contains("Vue : 14 cases (nuit)", UnitDetailsFormatter.FormatLeftColumn(sheet));
            StringAssert.Contains("portée 12 cases\n", UnitDetailsFormatter.FormatRightColumn(sheet), "portée plus courte que la vue : inchangée");

            sheet.Read(soldier, 1, 15, 20f);
            Assert.IsFalse(sheet.VisionReducedByNight, "de jour : plus de mention de la nuit");
            StringAssert.DoesNotContain("(nuit)", UnitDetailsFormatter.FormatLeftColumn(sheet));

            // Une arme qui porte plus loin que la vue de nuit : on ne tire pas au-delà de ce qu'on voit.
            weapon.Configure("Fusil", 2, 4, 20f);
            sheet.Read(soldier, 1, 15, 14f, night: true);
            StringAssert.Contains("portée 20 cases (14 cases la nuit)", UnitDetailsFormatter.FormatRightColumn(sheet));
            sheet.Read(soldier, 1, 15, 20f);
            StringAssert.Contains("portée 20 cases\n", UnitDetailsFormatter.FormatRightColumn(sheet), "de jour : rien de plus");
        }

        [Test]
        public void Sheet_Guard_HasNoSkillOrPassiveSection()
        {
            var sheet = new UnitDetailsSheet();
            sheet.Read(enemy, 1, 15, 20f);

            Assert.IsTrue(sheet.IsEnemy);
            Assert.AreEqual("GARDE A — ENNEMI", UnitDetailsFormatter.FormatTitle(sheet.UnitName, sheet.ClassName, sheet.IsEnemy));
            string right = UnitDetailsFormatter.FormatRightColumn(sheet);
            StringAssert.DoesNotContain("COMPÉTENCE", right);
            StringAssert.DoesNotContain("PASSIF", right);
            StringAssert.Contains("EFFETS EN COURS</b></color>\naucun", right);
            Assert.AreEqual("aucun", UnitDetailsFormatter.FormatAimBonuses(sheet));
        }

        [Test]
        public void Texts_SignsCellsAndSkillState()
        {
            Assert.AreEqual("+10", UnitDetailsFormatter.FormatSigned(10));
            Assert.AreEqual("\u22125", UnitDetailsFormatter.FormatSigned(-5));
            Assert.AreEqual("1 case", UnitDetailsFormatter.FormatCells(1f));
            Assert.AreEqual("2,5 cases", UnitDetailsFormatter.FormatCells(2.5f));

            var skill = ScriptableObject.CreateInstance<SkillData>();
            try
            {
                skill.Configure("Soins", SkillKind.Heal, 1, 2, 2, 3, 1.5f, "Soigne un allié.");
                Assert.AreEqual("prête · utilisations : 2 / 2", UnitDetailsFormatter.FormatSkillState(skill, 0, 2));
                Assert.AreEqual("repos : 1 tour · utilisations : 1 / 2", UnitDetailsFormatter.FormatSkillState(skill, 1, 1));
                Assert.AreEqual("épuisée · utilisations : 0 / 2", UnitDetailsFormatter.FormatSkillState(skill, 0, 0));
            }
            finally
            {
                Object.DestroyImmediate(skill);
            }
        }

        [Test]
        public void GuardSelection_OnlyVisibleEnemies_AndWindowKeepsOnlyTabF1Escape()
        {
            Assert.IsFalse(EnemyInspectionController.CanInspect(soldier), "Un soldat ne se consulte pas comme un garde.");
            Assert.IsFalse(EnemyInspectionController.CanInspect(enemy), "Un garde hors de la grille n'est pas en jeu.");
            Assert.IsFalse(EnemyInspectionController.CanInspect(null));

            string[] allowed = { "NextUnit", "UnitDetails", "CloseDetails" };
            Assert.IsTrue(InputActionLock.IsAllowed("NextUnit", allowed));
            Assert.IsFalse(InputActionLock.IsAllowed("EndTurn", allowed));
            Assert.IsFalse(InputActionLock.IsAllowed("Move", null));
        }
    }
}
