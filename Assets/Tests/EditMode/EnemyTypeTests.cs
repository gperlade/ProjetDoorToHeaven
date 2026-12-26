using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests des types d'ennemis (étape 38) : caractéristiques appliquées, aura de l'officier, bouclier personnel,
    /// zat'nik'tel (assommer puis neutraliser), corps à corps, choix de l'intelligence artificielle,
    /// armes récupérées après une victoire et textes affichés.
    /// </summary>
    public sealed class EnemyTypeTests
    {
        private sealed class QueuedRandomSource : IRandomSource
        {
            private readonly Queue<int> values;

            public QueuedRandomSource(params int[] queuedValues)
            {
                values = new Queue<int>(queuedValues);
            }

            public int Range(int minInclusive, int maxExclusive)
            {
                int value = values.Dequeue();
                Assert.That(value, Is.GreaterThanOrEqualTo(minInclusive).And.LessThan(maxExclusive),
                    "Valeur de test hors de l'intervalle demandé.");
                return value;
            }
        }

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

        private WeaponData Weapon(string weaponName, int min, int max)
        {
            var weapon = Track(ScriptableObject.CreateInstance<WeaponData>());
            weapon.Configure(weaponName, min, max, 15f);
            return weapon;
        }

        private ArmorData Armor(int points)
        {
            var armor = Track(ScriptableObject.CreateInstance<ArmorData>());
            armor.Configure("Armure", points, string.Empty);
            return armor;
        }

        private Unit Character(string unitName, UnitTeam team)
        {
            var go = Track(new GameObject(unitName));
            var unit = go.AddComponent<Unit>();
            unit.Configure(unitName, Color.white, null, team);
            go.AddComponent<Health>();
            go.AddComponent<UnitArmor>();
            go.AddComponent<UnitActionPoints>();
            return unit;
        }

        // ------------------------------------------------------------------
        // Type d'ennemi
        // ------------------------------------------------------------------

        [Test]
        public void EnemyType_AppliesItsStatsToTheCharacter()
        {
            WeaponData staff = Weapon("Lance d'officier", 2, 3);
            ArmorData armor = Armor(2);
            var type = Track(ScriptableObject.CreateInstance<EnemyTypeData>());
            type.ConfigureIdentity("officier", "Officier jaffa", string.Empty, Color.yellow, 1.05f);
            type.ConfigureStats(7, 60, staff, armor, false, 6);
            type.ConfigureTraits(true, false, 10, 6, 4, staff);

            Unit enemy = Character("Officier jaffa A", UnitTeam.Enemy);
            Combatant combatant = enemy.gameObject.AddComponent<Combatant>();
            UnitMovement movement = enemy.gameObject.AddComponent<UnitMovement>();
            UnitEnergyShield shield = enemy.gameObject.AddComponent<UnitEnergyShield>();
            UnitGrenades grenades = enemy.gameObject.AddComponent<UnitGrenades>();
            enemy.gameObject.AddComponent<UnitEnemyType>().Configure(type);

            Assert.AreEqual(7, enemy.GetComponent<Health>().Max);
            Assert.AreEqual(7, enemy.GetComponent<Health>().Current, "Il commence avec tous ses points de vie.");
            Assert.AreEqual(staff, combatant.Weapon);
            Assert.AreEqual(60, combatant.Aim);
            Assert.AreEqual(armor, enemy.GetComponent<UnitArmor>().Data);
            Assert.AreEqual(6, movement.MovementRange);
            Assert.AreEqual(4, shield.Max);
            Assert.AreEqual(0, grenades.Remaining, "Sans grenade.");
            Assert.AreSame(type, UnitEnemyType.GetData(enemy));
            Assert.IsNull(UnitEnemyType.GetData(Character("Alpha", UnitTeam.Player)), "Un soldat n'a pas de type.");
        }

        [Test]
        public void EnemyType_OwnModel_ReplacesTheGuardModel()
        {
            var type = Track(ScriptableObject.CreateInstance<EnemyTypeData>());
            Assert.IsFalse(type.HasOwnModel, "Sans modèle : celui du garde, teinté.");
            type.SetModel(Track(new GameObject("JaffaWarrior")));
            Assert.IsTrue(type.HasOwnModel);
            type.SetModel(null);
            Assert.IsFalse(type.HasOwnModel);
        }

        [Test]
        public void EnemyType_MeleeOnly_AndTraitsText()
        {
            var unas = Track(ScriptableObject.CreateInstance<EnemyTypeData>());
            unas.ConfigureIdentity("unas", "Unas", string.Empty, Color.white, 1.2f);
            unas.ConfigureStats(10, 50, null, null, false, 9);
            unas.ConfigureMelee("Griffes", 3, 4);
            unas.ConfigureTraits(false, false, 0, 6, 0, null);

            Assert.IsTrue(unas.IsMeleeOnly);
            Assert.IsTrue(unas.HasMelee);
            Assert.AreEqual("Corps à corps : Griffes, 3 à 4 dégâts (pas d'arme à distance)\nAvance à découvert",
                UnitEnemyType.FormatTraits(unas));

            var goauld = Track(ScriptableObject.CreateInstance<EnemyTypeData>());
            goauld.ConfigureStats(6, 65, Weapon("Zat'nik'tel", 1, 1), null, false, 7);
            goauld.ConfigureTraits(true, true, 10, 6, 8, null);
            Assert.IsFalse(goauld.IsMeleeOnly);
            Assert.AreEqual("Commandement : +10 en visée aux autres ennemis à 6 cases ou moins ; sa chute peut secouer les siens\n"
                + "Bouclier personnel : arrête 8 dégâts de tirs et d'explosions (pas les coups au contact)\n"
                + "Insensible au zat'nik'tel et à la peur", UnitEnemyType.FormatTraits(goauld));
            Assert.AreEqual(string.Empty, UnitEnemyType.FormatTraits(null));
        }

        [Test]
        public void OfficerAura_RadiusCountsDiagonals_AndNothingForSoldiers()
        {
            var center = new GridPosition(5, 5);
            Assert.IsTrue(UnitEnemyType.IsWithinRadius(center, new GridPosition(11, 11), 6), "6 cases en diagonale.");
            Assert.IsFalse(UnitEnemyType.IsWithinRadius(center, new GridPosition(12, 5), 6));
            Assert.IsFalse(UnitEnemyType.IsWithinRadius(center, new GridPosition(5, -2), 6));

            Assert.AreEqual(0, UnitEnemyType.GetAuraAimBonus(null, out string label));
            Assert.IsNull(label);
            Assert.AreEqual(0, UnitEnemyType.GetAuraAimBonus(Character("Alpha", UnitTeam.Player), out _));
        }

        // ------------------------------------------------------------------
        // Bouclier personnel
        // ------------------------------------------------------------------

        [Test]
        public void EnergyShield_AbsorbsShotsFirst_ThenArmor_ButNotMelee()
        {
            Unit goauld = Character("Goa'uld E", UnitTeam.Enemy);
            goauld.GetComponent<UnitArmor>().Configure(Armor(1));
            UnitEnergyShield shield = goauld.gameObject.AddComponent<UnitEnergyShield>();
            shield.Configure(8);
            Health health = goauld.GetComponent<Health>();
            int startHealth = health.Current;

            ArmorHit first = DamageRules.ApplyDamage(goauld, 5, false, false);
            Assert.AreEqual(5, first.ShieldAbsorbed);
            Assert.AreEqual(0, first.HealthDamage);
            Assert.AreEqual(3, shield.Current);
            Assert.AreEqual(startHealth, health.Current);
            Assert.IsTrue(UnitEnergyShield.IsUp(goauld));

            // 6 dégâts : 3 pour le bouclier (qui tombe), 3 pour l'armure (1 point = 3 dégâts classiques).
            ArmorHit second = DamageRules.ApplyDamage(goauld, 6, false, false);
            Assert.AreEqual(3, second.ShieldAbsorbed);
            Assert.AreEqual(3, second.Absorbed);
            Assert.AreEqual(0, second.HealthDamage);
            Assert.IsFalse(UnitEnergyShield.IsUp(goauld));

            shield.Configure(8);
            ArmorHit melee = DamageRules.ApplyDamage(goauld, 2, false, false, null, true);
            Assert.AreEqual(0, melee.ShieldAbsorbed, "Un coup au contact passe sous le bouclier.");
            Assert.AreEqual(8, shield.Current);
            Assert.AreEqual(startHealth - 2, health.Current, "L'armure, détruite par le tir précédent, n'arrête plus rien.");
        }

        // ------------------------------------------------------------------
        // Zat'nik'tel
        // ------------------------------------------------------------------

        [Test]
        public void StunRules_FirstHitStuns_SecondNeutralizes()
        {
            Assert.AreEqual(StunOutcome.Stunned, StunRules.Resolve(true, true, false, false, false));
            Assert.AreEqual(StunOutcome.Neutralized, StunRules.Resolve(true, true, false, true, false));
            Assert.AreEqual(StunOutcome.Immune, StunRules.Resolve(true, true, false, false, true));
            Assert.AreEqual(StunOutcome.None, StunRules.Resolve(true, false, false, false, false), "Raté.");
            Assert.AreEqual(StunOutcome.None, StunRules.Resolve(true, true, true, false, false), "Bouclier actif.");
            Assert.AreEqual(StunOutcome.None, StunRules.Resolve(false, true, false, true, false), "Arme ordinaire.");
            Assert.AreEqual("ASSOMMÉ", StunRules.FormatOutcome(StunOutcome.Stunned));
            Assert.AreEqual("NEUTRALISÉ", StunRules.FormatOutcome(StunOutcome.Neutralized));
            Assert.AreEqual("INSENSIBLE", StunRules.FormatOutcome(StunOutcome.Immune));
            Assert.AreEqual(string.Empty, StunRules.FormatOutcome(StunOutcome.None));
        }

        [Test]
        public void StunState_LosesNextOwnPhase_ThenWakesUp()
        {
            var state = new StunState();
            Assert.AreEqual(StunPhaseEffect.None, state.OnPhaseStarted(true), "Pas assommé : rien.");

            state.Stun();
            Assert.IsTrue(state.IsStunned);
            Assert.IsFalse(state.IsSkippingPhase);
            Assert.AreEqual(StunPhaseEffect.None, state.OnPhaseStarted(false), "Phase adverse avant son tour : il attend.");
            Assert.AreEqual(StunPhaseEffect.LoseTurn, state.OnPhaseStarted(true));
            Assert.IsTrue(state.IsSkippingPhase);
            state.Stun();
            Assert.IsTrue(state.IsSkippingPhase, "Déjà en train de perdre son tour : pas de tour perdu en plus.");
            Assert.AreEqual(StunPhaseEffect.WakeUp, state.OnPhaseStarted(false));
            Assert.IsFalse(state.IsStunned);
            Assert.AreEqual(StunPhaseEffect.None, state.OnPhaseStarted(true), "Réveillé : il joue normalement.");

            state.Stun();
            Assert.IsTrue(state.Clear());
            Assert.IsFalse(state.IsStunned);
            Assert.IsFalse(state.Clear());
        }

        [Test]
        public void UnitStun_SuperSoldierIsImmune_AndOutOfPlayCannotBeStunned()
        {
            var kull = Track(ScriptableObject.CreateInstance<EnemyTypeData>());
            kull.ConfigureTraits(false, true, 0, 6, 0, null);
            Unit enemy = Character("Super-soldat F", UnitTeam.Enemy);
            enemy.gameObject.AddComponent<UnitEnemyType>().Configure(kull);
            UnitStun stun = enemy.gameObject.AddComponent<UnitStun>();

            Assert.IsTrue(UnitStun.IsImmune(enemy));
            Assert.IsFalse(stun.TryStun());
            Assert.IsFalse(UnitStun.IsStunned(enemy));

            Unit soldier = Character("Bravo", UnitTeam.Player);
            UnitStun soldierStun = soldier.gameObject.AddComponent<UnitStun>();
            Assert.IsFalse(UnitStun.IsImmune(soldier));
            Assert.IsFalse(soldierStun.TryStun(), "Hors de la grille (hors jeu) : rien.");
        }

        // ------------------------------------------------------------------
        // Corps à corps
        // ------------------------------------------------------------------

        [Test]
        public void MeleeRules_AdjacentCells_AndAttacks()
        {
            var center = new GridPosition(3, 3);
            Assert.IsTrue(MeleeRules.IsAdjacent(center, new GridPosition(4, 4)), "Diagonale.");
            Assert.IsTrue(MeleeRules.IsAdjacent(center, new GridPosition(3, 2)));
            Assert.IsFalse(MeleeRules.IsAdjacent(center, center), "Même case.");
            Assert.IsFalse(MeleeRules.IsAdjacent(center, new GridPosition(5, 3)));
            Assert.IsTrue(MeleeRules.CanReach(null, center, new GridPosition(2, 2)), "Sans grille : seule la distance compte.");

            MeleeAttack butt = MeleeRules.FromWeapon(Weapon("Fusil", 2, 4));
            Assert.AreEqual(MeleeRules.DefaultName, butt.Name);
            Assert.AreEqual(1, butt.MinDamage);
            Assert.AreEqual(2, butt.MaxDamage);

            WeaponData staff = Weapon("Lance Jaffa", 4, 6);
            staff.ConfigureMelee("Coup de lance", 3, 4);
            MeleeAttack lance = MeleeRules.FromWeapon(staff);
            Assert.AreEqual("Coup de lance", lance.Name);
            Assert.AreEqual(3.5f, lance.AverageDamage, 0.001f);

            Assert.AreEqual(4, MeleeRules.RollDamage(lance, new QueuedRandomSource(4)));
            Assert.AreEqual(3, MeleeRules.RollDamage(lance, null), "Sans hasard : le minimum.");

            Assert.AreEqual(1, MeleeRules.ChooseTarget(new[] { 6, 3, 3 }), "Le plus facile à abattre ; à égalité, le premier.");
            Assert.AreEqual(-1, MeleeRules.ChooseTarget(new int[0]));
        }

        [Test]
        public void MeleeAttack_TypeAttackFirst_ThenWeapon()
        {
            var jaffaType = Track(ScriptableObject.CreateInstance<EnemyTypeData>());
            jaffaType.ConfigureStats(5, 55, Weapon("Lance Jaffa", 1, 2), null, false, 7);
            jaffaType.ConfigureMelee("Coup de lance", 2, 3);
            Unit jaffa = Character("Guerrier jaffa B", UnitTeam.Enemy);
            jaffa.gameObject.AddComponent<Combatant>();
            jaffa.gameObject.AddComponent<UnitEnemyType>().Configure(jaffaType);
            Assert.AreEqual(2, MeleeRules.GetAttack(jaffa).MinDamage);

            Unit soldier = Character("Alpha", UnitTeam.Player);
            soldier.gameObject.AddComponent<Combatant>().Configure(Weapon("Fusil d'assaut", 3, 5), 70);
            Assert.AreEqual(MeleeRules.DefaultName, MeleeRules.GetAttack(soldier).Name);
        }

        [Test]
        public void MeleeStrike_IgnoresShield_ArmorStillCounts()
        {
            var controllerObject = Track(new GameObject("Melee"));
            MeleeController melee = controllerObject.AddComponent<MeleeController>();
            melee.SetRandomSource(new QueuedRandomSource(2));

            Unit soldier = Character("Alpha", UnitTeam.Player);
            soldier.gameObject.AddComponent<Combatant>().Configure(Weapon("Fusil", 2, 4), 70);
            Unit goauld = Character("Goa'uld E", UnitTeam.Enemy);
            goauld.gameObject.AddComponent<UnitEnergyShield>().Configure(8);
            goauld.GetComponent<UnitArmor>().Configure(Armor(1));
            int struck = 0;
            melee.Struck += (_, _, _) => struck++;

            ShotResult result = melee.Strike(soldier, goauld);
            Assert.IsTrue(result.IsHit);
            Assert.IsTrue(result.IsMelee);
            Assert.AreEqual(2, result.Damage);
            Assert.AreEqual(0, result.ShieldAbsorbed, "Le bouclier n'arrête pas les coups.");
            Assert.AreEqual(2, result.ArmorAbsorbed, "L'armure, si.");
            Assert.AreEqual(8, goauld.GetComponent<UnitEnergyShield>().Current);
            Assert.AreEqual(1, struck);
        }

        // ------------------------------------------------------------------
        // Intelligence artificielle
        // ------------------------------------------------------------------

        [Test]
        public void Ai_PrefersMeleeWhenAsGoodAsTheShot()
        {
            Assert.IsTrue(EnemyDecisionMaker.PreferMelee(2.5f, 60, 1.5f), "2,5 au contact contre 0,9 en moyenne au tir.");
            Assert.IsFalse(EnemyDecisionMaker.PreferMelee(1.5f, 90, 5f));
            Assert.IsFalse(EnemyDecisionMaker.PreferMelee(0f, 0, 0f), "Sans attaque au contact : jamais.");
        }

        [Test]
        public void Ai_MeleeApproach_CheapestCellNextToASoldier()
        {
            var costs = new[] { 1, 2, 1, 0, 3 };
            var adjacent = new[] { false, true, true, true, true };
            Assert.AreEqual(2, EnemyDecisionMaker.ChooseMeleeApproach(costs, adjacent, 2));
            Assert.AreEqual(0, EnemyDecisionMaker.ChooseMeleeApproach(new[] { 2 }, new[] { true }, 2), "2 points : il peut y aller.");
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseMeleeApproach(new[] { 2 }, new[] { true }, 1), "Trop loin pour ses points.");
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseMeleeApproach(new[] { 1 }, new[] { false }, 2));
        }

        [Test]
        public void Ai_ZatFinishesAStunnedSoldierFirst()
        {
            var options = new List<TargetOption>
            {
                new TargetOption(80, 5),
                new TargetOption(40, 6, 1, true),
                new TargetOption(90, 2)
            };
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseTarget(options), "Un soldat assommé est neutralisé par le second tir.");
            options.RemoveAt(1);
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseTarget(options), "Sinon, la meilleure chance de toucher.");
        }

        // ------------------------------------------------------------------
        // Armes récupérées
        // ------------------------------------------------------------------

        private static CampaignState NewState()
        {
            return CampaignRules.CreateNew(1000000, 2027, 1, 1, new List<(string, string)> { ("Ren Nakamura", "Class_Soldat") });
        }

        private static MissionReport Report(bool victory)
        {
            var report = new MissionReport { victory = victory, turns = 5 };
            report.sentSoldierIds.Add(1);
            report.AddRecovered("Weapon_JaffaStaff", "Lance Jaffa");
            report.AddRecovered("Weapon_Zat", "Zat'nik'tel");
            report.AddRecovered("Weapon_JaffaStaff", "Lance Jaffa");
            return report;
        }

        [Test]
        public void RecoveredWeapons_GoToTheArmory_OnVictoryOnly()
        {
            CampaignState state = NewState();
            int staffBefore = CampaignArmory.GetStock(state, "Weapon_JaffaStaff");
            MissionReport victory = Report(true);
            Assert.AreEqual(2, victory.recoveredItems.Count, "Les lances sont regroupées.");
            Assert.AreEqual("Armes récupérées : 2 × Lance Jaffa, 1 × Zat'nik'tel (armurerie)", MissionReportText.FormatRecovered(victory));

            CampaignRules.ApplyMissionResult(state, victory, 1);
            Assert.AreEqual(staffBefore + 2, CampaignArmory.GetStock(state, "Weapon_JaffaStaff"));
            Assert.AreEqual(1, CampaignArmory.GetStock(state, "Weapon_Zat"));

            CampaignState lost = NewState();
            MissionReport defeat = Report(false);
            CampaignRules.ApplyMissionResult(lost, defeat, 1);
            Assert.AreEqual(0, CampaignArmory.GetStock(lost, "Weapon_Zat"), "Défaite : rien n'est rapporté.");
            Assert.AreEqual(string.Empty, MissionReportText.FormatRecovered(defeat));
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        [Test]
        public void Texts_FloatingStunShieldAndMeleeAnnouncement()
        {
            Assert.AreEqual("ASSOMMÉ \u22121", FloatingTextView.FormatShotText(new ShotResult(true, 1, 10, false, 0, 0, StunOutcome.Stunned)));
            Assert.AreEqual("NEUTRALISÉ", FloatingTextView.FormatShotText(new ShotResult(true, 5, 10, false, 0, 0, StunOutcome.Neutralized)));
            Assert.AreEqual("INSENSIBLE \u22121", FloatingTextView.FormatShotText(new ShotResult(true, 1, 10, false, 0, 0, StunOutcome.Immune)));
            Assert.AreEqual("Bouclier", FloatingTextView.FormatShotText(new ShotResult(true, 4, 10, false, 0, 4)));
            Assert.AreEqual("\u22121", FloatingTextView.FormatShotText(new ShotResult(true, 4, 10, false, 0, 3)), "Le bouclier en arrête une partie.");

            Assert.AreEqual("Unas D frappe Bravo (Griffes)", EnemyActionAnnouncer.FormatMelee("Unas D", "Bravo", "Griffes"));
            Assert.AreEqual("Unas D frappe Bravo", EnemyActionAnnouncer.FormatMelee("Unas D", "Bravo", null));
        }
    }
}
