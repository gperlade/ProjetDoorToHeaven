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

        public int Aim => aim;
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
