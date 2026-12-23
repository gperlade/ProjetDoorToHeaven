using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Capacités de combat d'un personnage (soldat ou ennemi) : précision et arme.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Combatant : MonoBehaviour
    {
        [Tooltip("Précision de base, en pourcentage de chance de toucher une cible à découvert.")]
        [SerializeField, Range(0, 100)] private int aim = 70;
        [Tooltip("Arme utilisée (fichier de données dans Assets/Data/Weapons/).")]
        [SerializeField] private WeaponData weapon;

        private int aimBonus;

        /// <summary>Précision utilisée pour les tirs : la précision de base plus le bonus de grade (étape 34), entre 0 et 100.</summary>
        public int Aim => Mathf.Clamp(aim + aimBonus, 0, 100);

        /// <summary>Précision de base, sans le bonus de grade.</summary>
        public int BaseAim => aim;

        /// <summary>Bonus de précision du grade du soldat (étape 34).</summary>
        public void SetAimBonus(int bonus)
        {
            aimBonus = bonus;
        }
        public WeaponData Weapon => weapon;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des prefabs).</summary>
        public void Configure(WeaponData weaponData, int baseAim)
        {
            weapon = weaponData;
            aim = Mathf.Clamp(baseAim, 0, 100);
        }

        /// <summary>Change d'arme en gardant la précision (classe du soldat).</summary>
        public void SetWeapon(WeaponData weaponData)
        {
            weapon = weaponData;
        }
    }
}
