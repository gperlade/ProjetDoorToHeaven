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

        public int Max => Points.Max;
        public int Current => Points.Current;
        public bool IsDead => Points.IsDead;

        // Créé à la demande : un autre script peut lire les points avant l'Awake de ce composant.
        private HitPoints Points => hitPoints ??= new HitPoints(maxHealth);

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
