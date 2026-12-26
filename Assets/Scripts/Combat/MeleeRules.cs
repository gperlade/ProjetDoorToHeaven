using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>Attaque au corps à corps d'un personnage : nom et dégâts.</summary>
    public readonly struct MeleeAttack
    {
        public MeleeAttack(string name, int minDamage, int maxDamage)
        {
            Name = name;
            MinDamage = Mathf.Max(0, minDamage);
            MaxDamage = Mathf.Max(MinDamage, maxDamage);
        }

        public string Name { get; }
        public int MinDamage { get; }
        public int MaxDamage { get; }
        public bool IsValid => MaxDamage > 0;
        public float AverageDamage => (MinDamage + MaxDamage) * 0.5f;
    }

    /// <summary>
    /// Règles du corps à corps (étape 38, logique pure testée) :
    /// - la cible doit être sur l'une des 8 cases autour de l'attaquant, à au plus 1 m de différence de hauteur ;
    /// - le coup coûte 1 point d'action et réussit toujours (pas de jet) ; il ignore la couverture et le bouclier
    ///   personnel, mais l'armure encaisse (arme classique) ; pas de coup critique ;
    /// - dégâts : ceux du type d'ennemi (griffes de l'Unas, appareil à main du Goa'uld…), sinon ceux de l'arme
    ///   (lance jaffa), sinon un coup de crosse de 1 à 2.
    /// </summary>
    public static class MeleeRules
    {
        public const int ActionCost = 1;
        public const string DefaultName = "Coup de crosse";
        public const int DefaultMinDamage = 1;
        public const int DefaultMaxDamage = 2;

        /// <summary>Différence de hauteur maximale entre les deux cases, en mètres.</summary>
        public const float MaxHeightDifference = 1.05f;

        /// <summary>Vrai si les deux cases sont voisines (diagonales comprises) et distinctes.</summary>
        public static bool IsAdjacent(GridPosition attacker, GridPosition target)
        {
            int dx = attacker.X - target.X;
            int dz = attacker.Z - target.Z;
            return (dx != 0 || dz != 0) && dx >= -1 && dx <= 1 && dz >= -1 && dz <= 1;
        }

        /// <summary>Vrai si la cible est à portée de coup : voisine et à une hauteur proche, ou à l'autre bout d'une échelle (étape 109).</summary>
        public static bool CanReach(TacticalGrid grid, GridPosition attacker, GridPosition target)
        {
            if (!IsAdjacent(attacker, target))
            {
                return false;
            }
            if (grid == null)
            {
                return true;
            }
            return grid.AreLinked(attacker, target) || Mathf.Abs(grid.GetCell(attacker).SurfaceHeight - grid.GetCell(target).SurfaceHeight) <= MaxHeightDifference;
        }

        /// <summary>Attaque d'une arme : la sienne si elle en a une, sinon le coup de crosse (aussi sans arme).</summary>
        public static MeleeAttack FromWeapon(WeaponData weapon)
        {
            if (weapon != null && weapon.HasMeleeDamage)
            {
                return new MeleeAttack(string.IsNullOrEmpty(weapon.MeleeName) ? DefaultName : weapon.MeleeName,
                    weapon.MeleeMinDamage, weapon.MeleeMaxDamage);
            }
            return new MeleeAttack(DefaultName, DefaultMinDamage, DefaultMaxDamage);
        }

        /// <summary>Attaque d'un personnage : celle de son type d'ennemi s'il en a une, sinon celle de son arme.</summary>
        public static MeleeAttack GetAttack(Unit attacker)
        {
            if (attacker == null)
            {
                return default;
            }
            if (attacker.TryGetComponent(out UnitEnemyType type) && type.Data != null && type.Data.HasMelee)
            {
                return new MeleeAttack(type.Data.MeleeName, type.Data.MeleeMinDamage, type.Data.MeleeMaxDamage);
            }
            WeaponData weapon = attacker.TryGetComponent(out Combatant combatant) ? combatant.Weapon : null;
            return FromWeapon(weapon);
        }

        /// <summary>Dégâts du coup : tirage entre le minimum et le maximum compris.</summary>
        public static int RollDamage(MeleeAttack attack, IRandomSource random)
        {
            return random != null ? random.Range(attack.MinDamage, attack.MaxDamage + 1) : attack.MinDamage;
        }

        /// <summary>
        /// Cible choisie parmi celles au contact : la plus facile à abattre (le moins de points de vie et d'armure) ;
        /// à égalité, la première. Retourne l'indice, ou -1 si la liste est vide.
        /// </summary>
        public static int ChooseTarget(IReadOnlyList<int> healthAndArmor)
        {
            int best = -1;
            for (int i = 0; i < healthAndArmor.Count; i++)
            {
                if (best < 0 || healthAndArmor[i] < healthAndArmor[best])
                {
                    best = i;
                }
            }
            return best;
        }
    }
}
