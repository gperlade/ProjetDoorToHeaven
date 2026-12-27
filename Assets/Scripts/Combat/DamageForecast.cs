using System;
using DoorToHeaven.Units;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Points de vie qu'une attaque ferait perdre à sa cible (étape 131), logique pure : mêmes règles que DamageRules (bouclier, puis armure,
    /// puis points de vie), sans rien toucher. Le plus petit et le plus grand résultat d'un coup au but, hors coup critique.
    /// </summary>
    public readonly struct DamageForecast
    {
        /// <summary>Points de vie perdus au moins, et au plus.</summary>
        public readonly int Min;
        public readonly int Max;
        /// <summary>Points de vie de la cible en ce moment.</summary>
        public readonly int Health;

        public DamageForecast(int min, int max, int health)
        {
            Health = Math.Max(0, health);
            Min = Math.Min(Health, Math.Max(0, min));
            Max = Math.Min(Health, Math.Max(Min, max));
        }

        /// <summary>Un coup au but met la cible hors de combat à coup sûr.</summary>
        public bool Kills => Health > 0 && Min >= Health;
        /// <summary>Il peut suffire, avec de bons dégâts.</summary>
        public bool MayKill => Health > 0 && Max >= Health;

        /// <summary>Tir préparé : l'arme, les munitions et le second tir de zat comptent ; une arme à énergie ne fait rien à un Réplicateur.</summary>
        public static DamageForecast ForShot(ShotPrediction prediction)
        {
            Unit target = prediction?.Target;
            if (target == null || prediction.Shooter == null || !target.TryGetComponent(out Health health) || prediction.IsAbsorbed)
            {
                return default;
            }
            WeaponData weapon = prediction.Shooter.TryGetComponent(out Combatant combatant) ? combatant.Weapon : null;
            StunOutcome stun = StunRules.Resolve(weapon != null && weapon.StunsTarget, true, UnitEnergyShield.IsUp(target), UnitStun.IsStunned(target),
                UnitStun.IsImmune(target));
            if (stun == StunOutcome.Neutralized)
            {
                return new DamageForecast(health.Current, health.Current, health.Current);
            }
            bool shreds = ShotController.DestroysArmor(prediction.Shooter, weapon);
            return new DamageForecast(GetHealthLoss(target, prediction.MinDamage, shreds, false), GetHealthLoss(target, prediction.MaxDamage, shreds, false), health.Current);
        }

        /// <summary>Attaque aux dégâts fixes : explosion (elle détruit l'armure) ou pouvoir des Anciens (il l'ignore).</summary>
        public static DamageForecast ForDamage(Unit target, int damage, bool destroysArmor, bool ignoresArmor)
        {
            if (target == null || !target.TryGetComponent(out Health health))
            {
                return default;
            }
            int loss = GetHealthLoss(target, damage, destroysArmor, ignoresArmor);
            return new DamageForecast(loss, loss, health.Current);
        }

        private static int GetHealthLoss(Unit target, int damage, bool destroysArmor, bool ignoresArmor)
        {
            int left = Math.Max(0, damage) - (target.TryGetComponent(out UnitEnergyShield shield) && shield.IsActive ? shield.Current : 0);
            if (left <= 0)
            {
                return 0;
            }
            return target.TryGetComponent(out UnitArmor armor) ? ArmorRules.Apply(armor.Current, armor.Wear, left, destroysArmor, ignoresArmor).HealthDamage : left;
        }

        /// <summary>
        /// Suite de la ligne « Dégâts : 3 à 5 » du panneau de visée ; vide si tout va aux points de vie sans suffire.
        /// criticalPasses : un coup critique traverserait la protection (l'armure, pas un bouclier).
        /// </summary>
        public string FormatShot(int minDamage, int maxDamage, bool criticalPasses = false)
        {
            return Kills ? " — <color=#FFD24A><b>MORTEL</b></color>"
                : Max == 0 ? (criticalPasses ? " — <color=#FF8A70>arrêtés, sauf critique</color>" : " — <color=#FF8A70>arrêtés par la protection</color>")
                : MayKill ? " — <color=#FFD24A>peut suffire</color>"
                : Min != minDamage || Max != maxDamage ? $" — {FormatLoss()}" : string.Empty;
        }

        /// <summary>« −2 PV », « −1 à −3 PV », « éliminé » (« à terre » pour l'un des nôtres).</summary>
        public string FormatLoss(bool isSoldier = false)
        {
            return Kills ? (isSoldier ? "à terre" : "éliminé") : Min == Max ? $"−{Max} PV" : Min == 0 ? $"0 à −{Max} PV" : $"−{Min} à −{Max} PV";
        }
    }
}
