using DoorToHeaven.Units;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Point d'entrée unique des dégâts d'un tir ou d'une grenade : l'armure encaisse d'abord (UnitArmor),
    /// le reste va aux points de vie (Health). Retourne le détail pour les affichages (« −2 », « Absorbé »).
    /// </summary>
    public static class DamageRules
    {
        public static ArmorHit ApplyDamage(Unit target, int damage, bool destroysArmor, bool ignoresArmor, Unit attacker = null)
        {
            if (target == null || damage <= 0)
            {
                return new ArmorHit(0, 0, 0, 0);
            }

            ArmorHit hit = target.TryGetComponent(out UnitArmor armor)
                ? armor.Absorb(damage, destroysArmor, ignoresArmor)
                : new ArmorHit(damage, 0, 0, 0);

            // Un tir entièrement absorbé ne touche pas les points de vie (pas d'événement de dégâts à 0).
            if (hit.HealthDamage > 0 && target.TryGetComponent(out Health health))
            {
                health.TakeDamage(hit.HealthDamage, attacker);
            }
            return hit;
        }
    }
}
