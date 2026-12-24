using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>Résultat de dégâts encaissés par une armure.</summary>
    public readonly struct ArmorHit
    {
        public ArmorHit(int healthDamage, int absorbed, int armorAfter, int wearAfter, int shieldAbsorbed = 0)
        {
            HealthDamage = healthDamage;
            Absorbed = absorbed;
            ArmorAfter = armorAfter;
            WearAfter = wearAfter;
            ShieldAbsorbed = shieldAbsorbed;
        }

        /// <summary>Même coup, avec les dégâts arrêtés avant l'armure par un bouclier personnel (étape 38).</summary>
        public ArmorHit WithShield(int shieldAbsorbed)
        {
            return new ArmorHit(HealthDamage, Absorbed, ArmorAfter, WearAfter, shieldAbsorbed);
        }

        /// <summary>Dégâts arrêtés par le bouclier personnel de la cible (Goa'uld, étape 38), avant l'armure.</summary>
        public int ShieldAbsorbed { get; }

        /// <summary>Dégâts qui passent l'armure et vont aux points de vie.</summary>
        public int HealthDamage { get; }

        /// <summary>Dégâts arrêtés par l'armure.</summary>
        public int Absorbed { get; }

        /// <summary>Points d'armure restants après le coup.</summary>
        public int ArmorAfter { get; }

        /// <summary>Usure accumulée sur le point d'armure suivant (0 à 2), après le coup.</summary>
        public int WearAfter { get; }
    }

    /// <summary>
    /// Règles des armures (GameDesign, « Armures »), logique pure testée.
    /// - L'armure encaisse les dégâts avant les points de vie, tant qu'il lui reste des points.
    /// - Arme destructrice (lance Jaffa, grenades) : chaque dégât absorbé détruit 1 point d'armure.
    /// - Arme classique : il faut 3 dégâts absorbés pour détruire 1 point d'armure (l'usure s'accumule d'un tir à l'autre).
    ///   Une armure de 2 points absorbe donc 6 dégâts classiques avant d'être détruite.
    /// - Coup critique : il ignore l'armure (tous les dégâts aux points de vie, l'armure n'est pas abîmée).
    /// </summary>
    public static class ArmorRules
    {
        /// <summary>Dégâts d'arme classique nécessaires pour détruire 1 point d'armure.</summary>
        public const int ClassicDamagePerArmorPoint = 3;

        /// <summary>
        /// Applique des dégâts à une armure de « armor » points, dont le point suivant a déjà « wear » dégâts d'usure.
        /// </summary>
        public static ArmorHit Apply(int armor, int wear, int damage, bool destroysArmor, bool ignoresArmor)
        {
            armor = Mathf.Max(0, armor);
            wear = armor > 0 ? Mathf.Clamp(wear, 0, ClassicDamagePerArmorPoint - 1) : 0;
            damage = Mathf.Max(0, damage);

            if (ignoresArmor || armor == 0 || damage == 0)
            {
                return new ArmorHit(damage, 0, armor, wear);
            }

            if (destroysArmor)
            {
                // 1 dégât = 1 point d'armure détruit. L'usure entamée disparaît avec le point qui la portait.
                int absorbed = Mathf.Min(armor, damage);
                int armorAfter = armor - absorbed;
                return new ArmorHit(damage - absorbed, absorbed, armorAfter, armorAfter > 0 && absorbed == 0 ? wear : 0);
            }

            // Arme classique : l'armure peut encore encaisser armor × 3 − usure dégâts.
            int capacity = GetClassicCapacity(armor, wear);
            int classicAbsorbed = Mathf.Min(capacity, damage);
            int totalWear = wear + classicAbsorbed;
            int pointsLost = totalWear / ClassicDamagePerArmorPoint;
            int remaining = armor - pointsLost;
            return new ArmorHit(damage - classicAbsorbed, classicAbsorbed, remaining,
                remaining > 0 ? totalWear % ClassicDamagePerArmorPoint : 0);
        }

        /// <summary>Dégâts classiques que l'armure peut encore encaisser avant d'être détruite.</summary>
        public static int GetClassicCapacity(int armor, int wear)
        {
            return armor <= 0 ? 0 : Mathf.Max(0, armor * ClassicDamagePerArmorPoint - Mathf.Clamp(wear, 0, ClassicDamagePerArmorPoint - 1));
        }
    }
}
