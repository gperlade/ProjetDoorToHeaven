using System;

namespace DoorToHeaven.Combat
{
    /// <summary>Résultat d'un tir.</summary>
    public readonly struct ShotResult
    {
        public ShotResult(bool isHit, int damage, int roll)
        {
            IsHit = isHit;
            Damage = damage;
            Roll = roll;
        }

        public bool IsHit { get; }

        /// <summary>Dégâts infligés (0 si le tir est raté).</summary>
        public int Damage { get; }

        /// <summary>Tirage de 0 à 99 : le tir touche si le tirage est inférieur à la chance de toucher.</summary>
        public int Roll { get; }
    }

    /// <summary>
    /// Résout un tir (logique pure, testée) : tirage de 0 à 99, touché si inférieur à la chance de toucher
    /// (70 % = 70 tirages gagnants sur 100, sans correction cachée), puis dégâts aléatoires entre min et max compris.
    /// </summary>
    public static class ShotResolver
    {
        public static ShotResult Resolve(int hitChance, int minDamage, int maxDamage, IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (maxDamage < minDamage) throw new ArgumentException("Les dégâts maximaux sont inférieurs aux dégâts minimaux.");

            int roll = random.Range(0, 100);
            if (roll >= hitChance)
            {
                return new ShotResult(false, 0, roll);
            }

            int damage = random.Range(minDamage, maxDamage + 1);
            return new ShotResult(true, damage, roll);
        }
    }
}
