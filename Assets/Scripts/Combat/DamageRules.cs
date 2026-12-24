using DoorToHeaven.Units;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Point d'entrée unique des dégâts d'un tir, d'une grenade ou d'un coup au corps à corps : le bouclier personnel
    /// encaisse d'abord (UnitEnergyShield, étape 38 ; pas au corps à corps), puis l'armure (UnitArmor), le reste va aux
    /// points de vie (Health). Retourne le détail pour les affichages (« −2 », « Absorbé », « Bouclier »).
    /// </summary>
    public static class DamageRules
    {
        public static ArmorHit ApplyDamage(Unit target, int damage, bool destroysArmor, bool ignoresArmor, Unit attacker = null,
            bool bypassesShield = false)
        {
            if (target == null || damage <= 0)
            {
                return new ArmorHit(0, 0, 0, 0);
            }

            // Bouclier personnel : il arrête les tirs et les explosions, pas les coups portés au contact.
            int shieldAbsorbed = 0;
            if (!bypassesShield && target.TryGetComponent(out UnitEnergyShield shield))
            {
                shieldAbsorbed = shield.Absorb(damage);
                damage -= shieldAbsorbed;
                if (damage <= 0)
                {
                    return new ArmorHit(0, 0, UnitArmor.GetCurrent(target), 0, shieldAbsorbed);
                }
            }

            ArmorHit hit = target.TryGetComponent(out UnitArmor armor)
                ? armor.Absorb(damage, destroysArmor, ignoresArmor)
                : new ArmorHit(damage, 0, 0, 0);
            hit = hit.WithShield(shieldAbsorbed);

            // Un tir entièrement absorbé ne touche pas les points de vie (pas d'événement de dégâts à 0).
            if (hit.HealthDamage > 0 && target.TryGetComponent(out Health health))
            {
                health.TakeDamage(hit.HealthDamage, attacker);
            }
            return hit;
        }
    }
}
