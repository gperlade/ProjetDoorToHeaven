using System;

namespace DoorToHeaven.Combat
{
    /// <summary>Résultat d'un tir.</summary>
    public readonly struct ShotResult
    {
        public ShotResult(bool isHit, int damage, int roll, bool isCritical = false, int armorAbsorbed = 0, int shieldAbsorbed = 0,
            StunOutcome stun = StunOutcome.None, bool isMelee = false, bool isGraze = false)
        {
            IsGraze = isHit && isGraze;
            IsHit = isHit;
            Damage = damage;
            Roll = roll;
            IsCritical = isHit && isCritical;
            ShieldAbsorbed = isHit ? System.Math.Max(0, System.Math.Min(shieldAbsorbed, damage)) : 0;
            ArmorAbsorbed = isHit ? System.Math.Max(0, System.Math.Min(armorAbsorbed, damage - ShieldAbsorbed)) : 0;
            Stun = isHit ? stun : StunOutcome.None;
            IsMelee = isMelee;
        }

        /// <summary>Même tir, avec les dégâts arrêtés par l'armure de la cible (connus une fois les dégâts appliqués).</summary>
        public ShotResult WithArmorAbsorbed(int absorbed)
        {
            return new ShotResult(IsHit, Damage, Roll, IsCritical, absorbed, ShieldAbsorbed, Stun, IsMelee, IsGraze);
        }

        /// <summary>Même tir, avec ce qu'ont arrêté le bouclier et l'armure de la cible (étape 38).</summary>
        public ShotResult WithAbsorbed(ArmorHit hit)
        {
            return new ShotResult(IsHit, Damage, Roll, IsCritical, hit.Absorbed, hit.ShieldAbsorbed, Stun, IsMelee, IsGraze);
        }

        /// <summary>Même tir, avec ses dégâts et l'effet du zat'nik'tel (étape 38).</summary>
        public ShotResult WithStun(int damage, StunOutcome stun)
        {
            return new ShotResult(IsHit, damage, Roll, IsCritical, ArmorAbsorbed, ShieldAbsorbed, stun, IsMelee, IsGraze);
        }

        /// <summary>Dégâts arrêtés par le bouclier personnel de la cible (étape 38).</summary>
        public int ShieldAbsorbed { get; }

        /// <summary>Effet du zat'nik'tel sur la cible (étape 38).</summary>
        public StunOutcome Stun { get; }

        /// <summary>Tir raté qui blesse quand même (crosse de tir, étape 100).</summary>
        public bool IsGraze { get; }

        /// <summary>Tir raté changé en éraflure : ces dégâts, sans critique.</summary>
        public ShotResult AsGraze(int damage)
        {
            return new ShotResult(true, damage, Roll, false, 0, 0, StunOutcome.None, false, true);
        }

        /// <summary>Tir réussi qui élimine la cible (surcharge, étape 100) : montré comme un coup critique.</summary>
        public ShotResult AsExecution(int damage)
        {
            return new ShotResult(true, damage, Roll, true, 0, 0, StunOutcome.None);
        }

        /// <summary>Coup porté au corps à corps (étape 38) : pas de jet, toujours réussi.</summary>
        public bool IsMelee { get; }

        public bool IsHit { get; }

        /// <summary>Dégâts infligés (0 si le tir est raté), bonus de critique compris.</summary>
        public int Damage { get; }

        /// <summary>Tirage de 0 à 99 : le tir touche si le tirage est inférieur à la chance de toucher.</summary>
        public int Roll { get; }

        /// <summary>Vrai si le tir réussi est un coup critique (dégâts augmentés).</summary>
        public bool IsCritical { get; }

        /// <summary>Dégâts arrêtés par l'armure de la cible (0 sans armure, ou pour un coup critique qui l'ignore).</summary>
        public int ArmorAbsorbed { get; }

        /// <summary>Dégâts reçus par les points de vie : les dégâts moins ce que le bouclier et l'armure ont arrêté.</summary>
        public int HealthDamage => Damage - ArmorAbsorbed - ShieldAbsorbed;

        /// <summary>Vrai si le tir a touché mais que l'armure (ou le bouclier) a tout arrêté (« Absorbé »).</summary>
        public bool IsFullyAbsorbed => IsHit && Damage > 0 && HealthDamage == 0;
    }

    /// <summary>
    /// Résout un tir (logique pure, testée) : tirage de 0 à 99, touché si inférieur à la chance de toucher
    /// (70 % = 70 tirages gagnants sur 100, sans correction cachée), puis dégâts aléatoires entre min et max compris.
    /// Si le tir touche, un second tirage de 0 à 99 décide du coup critique (inférieur à la chance de critique),
    /// qui ajoute des dégâts. Ordre des tirages : toucher, dégâts, critique (seulement si la chance de critique est positive).
    /// </summary>
    public static class ShotResolver
    {
        /// <summary>Tir sans coup critique possible.</summary>
        public static ShotResult Resolve(int hitChance, int minDamage, int maxDamage, IRandomSource random)
        {
            return Resolve(hitChance, minDamage, maxDamage, 0, 0, random);
        }

        public static ShotResult Resolve(int hitChance, int minDamage, int maxDamage, int criticalChance, int criticalBonusDamage,
            IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (maxDamage < minDamage) throw new ArgumentException("Les dégâts maximaux sont inférieurs aux dégâts minimaux.");

            int roll = random.Range(0, 100);
            if (roll >= hitChance)
            {
                return new ShotResult(false, 0, roll);
            }

            int damage = random.Range(minDamage, maxDamage + 1);
            bool isCritical = criticalChance > 0 && random.Range(0, 100) < criticalChance;
            if (isCritical)
            {
                damage += Math.Max(0, criticalBonusDamage);
            }
            return new ShotResult(true, damage, roll, isCritical);
        }
    }
}
