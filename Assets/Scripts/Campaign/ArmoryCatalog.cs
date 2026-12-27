using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.Serialization;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Catalogue de l'armurerie (étape 31, Assets/Data/Campaign/ArmoryCatalog.asset), modifiable dans l'Inspector :
    /// armes, armures et objets que la base peut posséder, avec leur prix d'achat (0 = pas en vente)
    /// et le stock au début de la campagne (en plus de l'équipement des soldats de départ).
    /// Un objet est désigné dans les sauvegardes par le nom de son fichier (« Weapon_AssaultRifle »).
    /// </summary>
    [CreateAssetMenu(fileName = "ArmoryCatalog", menuName = "Door to Heaven/Catalogue de l'armurerie")]
    public sealed class ArmoryCatalog : ScriptableObject
    {
        [Serializable]
        public struct WeaponEntry
        {
            public WeaponData weapon;
            [Tooltip("Prix d'achat en dollars (0 : pas en vente).")]
            [Min(0)] public long price;
            [Tooltip("Exemplaires en stock au début de la campagne.")]
            [Min(0)] public int startingStock;
        }

        [Serializable]
        public struct ArmorEntry
        {
            public ArmorData armor;
            [Min(0)] public long price;
            [Min(0)] public int startingStock;
        }

        [Serializable]
        public struct ItemEntry
        {
            [Tooltip("Objet de l'emplacement « Objet » : une grenade, ou un accessoire porté toute la mission (étape 47).")]
            [FormerlySerializedAs("grenade")]
            public ItemData item;
            [Min(0)] public long price;
            [Min(0)] public int startingStock;
        }

        [SerializeField] private WeaponEntry[] weapons = Array.Empty<WeaponEntry>();
        [SerializeField] private ArmorEntry[] armors = Array.Empty<ArmorEntry>();
        [SerializeField] private ItemEntry[] items = Array.Empty<ItemEntry>();
        [Tooltip("Objet donné à chaque soldat de départ (la grenade).")]
        [SerializeField] private GrenadeData startingItem;

        public WeaponEntry[] Weapons => weapons;
        public ArmorEntry[] Armors => armors;
        public ItemEntry[] Items => items;
        public GrenadeData StartingItem => startingItem;

        /// <summary>Identifiant d'un objet dans les sauvegardes : le nom de son fichier (vide pour null).</summary>
        public static string GetId(UnityEngine.Object asset)
        {
            return asset != null ? asset.name : string.Empty;
        }

        public WeaponData FindWeapon(string id)
        {
            foreach (WeaponEntry entry in weapons)
            {
                if (entry.weapon != null && entry.weapon.name == id)
                {
                    return entry.weapon;
                }
            }
            return null;
        }

        public ArmorData FindArmor(string id)
        {
            foreach (ArmorEntry entry in armors)
            {
                if (entry.armor != null && entry.armor.name == id)
                {
                    return entry.armor;
                }
            }
            return null;
        }

        public ItemData FindItem(string id)
        {
            foreach (ItemEntry entry in items)
            {
                if (entry.item != null && entry.item.name == id)
                {
                    return entry.item;
                }
            }
            return null;
        }

        /// <summary>Offres du catalogue pour les règles (sans Unity) : un objet par entrée valide.</summary>
        public List<ArmoryOffer> CreateOffers()
        {
            var offers = new List<ArmoryOffer>();
            foreach (WeaponEntry entry in weapons)
            {
                if (entry.weapon != null)
                {
                    offers.Add(new ArmoryOffer(GetId(entry.weapon), EquipmentSlot.Weapon, entry.weapon.DisplayName, entry.price, entry.startingStock,
                        entry.weapon.Category, FormatWeaponStats(entry.weapon), GetPower(entry.weapon)));
                }
            }
            foreach (ArmorEntry entry in armors)
            {
                if (entry.armor != null)
                {
                    offers.Add(new ArmoryOffer(GetId(entry.armor), EquipmentSlot.Armor, entry.armor.DisplayName, entry.price, entry.startingStock,
                        WeaponCategory.Rifle, $"{entry.armor.ArmorPoints} point{(entry.armor.ArmorPoints > 1 ? "s" : string.Empty)} d'armure", entry.armor.ArmorPoints));
                }
            }
            foreach (ItemEntry entry in items)
            {
                if (entry.item != null)
                {
                    offers.Add(new ArmoryOffer(GetId(entry.item), entry.item is WeaponModuleData ? EquipmentSlot.Module : EquipmentSlot.Item, entry.item.DisplayName, entry.price, entry.startingStock,
                        WeaponCategory.Rifle, entry.item.FormatStats()));
                }
            }
            return offers;
        }

        /// <summary>Valeur d'une arme face à une autre de sa catégorie (étape 92) : ses dégâts, puis ses coups critiques. 0 pour une arme particulière.</summary>
        private static int GetPower(WeaponData weapon)
        {
            return weapon.StunsTarget || weapon.SuperSoldierBonus > 0 ? 0 : (weapon.MinDamage + weapon.MaxDamage) * 10 + weapon.CriticalChance + weapon.AimModifier;
        }

        /// <summary>« 3–5 dégâts, portée 20 » (avec « munitions infinies » ou « destructrice d'armure » si besoin).</summary>
        public static string FormatWeaponStats(WeaponData weapon)
        {
            string damage = weapon.MinDamage != weapon.MaxDamage ? $"{weapon.MinDamage}–{weapon.MaxDamage} dégâts"
                : $"{weapon.MaxDamage} dégât{(weapon.MaxDamage > 1 ? "s" : string.Empty)}"; // zat : « 1 dégât »
            string stats = $"{damage}, portée {weapon.Range:0}";
            if (weapon.InfiniteAmmo)
            {
                stats += ", munitions infinies";
            }
            // Étape 132 : ce qui change la façon de s'en servir.
            if (weapon.ShotCost > 1)
            {
                stats += ", un tir par tour";
            }
            if (weapon.CloseRangeBonus != 0)
            {
                stats += $", {(weapon.CloseRangeBonus > 0 ? "+" : "−")}{Mathf.Abs(weapon.CloseRangeBonus)} % à {weapon.CloseRangeCells:0} cases";
            }
            if (weapon.MovementModifier != 0)
            {
                stats += $", déplacement {(weapon.MovementModifier > 0 ? "+" : "−")}{Mathf.Abs(weapon.MovementModifier)}";
            }
            if (weapon.DestroysArmor)
            {
                stats += ", destructrice d'armure";
            }
            if (weapon.StunsTarget)
            {
                stats += ", assomme puis neutralise";
            }
            if (weapon.SuperSoldierBonus > 0)
            {
                stats += $", +{weapon.SuperSoldierBonus} contre les super-soldats";
            }
            return stats;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (création automatique du catalogue).</summary>
        public void Configure(WeaponEntry[] weaponEntries, ArmorEntry[] armorEntries, ItemEntry[] itemEntries, GrenadeData defaultItem)
        {
            weapons = weaponEntries ?? Array.Empty<WeaponEntry>();
            armors = armorEntries ?? Array.Empty<ArmorEntry>();
            items = itemEntries ?? Array.Empty<ItemEntry>();
            startingItem = defaultItem;
        }

        /// <summary>
        /// Ajoute une arme au catalogue si elle n'y est pas encore (étape 38 : le zat récupéré sur les ennemis).
        /// Retourne false si l'arme est nulle ou déjà présente (l'entrée existante et ses réglages sont gardés).
        /// </summary>
        public bool AddWeaponIfMissing(WeaponData weapon, long price, int startingStock)
        {
            if (weapon == null || FindWeapon(GetId(weapon)) != null)
            {
                return false;
            }
            var list = new List<WeaponEntry>(weapons) { new WeaponEntry { weapon = weapon, price = Math.Max(0, price), startingStock = Math.Max(0, startingStock) } };
            weapons = list.ToArray();
            return true;
        }

        /// <summary>Ajoute une armure si elle n'y est pas encore (étape 47 : armures fabriquées à l'atelier).</summary>
        public bool AddArmorIfMissing(ArmorData armor, long price, int startingStock)
        {
            if (armor == null || FindArmor(GetId(armor)) != null)
            {
                return false;
            }
            var list = new List<ArmorEntry>(armors) { new ArmorEntry { armor = armor, price = Math.Max(0, price), startingStock = Math.Max(0, startingStock) } };
            armors = list.ToArray();
            return true;
        }

        /// <summary>Ajoute un objet (grenade ou accessoire) s'il n'y est pas encore (étape 47).</summary>
        public bool AddItemIfMissing(ItemData item, long price, int startingStock)
        {
            if (item == null || FindItem(GetId(item)) != null)
            {
                return false;
            }
            var list = new List<ItemEntry>(items) { new ItemEntry { item = item, price = Math.Max(0, price), startingStock = Math.Max(0, startingStock) } };
            items = list.ToArray();
            return true;
        }
    }
}
