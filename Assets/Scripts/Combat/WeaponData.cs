using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Caractéristiques d'une arme, enregistrées dans un fichier de données (Assets/Data/Weapons/).
    /// Création d'une nouvelle arme : clic droit dans la fenêtre Project > Create > Door to Heaven > Weapon.
    /// </summary>
    [CreateAssetMenu(fileName = "Weapon_New", menuName = "Door to Heaven/Weapon")]
    public sealed class WeaponData : ScriptableObject
    {
        [SerializeField] private string displayName = "Fusil standard";
        [Tooltip("Dégâts minimaux d'un tir réussi.")]
        [SerializeField, Min(0)] private int minDamage = 3;
        [Tooltip("Dégâts maximaux d'un tir réussi.")]
        [SerializeField, Min(0)] private int maxDamage = 5;
        [Tooltip("Portée maximale, en cases (distance à vol d'oiseau entre les centres des cases).")]
        [SerializeField, Min(1f)] private float range = 20f;

        public string DisplayName => displayName;
        public int MinDamage => minDamage;
        public int MaxDamage => maxDamage;
        public float Range => range;

        private void OnValidate()
        {
            maxDamage = Mathf.Max(maxDamage, minDamage);
        }
    }
}
