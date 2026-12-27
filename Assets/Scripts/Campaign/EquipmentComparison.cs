using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Compare un équipement avec celui que le soldat porte déjà (étape 159), pour la fenêtre PRÉPARATION DE L'ÉQUIPE :
    /// ce qu'il gagne en vert, ce qu'il perd en rouge. Logique pure testée.
    /// </summary>
    public static class EquipmentComparison
    {
        private const string Better = "#8CFF8C";
        private const string Worse = "#FF8A70";
        private const string Neutral = "#B8B8B8";

        /// <summary>« Différence : +1 dégât, portée −8, chargeur +2 » ; vide si l'une des deux armes manque ou si c'est la même.</summary>
        public static string FormatWeapon(WeaponData current, WeaponData offered)
        {
            if (current == null || offered == null || current == offered)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            // En demi-points : 3–4 contre 2–4 fait un demi-dégât de plus en moyenne.
            int damage = offered.MinDamage + offered.MaxDamage - current.MinDamage - current.MaxDamage;
            if (damage != 0)
            {
                int size = Math.Abs(damage);
                string amount = size % 2 == 0 ? (size / 2).ToString() : size / 2 + ",5";
                parts.Add(Color(damage > 0, $"{Sign(damage)}{amount} dégât{(size >= 4 ? "s" : string.Empty)}"));
            }
            Add(parts, "portée", (int)Math.Round(offered.Range - current.Range), string.Empty);
            Add(parts, "visée", offered.AimModifier - current.AimModifier, " %");
            Add(parts, "critique", offered.CriticalChance - current.CriticalChance, " %");
            if (current.InfiniteAmmo != offered.InfiniteAmmo)
            {
                parts.Add(Color(offered.InfiniteAmmo, offered.InfiniteAmmo ? "munitions infinies" : $"chargeur de {offered.MagazineSize}"));
            }
            else if (!offered.InfiniteAmmo)
            {
                Add(parts, "chargeur", offered.MagazineSize - current.MagazineSize, string.Empty);
            }
            Add(parts, "déplacement", offered.MovementModifier - current.MovementModifier, string.Empty);
            if ((current.ShotCost > 1) != (offered.ShotCost > 1))
            {
                parts.Add(Color(offered.ShotCost <= 1, offered.ShotCost > 1 ? "un seul tir par tour" : "deux tirs par tour"));
            }
            AddAbility(parts, current.DestroysArmor, offered.DestroysArmor, "détruit l'armure", "ne détruit plus l'armure");
            AddAbility(parts, current.StunsTarget, offered.StunsTarget, "assomme", "n'assomme plus");
            AddAbility(parts, current.SuperSoldierBonus > 0, offered.SuperSoldierBonus > 0, "arrête les super-soldats", "n'arrête plus les super-soldats");
            return Format(parts);
        }

        /// <summary>Effets que peut avoir une tenue spéciale ; un nouvel effet s'ajoute ici.</summary>
        private static readonly (PerkType type, string label, string unit)[] ArmorEffects =
        {
            (PerkType.Mobility, "déplacement", string.Empty), (PerkType.Stealth, "discrétion", " cases"), (PerkType.Grenades, "grenade", string.Empty)
        };

        /// <summary>« Différence : armure +1 ».</summary>
        public static string FormatArmor(ArmorData current, ArmorData offered)
        {
            if (current == null || offered == null || current == offered)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            Add(parts, "armure", offered.ArmorPoints - current.ArmorPoints, string.Empty);
            foreach ((PerkType type, string label, string unit) in ArmorEffects) // tenues spéciales (étape 163)
            {
                Add(parts, label, SkillTreeRules.Sum(offered.Modifiers, type) - SkillTreeRules.Sum(current.Modifiers, type), unit);
            }
            return Format(parts);
        }

        private static string Format(List<string> parts)
        {
            string changes = parts.Count > 0 ? string.Join(", ", parts) : $"<color={Neutral}>mêmes valeurs</color>";
            return $"<color={Neutral}>Différence :</color> {changes}";
        }

        private static void Add(List<string> parts, string label, int change, string unit)
        {
            if (change != 0)
            {
                parts.Add(Color(change > 0, $"{label} {Sign(change)}{Math.Abs(change)}{unit}"));
            }
        }

        private static void AddAbility(List<string> parts, bool had, bool has, string gained, string lost)
        {
            if (had != has)
            {
                parts.Add(Color(has, has ? gained : lost));
            }
        }

        private static string Sign(int value) => value > 0 ? "+" : "−";

        private static string Color(bool isBetter, string text) => $"<color={(isBetter ? Better : Worse)}>{text}</color>";
    }
}
