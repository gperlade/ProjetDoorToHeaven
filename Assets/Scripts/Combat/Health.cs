using System;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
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

        /// <summary>Comme Damaged, pour tous les personnages à la fois (statistiques, étape 156).</summary>
        public static event Action<Health, int> AnyDamaged;

        /// <summary>Prévient qu'un personnage vient d'être éliminé.</summary>
        public event Action<Health> Died;

        /// <summary>Prévient qu'un personnage a été soigné (le deuxième paramètre est le nombre de points rendus).</summary>
        public event Action<Health, int> Healed;

        /// <summary>Prévient qu'un personnage à 0 point s'est relevé (soldat à terre secouru, étape 33).</summary>
        public event Action<Health> Revived;

        /// <summary>Auteur des derniers dégâts (null : inconnu) : sert à compter les ennemis éliminés par chaque soldat.</summary>
        public Unit LastAttacker { get; private set; }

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

        /// <summary>
        /// Option Brouillard rouge (étape 113) : précision perdue par ce tireur à cause de ses blessures (0 sans l'option, ou pour une machine).
        /// </summary>
        public static int GetWoundAimPenalty(Unit unit)
        {
            return unit == null || MissionConditions.Options == CampaignOption.None || UnitEnemyType.IsMachine(unit) || !unit.TryGetComponent(out Health health)
                ? 0 : CampaignOptionRules.GetWoundPenalty(MissionConditions.Options, health.Current, health.Max);
        }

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

        /// <summary>Relève un personnage à 0 point avec ce nombre de points. Retourne les points rendus (0 s'il n'était pas à 0).</summary>
        public int Revive(int amount)
        {
            int revived = Points.Revive(amount);
            if (revived > 0)
            {
                Revived?.Invoke(this);
            }
            return revived;
        }

        /// <summary>
        /// Reprise d'une mission sauvegardée (étape 55) : points de vie et auteur du dernier coup, sans blessure ni mort jouées.
        /// </summary>
        internal void RestoreState(int current, Unit lastAttacker)
        {
            Points.Set(current);
            LastAttacker = lastAttacker;
            Healed?.Invoke(this, 0); // 0 : rien n'est soigné, la barre de vie est seulement redessinée
        }

        /// <summary>Inflige des dégâts. Sans effet sur un personnage déjà éliminé.</summary>
        public void TakeDamage(int amount)
        {
            TakeDamage(amount, null);
        }

        /// <summary>Inflige des dégâts en notant leur auteur (tireur ou lanceur de grenade).</summary>
        public void TakeDamage(int amount, Unit attacker)
        {
            if (IsDead || amount <= 0)
            {
                return;
            }
            LastAttacker = attacker;

            int taken = Points.ApplyDamage(amount);
            Damaged?.Invoke(this, taken);
            AnyDamaged?.Invoke(this, taken);
            if (IsDead)
            {
                Died?.Invoke(this);
            }
        }
    }
}
