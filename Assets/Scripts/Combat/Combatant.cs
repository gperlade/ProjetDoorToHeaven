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

        /// <summary>
        /// Distance de vue du personnage, en cases (étape 40c) : 20 le jour, 14 la nuit. Donnée par SquadVision aux soldats et par
        /// EnemyAwareness aux gardes ; sans limite tant que rien ne la donne (scène sans brouillard de guerre).
        /// </summary>
        public float SightRangeInCells { get; private set; } = float.PositiveInfinity;

        /// <summary>
        /// Portée de ses tirs, en cases : celle de son arme, sans dépasser sa vue (un tireur doit toujours voir sa cible lui-même,
        /// GameDesign, « Brouillard de guerre »). Le jour, c'est la portée de l'arme ; la nuit, 14 cases au plus. 0 sans arme.
        /// Une lunette porte sa vue plus loin quand il vise (fusil de précision, étape 132).
        /// </summary>
        public float ShotRangeInCells => weapon != null ? Mathf.Min(weapon.Range, SightRangeInCells * weapon.SightMultiplier) : 0f;

        /// <summary>
        /// Distance surveillée en vigilance : celle de ses tirs, mais jamais au-delà de sa vue. On ne guette pas tout un éventail à travers
        /// une lunette (étape 132).
        /// </summary>
        public float WatchRangeInCells => weapon != null ? Mathf.Min(weapon.Range, SightRangeInCells) : 0f;

        /// <summary>Points d'action d'un tir avec l'arme en main (1 sans arme).</summary>
        public int ShotCost => weapon != null ? weapon.ShotCost : 1;

        /// <summary>Vrai si son arme porte plus loin que sa vue (la nuit, dans le brouillard).</summary>
        public bool IsShotRangeLimitedBySight => weapon != null && SightRangeInCells * weapon.SightMultiplier < weapon.Range;

        /// <summary>Règle la distance de vue du personnage, en cases (étape 40c).</summary>
        public void SetSightRange(float rangeInCells)
        {
            SightRangeInCells = Mathf.Max(1f, rangeInCells);
        }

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
