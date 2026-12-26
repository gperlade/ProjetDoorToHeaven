using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;

namespace DoorToHeaven.UI
{
    /// <summary>Une source de bonus (ou de malus) de visée, affichée sur la ligne « Bonus de visée ».</summary>
    public readonly struct AimBonusSource
    {
        public readonly string Source;
        public readonly int Value;
        /// <summary>Condition du bonus (« en tir de réaction ») ; vide : bonus permanent, compté dans la visée affichée.</summary>
        public readonly string Condition;

        public AimBonusSource(string source, int value, string condition = null)
        {
            Source = source;
            Value = value;
            Condition = condition;
        }

        public bool IsPermanent => string.IsNullOrEmpty(Condition);
    }

    /// <summary>
    /// Fiche d'un personnage pour la fenêtre de détail (F1) : toutes les valeurs affichées, lues une fois
    /// par Read. Logique séparée de l'affichage : UnitDetailsFormatter la met en texte, et les tests peuvent
    /// remplir une fiche à la main sans scène.
    /// </summary>
    public sealed class UnitDetailsSheet
    {
        public string UnitName;
        public string ClassName;
        public bool IsEnemy;

        public bool HasHealth;
        public int Health;
        public int MaxHealth;

        public bool HasArmor;
        public int Armor;
        public int MaxArmor;
        public int ArmorWear;
        public string ArmorName;

        public bool HasActionPoints;
        public int ActionPoints;
        public int MaxActionPoints;

        public bool HasAmmo;
        public int Ammo;
        public int Magazine;
        public bool InfiniteAmmo;
        /// <summary>Arme rangée (étape 82) : null pour un personnage qui n'a qu'une arme.</summary>
        public WeaponData StowedWeapon;
        /// <summary>Pièce montée sur l'arme principale (étape 100), avec ce qui reste de ses rechargements gratuits ; vide sans pièce.</summary>
        public string WeaponModule = string.Empty;
        public int StowedRounds;
        public int StowedMagazine;

        /// <summary>Grenades restantes ; -1 si le personnage n'en porte pas.</summary>
        public int Grenades = -1;
        public GrenadeData Grenade;
        /// <summary>Accessoire porté à la place d'une grenade, avec son effet (étape 120), ou chaîne vide.</summary>
        public string Gear = string.Empty;

        public bool HasAim;
        /// <summary>Visée de base, avant les bonus.</summary>
        public int BaseAim;
        public readonly List<AimBonusSource> AimBonuses = new List<AimBonusSource>();

        /// <summary>Binôme (étape 64) : partenaire et effet ; vide sans binôme dans la mission.</summary>
        public string Bond = string.Empty;

        /// <summary>Moral (étape 66) ; vide s'il n'est pas secoué.</summary>
        public string Morale = string.Empty;

        public int MovementRange;
        public float VisionRange;
        /// <summary>Vrai si la vue est réduite par la nuit (étape 40c).</summary>
        public bool VisionReducedByNight;

        public WeaponData Weapon;

        /// <summary>Vrai pour un soldat (une classe) : compétence et passif sont alors affichés, même absents (« aucune »).</summary>
        public bool HasClass;
        public SkillData Skill;
        public int SkillRestTurns;
        /// <summary>Utilisations restantes de la compétence (-1 = illimité).</summary>
        public int SkillUsesLeft = -1;
        /// <summary>Utilisations par mission de la compétence, compétences de l'arbre comprises (0 = illimité).</summary>
        public int SkillUsesMax;
        public PassiveData Passive;

        /// <summary>Compétence de la spécialisation (étape 37, touche 8), ou null.</summary>
        public SkillData SpecialSkill;
        public int SpecialSkillRestTurns;
        public int SpecialSkillUsesLeft = -1;
        public int SpecialSkillUsesMax;
        /// <summary>Pouvoir des Anciens (étape 91), ou null.</summary>
        public SkillData AncientSkill;
        public int AncientSkillRestTurns;
        public int AncientSkillUsesLeft = -1;
        public int AncientSkillUsesMax;
        /// <summary>Spécialisation choisie dans l'arbre, ou chaîne vide.</summary>
        public string Specialization = string.Empty;
        /// <summary>Noms des compétences choisies dans l'arbre, dans l'ordre.</summary>
        public readonly List<string> TreeSkills = new List<string>();
        /// <summary>Effets temporaires des compétences (Bouclier personnel, Cri de guerre, Analyse tactique…).</summary>
        public readonly List<ActiveBuff> Buffs = new List<ActiveBuff>();

        public bool IsOnOverwatch;
        public bool IsHunkered;
        public int HunkerDefenseBonus;
        public bool IsSuppressed;
        public int SuppressionAimPenalty;

        // Étape 38 : type d'ennemi, assommé, bouclier personnel.
        public string EnemyTypeName;
        public string EnemyTraits = string.Empty;
        public string EnemyDescription = string.Empty;
        /// <summary>Conseil de combat contre ce type (étape 116).</summary>
        public string EnemyAdvice = string.Empty;
        public bool IsStunned;
        public int ShieldPoints;
        public int ShieldMax;
        /// <summary>Tours de voile restants (étape 118), 0 s'il n'est pas voilé.</summary>
        public int VeilTurns;
        /// <summary>Tours pendant lesquels ce soldat va encore jouer pour l'ennemi (étape 119).</summary>
        public int NishtaTurns;

        /// <summary>Visée finale : la visée de base et les bonus permanents (pas ceux qui dépendent d'une situation).</summary>
        public int FinalAim
        {
            get
            {
                int aim = BaseAim;
                for (int i = 0; i < AimBonuses.Count; i++)
                {
                    if (AimBonuses[i].IsPermanent)
                    {
                        aim += AimBonuses[i].Value;
                    }
                }
                return aim;
            }
        }

        /// <summary>Remet la fiche à zéro (réutilisée d'une ouverture à l'autre, sans allocation).</summary>
        public void Clear()
        {
            UnitName = ClassName = ArmorName = null;
            IsEnemy = HasHealth = HasArmor = HasActionPoints = HasAmmo = InfiniteAmmo = HasAim = HasClass = false;
            Health = MaxHealth = Armor = MaxArmor = ArmorWear = ActionPoints = MaxActionPoints = Ammo = Magazine = BaseAim = MovementRange = 0;
            Grenades = -1;
            Grenade = null;
            Gear = string.Empty;
            AimBonuses.Clear();
            Bond = string.Empty;
            Morale = string.Empty;
            VisionRange = 0f;
            VisionReducedByNight = false;
            Weapon = null;
            StowedWeapon = null;
            WeaponModule = string.Empty;
            StowedRounds = StowedMagazine = 0;
            Skill = null;
            SkillRestTurns = 0;
            SkillUsesLeft = -1;
            SkillUsesMax = 0;
            Passive = null;
            SpecialSkill = null;
            SpecialSkillRestTurns = 0;
            SpecialSkillUsesLeft = -1;
            SpecialSkillUsesMax = 0;
            AncientSkill = null;
            AncientSkillRestTurns = 0;
            AncientSkillUsesLeft = -1;
            AncientSkillUsesMax = 0;
            Specialization = string.Empty;
            TreeSkills.Clear();
            Buffs.Clear();
            IsOnOverwatch = IsHunkered = IsSuppressed = false;
            HunkerDefenseBonus = SuppressionAimPenalty = 0;
            EnemyTypeName = null;
            EnemyTraits = EnemyDescription = EnemyAdvice = string.Empty;
            IsStunned = false;
            ShieldPoints = ShieldMax = VeilTurns = NishtaTurns = 0;
        }

        /// <summary>
        /// Lit la fiche d'un personnage. normalReactionPenalty : malus normal du tir de réaction (réglages de la vigilance),
        /// pour montrer ce que la Discipline fait gagner ; visionRange : distance de vue de l'escouade ; night : vue réduite par la nuit.
        /// </summary>
        public void Read(Unit unit, int currentTurn, int normalReactionPenalty, float visionRange, bool night = false)
        {
            Clear();
            if (unit == null)
            {
                return;
            }

            UnitName = UnitRank.GetRankedName(unit); // « Sgt Ren Nakamura » (étape 34)
            IsEnemy = unit.Team == UnitTeam.Enemy;
            if (unit.TryGetComponent(out UnitClass unitClass) && unitClass.Data != null)
            {
                HasClass = true;
                ClassName = unitClass.DisplayName;
                Passive = unitClass.Data.Passive;
            }

            if (unit.TryGetComponent(out Health health))
            {
                HasHealth = true;
                Health = health.Current;
                MaxHealth = health.Max;
            }
            if (unit.TryGetComponent(out UnitArmor armor) && armor.HasArmor)
            {
                HasArmor = true;
                Armor = armor.Current;
                MaxArmor = armor.Max;
                ArmorWear = armor.Wear;
                ArmorName = armor.Data != null ? armor.Data.DisplayName : null;
            }
            if (unit.TryGetComponent(out UnitActionPoints points))
            {
                HasActionPoints = true;
                ActionPoints = points.Current;
                MaxActionPoints = points.Max;
            }
            if (unit.TryGetComponent(out UnitAmmo ammo))
            {
                HasAmmo = true;
                InfiniteAmmo = ammo.IsInfinite;
                Ammo = ammo.Current;
                Magazine = ammo.Max;
            }
            if (unit.TryGetComponent(out UnitSidearm sidearm) && sidearm.Stowed != null)
            {
                StowedWeapon = sidearm.Stowed;
                StowedRounds = sidearm.StowedRounds;
                StowedMagazine = sidearm.StowedMagazine;
            }
            if (unit.TryGetComponent(out UnitWeaponModule module) && module.Data != null)
            {
                WeaponModule = module.Data.DisplayName + " : " + module.Data.FormatStats();
                if (module.Data.Effect == ModuleEffect.FreeReload)
                {
                    WeaponModule += " (reste " + System.Math.Max(0, module.Data.Value - module.Uses) + ")";
                }
            }
            if (unit.TryGetComponent(out UnitGrenades grenades))
            {
                Grenades = grenades.Remaining;
                Grenade = grenades.Data;
            }
            if (unit.TryGetComponent(out UnitMovement movement))
            {
                MovementRange = movement.MovementRange;
            }
            VisionRange = visionRange;
            VisionReducedByNight = night;

            if (unit.TryGetComponent(out Combatant combatant))
            {
                HasAim = true;
                BaseAim = combatant.BaseAim;
                Weapon = combatant.Weapon;
                int rankBonus = combatant.Aim - combatant.BaseAim;
                if (rankBonus != 0)
                {
                    string rankName = unit.TryGetComponent(out UnitRank rank) && rank.RankName.Length > 0 ? rank.RankName : "Grade";
                    AimBonuses.Add(new AimBonusSource(rankName, rankBonus));
                }
                if (Weapon != null && Weapon.AimModifier != 0)
                {
                    AimBonuses.Add(new AimBonusSource(Weapon.DisplayName, Weapon.AimModifier));
                }
                if (Weapon != null && Weapon.CloseRangeBonus != 0)
                {
                    AimBonuses.Add(new AimBonusSource(Weapon.DisplayName, Weapon.CloseRangeBonus,
                        "à " + UnitDetailsFormatter.FormatCells(Weapon.CloseRangeCells) + " ou moins"));
                }
            }

            if (PassiveRules.TryGetPassive(unit, PassiveKind.Discipline, out PassiveData discipline))
            {
                int gain = normalReactionPenalty - discipline.IntValue;
                if (gain != 0)
                {
                    AimBonuses.Add(new AimBonusSource(discipline.DisplayName, gain, "en tir de réaction"));
                }
            }

            if (unit.TryGetComponent(out UnitSkills skills))
            {
                if (skills.Skill != null)
                {
                    Skill = skills.Skill;
                    SkillRestTurns = skills.GetRestTurnsLeft(currentTurn);
                    SkillUsesLeft = skills.UsesLeft;
                    SkillUsesMax = skills.GetUsesPerMission(UnitSkills.ClassSlot);
                }
                if (skills.SpecialSkill != null)
                {
                    SpecialSkill = skills.SpecialSkill;
                    SpecialSkillRestTurns = skills.GetRestTurnsLeft(UnitSkills.SpecialSlot, currentTurn);
                    SpecialSkillUsesLeft = skills.GetUsesLeft(UnitSkills.SpecialSlot);
                    SpecialSkillUsesMax = skills.GetUsesPerMission(UnitSkills.SpecialSlot);
                }
                if (skills.AncientSkill != null)
                {
                    AncientSkill = skills.AncientSkill;
                    AncientSkillRestTurns = skills.GetRestTurnsLeft(UnitSkills.AncientSlot, currentTurn);
                    AncientSkillUsesLeft = skills.GetUsesLeft(UnitSkills.AncientSlot);
                    AncientSkillUsesMax = skills.GetUsesPerMission(UnitSkills.AncientSlot);
                }
            }
            if (unit.TryGetComponent(out UnitPerks perks))
            {
                Specialization = perks.Specialization;
                TreeSkills.AddRange(perks.SkillNames);
                Gear = perks.Gear;
                if (Gear.Length > 0)
                {
                    Grenades = -1; // l'accessoire a pris la place de la grenade
                }
            }
            if (unit.TryGetComponent(out UnitBuffs buffs))
            {
                buffs.GetActive(Buffs);
            }

            int wounds = Combat.Health.GetWoundAimPenalty(unit); // étape 113
            if (HasAim && wounds > 0)
            {
                AimBonuses.Add(new AimBonusSource(Campaign.CampaignOptionRules.RedFogLabel, -wounds));
            }

            Bond = UnitBond.Format(unit);
            Morale = UnitMorale.Format(unit);
            string fatigue = UnitFatigue.Format(unit); // étape 86
            if (fatigue.Length > 0)
            {
                Morale = string.IsNullOrEmpty(Morale) ? fatigue : Morale + "\n" + fatigue;
                int penalty = UnitFatigue.GetAimPenalty(unit, out string fatigueLabel);
                if (HasAim && penalty != 0)
                {
                    AimBonuses.Add(new AimBonusSource(fatigueLabel, -penalty));
                }
            }
            string trauma = UnitTrauma.Format(unit); // étape 96
            if (trauma.Length > 0)
            {
                Morale = string.IsNullOrEmpty(Morale) ? trauma : Morale + "\n" + trauma;
            }
            IsOnOverwatch = unit.TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive;
            if (unit.TryGetComponent(out UnitHunker hunker) && hunker.IsActive)
            {
                IsHunkered = true;
                HunkerDefenseBonus = hunker.DefenseBonus;
            }
            EnemyTypeData enemyType = UnitEnemyType.GetData(unit);
            if (enemyType != null)
            {
                EnemyTypeName = enemyType.DisplayName;
                EnemyTraits = UnitEnemyType.FormatTraits(enemyType);
                // Étape 41 : le joueur sait qu'il a affaire à une sentinelle.
                string groupTrait = unit.TryGetComponent(out EnemyGroupMember group) ? EnemyGroupRules.FormatTrait(group.Behavior) : string.Empty;
                if (groupTrait.Length > 0)
                {
                    EnemyTraits = EnemyTraits.Length > 0 ? EnemyTraits.TrimEnd('\n') + "\n" + groupTrait : groupTrait;
                }
                EnemyDescription = enemyType.Description;
                EnemyAdvice = Units.EnemyAdvice.Get(enemyType.Key);
            }
            IsStunned = UnitStun.IsStunned(unit);
            VeilTurns = unit.TryGetComponent(out UnitVeil veil) ? veil.TurnsLeft : 0;
            NishtaTurns = unit.TryGetComponent(out UnitNishta nishta) ? nishta.TurnsLeft : 0;
            if (unit.TryGetComponent(out UnitEnergyShield shield) && shield.Max > 0)
            {
                ShieldPoints = shield.Current;
                ShieldMax = shield.Max;
            }
            if (unit.TryGetComponent(out UnitSuppression suppression) && suppression.IsActive)
            {
                IsSuppressed = true;
                SuppressionAimPenalty = suppression.AimPenalty;
                if (HasAim && suppression.AimPenalty != 0)
                {
                    AimBonuses.Add(new AimBonusSource("sous suppression", -suppression.AimPenalty));
                }
            }
        }
    }
}
