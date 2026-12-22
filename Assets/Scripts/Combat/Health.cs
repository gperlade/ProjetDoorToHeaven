using System;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Points de vie d'un personnage (soldat ou ennemi), placé sur chacun d'eux.
    /// Les événements Damaged et Died préviennent la barre de vie et, plus tard,
    /// les retours visuels et la fin de mission.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour
    {
        [Tooltip("Points de vie au début de la mission.")]
        [SerializeField, Min(1)] private int maxHealth = 5;

        private HitPoints hitPoints;

        /// <summary>Prévient qu'un personnage a subi des dégâts (le deuxième paramètre est la quantité).</summary>
        public event Action<Health, int> Damaged;

        /// <summary>Prévient qu'un personnage vient d'être éliminé.</summary>
        public event Action<Health> Died;

        /// <summary>Prévient qu'un personnage a été soigné (le deuxième paramètre est le nombre de points rendus).</summary>
        public event Action<Health, int> Healed;

        public int Max => Points.Max;
        public int Current => Points.Current;
        public bool IsDead => Points.IsDead;

        // Créé à la demande : un autre script peut lire les points avant l'Awake de ce composant.
        private HitPoints Points => hitPoints ??= new HitPoints(maxHealth);

        /// <summary>
        /// Règle le maximum de points de vie (classe du soldat). Le personnage repart avec tous ses points ;
        /// sans effet s'il a déjà subi des dégâts.
        /// </summary>
        public void SetMaxHealth(int value)
        {
            if (hitPoints != null && hitPoints.Current < hitPoints.Max)
            {
                return;
            }
            maxHealth = Mathf.Max(1, value);
            hitPoints = new HitPoints(maxHealth);
        }

        /// <summary>Vrai si le personnage est en vie et a perdu au moins 1 point de vie.</summary>
        public bool IsWounded => !IsDead && Current < Max;

        /// <summary>Rend des points de vie, sans dépasser le maximum. Retourne les points réellement rendus.</summary>
        public int Heal(int amount)
        {
            if (amount <= 0)
            {
                return 0;
            }

            int healed = Points.ApplyHealing(amount);
            if (healed > 0)
            {
                Healed?.Invoke(this, healed);
            }
            return healed;
        }

        /// <summary>Inflige des dégâts. Sans effet sur un personnage déjà éliminé.</summary>
        public void TakeDamage(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return;
            }

            int taken = Points.ApplyDamage(amount);
            Damaged?.Invoke(this, taken);
            if (IsDead)
            {
                Died?.Invoke(this);
            }
        }
    }
}
