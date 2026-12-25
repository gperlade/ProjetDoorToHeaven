using System;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Bouclier personnel d'un Goa'uld (étape 38) : il arrête les dégâts des tirs et des explosions avant l'armure,
    /// jusqu'à épuisement de ses points. Comme dans la série, il ne protège pas d'un coup porté au contact
    /// (corps à corps). Il ne se recharge pas pendant la mission. Un losange doré flotte au-dessus du personnage tant
    /// qu'il est actif (ShieldMarkersView).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitEnergyShield : MonoBehaviour, IUnitStatus
    {
        [Tooltip("Points du bouclier au début de la mission (0 : pas de bouclier). Réglé par le type d'ennemi.")]
        [SerializeField, Min(0)] private int maxPoints;

        private int current = -1;

        public event Action<IUnitStatus> StatusChanged;

        /// <summary>Prévient que le bouclier a encaissé des dégâts (points arrêtés).</summary>
        public event Action<UnitEnergyShield, int> Absorbed;

        public int Max => maxPoints;
        public int Current => current < 0 ? maxPoints : current;

        /// <summary>Vrai tant que le bouclier a des points.</summary>
        public bool IsActive => Current > 0;

        /// <summary>Vrai si ce personnage a un bouclier actif.</summary>
        public static bool IsUp(Component target)
        {
            return target != null && target.TryGetComponent(out UnitEnergyShield shield) && shield.IsActive;
        }

        /// <summary>Points du bouclier (type d'ennemi, outils d'éditeur, tests) : il repart plein.</summary>
        public void Configure(int points)
        {
            bool wasActive = IsActive;
            maxPoints = Mathf.Max(0, points);
            current = -1;
            if (wasActive != IsActive)
            {
                StatusChanged?.Invoke(this);
            }
        }

        /// <summary>Points enregistrés avec la mission (étape 55) ; -1 : bouclier intact.</summary>
        internal int SavedPoints => current;

        internal void RestoreState(int points)
        {
            bool wasActive = IsActive;
            current = points;
            if (wasActive != IsActive)
            {
                StatusChanged?.Invoke(this);
            }
        }

        /// <summary>Encaisse des dégâts. Retourne les dégâts arrêtés (le reste passe à l'armure puis aux points de vie).</summary>
        public int Absorb(int damage)
        {
            if (damage <= 0 || !IsActive)
            {
                return 0;
            }
            int absorbed = Mathf.Min(Current, damage);
            current = Current - absorbed;
            Absorbed?.Invoke(this, absorbed);
            if (current == 0)
            {
                Debug.Log($"[UnitEnergyShield] Le bouclier de {name} est tombé.", this);
                StatusChanged?.Invoke(this);
            }
            return absorbed;
        }
    }
}
