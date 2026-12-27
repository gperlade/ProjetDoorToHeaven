using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Catégorie d'une arme (étape 31) : chaque classe de soldat n'accepte que certaines catégories
    /// (SoldierClassData.AllowedWeaponCategories).
    /// </summary>
    public enum WeaponCategory
    {
        Rifle = 0,
        AssaultRifle = 1,
        Sidearm = 2,
        StaffWeapon = 3,
        /// <summary>P90 (étape 132) : léger, de près.</summary>
        SubmachineGun = 4,
        /// <summary>Fusil de précision (étape 132) : un tir par tour, de très loin.</summary>
        SniperRifle = 5,
        /// <summary>Fusil à pompe (étape 132) : à bout portant.</summary>
        Shotgun = 6,
        /// <summary>Mitrailleuse (étape 132) : lourde, elle use les armures.</summary>
        MachineGun = 7
    }

    /// <summary>Noms affichés des catégories d'armes.</summary>
    public static class WeaponCategories
    {
        public static string GetName(WeaponCategory category)
        {
            switch (category)
            {
                case WeaponCategory.Rifle: return "Fusil";
                case WeaponCategory.AssaultRifle: return "Fusil d'assaut";
                case WeaponCategory.Sidearm: return "Arme de poing";
                case WeaponCategory.StaffWeapon: return "Lance Jaffa";
                case WeaponCategory.SubmachineGun: return "Pistolet-mitrailleur";
                case WeaponCategory.SniperRifle: return "Fusil de précision";
                case WeaponCategory.Shotgun: return "Fusil à pompe";
                case WeaponCategory.MachineGun: return "Mitrailleuse";
                default: return category.ToString();
            }
        }
    }

    /// <summary>
    /// Caractéristiques d'une arme, enregistrées dans un fichier de données (Assets/Data/Weapons/).
    /// Création d'une nouvelle arme : clic droit dans la fenêtre Project > Create > Door to Heaven > Weapon.
    /// </summary>
    [CreateAssetMenu(fileName = "Weapon_New", menuName = "Door to Heaven/Weapon")]
    public sealed class WeaponData : ScriptableObject
    {
        [SerializeField] private string displayName = "Fusil standard";
        [Tooltip("Catégorie de l'arme : les classes n'acceptent que certaines catégories (étape 31).")]
        [SerializeField] private WeaponCategory category = WeaponCategory.Rifle;
        [Tooltip("Dégâts minimaux d'un tir réussi.")]
        [SerializeField, Min(0)] private int minDamage = 3;
        [Tooltip("Dégâts maximaux d'un tir réussi.")]
        [SerializeField, Min(0)] private int maxDamage = 5;
        [Tooltip("Portée maximale, en cases (distance à vol d'oiseau entre les centres des cases).")]
        [SerializeField, Min(1f)] private float range = 20f;
        [Tooltip("Chance qu'un tir réussi soit un coup critique, en pourcentage.")]
        [SerializeField, Range(0, 100)] private int criticalChance = 10;
        [Tooltip("Dégâts ajoutés par un coup critique.")]
        [SerializeField, Min(0)] private int criticalBonusDamage = 2;
        [Tooltip("Nombre de tirs avant de devoir recharger.")]
        [SerializeField, Min(1)] private int magazineSize = 4;
        [Tooltip("Munitions infinies : l'arme ne se vide jamais (lance Jaffa).")]
        [SerializeField] private bool infiniteAmmo;
        [Tooltip("Modificateur de précision propre à l'arme, en points (négatif = moins précise).")]
        [SerializeField, Range(-50, 50)] private int aimModifier;
        [Tooltip("Bonus pour toucher à courte portée, en points (0 = aucun ; négatif = malus de près, comme le fusil de précision).")]
        [SerializeField, Range(-50, 50)] private int closeRangeBonus;
        [Tooltip("Distance maximale, en cases, pour le bonus à courte portée.")]
        [SerializeField, Min(0f)] private float closeRangeCells = 6f;
        [Tooltip("Arme destructrice d'armure (lance Jaffa) : chaque dégât absorbé détruit 1 point d'armure, au lieu de 1 pour 3 dégâts.")]
        [SerializeField] private bool destroysArmor;
        [Tooltip("Zat'nik'tel (étape 38) : un premier tir réussi assomme la cible, un second la neutralise (à terre pour un soldat, éliminé pour un ennemi).")]
        [SerializeField] private bool stunsTarget;
        [Tooltip("Perturbateur (étape 47) : dégâts en plus contre les super-soldats (0 : arme ordinaire).")]
        [SerializeField, Min(0)] private int superSoldierBonus;

        [Header("Maniement (étape 132)")]
        [Tooltip("Points d'action dépensés par un tir (2 : le fusil de précision, qui prend tout le tour).")]
        [SerializeField, Range(1, 2)] private int shotCost = 1;
        [Tooltip("Cases de plus ou de moins par déplacement quand cette arme est portée.")]
        [SerializeField, Range(-3, 3)] private int movementModifier;
        [Tooltip("Lunette : le tireur voit autant de fois plus loin en visant (1 = sans lunette). La cible doit être en vue de l'escouade.")]
        [SerializeField, Range(1f, 2f)] private float sightMultiplier = 1f;

        [Header("Corps à corps (étape 38)")]
        [Tooltip("Nom de l'attaque au corps à corps avec cette arme (vide : « Coup de crosse »).")]
        [SerializeField] private string meleeName = string.Empty;
        [Tooltip("Dégâts minimaux au corps à corps (0 et 0 : valeurs par défaut, 1 à 2).")]
        [SerializeField, Min(0)] private int meleeMinDamage;
        [SerializeField, Min(0)] private int meleeMaxDamage;

        public string DisplayName => displayName;
        public WeaponCategory Category => category;

        /// <summary>Catégorie appliquée par les outils d'éditeur.</summary>
        public void SetCategory(WeaponCategory weaponCategory)
        {
            category = weaponCategory;
        }
        public int MinDamage => minDamage;
        public int MaxDamage => maxDamage;
        public float Range => range;
        public int CriticalChance => criticalChance;
        public int CriticalBonusDamage => criticalBonusDamage;
        public int MagazineSize => Mathf.Max(1, magazineSize);
        public bool InfiniteAmmo => infiniteAmmo;
        public int AimModifier => aimModifier;
        public int CloseRangeBonus => closeRangeBonus;
        public float CloseRangeCells => closeRangeCells;
        public bool DestroysArmor => destroysArmor;
        /// <summary>Points d'action dépensés par un tir : 1, ou 2 pour un fusil de précision (étape 132).</summary>
        public int ShotCost => Mathf.Max(1, shotCost);
        /// <summary>Cases de plus ou de moins par déplacement (P90 : +1, mitrailleuse : −1).</summary>
        public int MovementModifier => movementModifier;
        /// <summary>Distance de vue multipliée par la lunette quand il vise (1 : pas de lunette).</summary>
        public float SightMultiplier => Mathf.Max(1f, sightMultiplier);
        public bool StunsTarget => stunsTarget;
        /// <summary>Dégâts en plus contre un super-soldat (perturbateur, étape 47).</summary>
        public int SuperSoldierBonus => superSoldierBonus;
        /// <summary>Arme à énergie (lance, zat'nik'tel, perturbateur) : les Réplicateurs l'absorbent (étape 85).</summary>
        public bool IsEnergyWeapon => category == WeaponCategory.StaffWeapon || stunsTarget || superSoldierBonus > 0;
        public string MeleeName => meleeName;
        public int MeleeMinDamage => meleeMinDamage;
        public int MeleeMaxDamage => meleeMaxDamage;

        /// <summary>Vrai si l'arme a ses propres dégâts au corps à corps (sinon : coup de crosse par défaut).</summary>
        public bool HasMeleeDamage => meleeMaxDamage > 0;

        /// <summary>Bonus (ou malus) pour toucher selon la distance (en cases) : CloseRangeBonus jusqu'à CloseRangeCells, 0 au-delà.</summary>
        public int GetCloseRangeBonus(float distanceInCells)
        {
            return distanceInCells <= closeRangeCells + 0.01f ? closeRangeBonus : 0;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (création automatique des fichiers d'armes).</summary>
        public void Configure(string weaponName, int minimumDamage, int maximumDamage, float rangeInCells)
        {
            displayName = weaponName;
            minDamage = Mathf.Max(0, minimumDamage);
            maxDamage = Mathf.Max(minDamage, maximumDamage);
            range = Mathf.Max(1f, rangeInCells);
        }

        /// <summary>Particularités appliquées par les outils d'éditeur (armes des classes).</summary>
        public void ConfigureTraits(int magazine, int criticalChancePercent, bool infinite, int aimBonus, int closeBonus, float closeCells, int criticalBonus = 2)
        {
            criticalBonusDamage = Mathf.Max(0, criticalBonus);
            magazineSize = Mathf.Max(1, magazine);
            criticalChance = Mathf.Clamp(criticalChancePercent, 0, 100);
            infiniteAmmo = infinite;
            aimModifier = Mathf.Clamp(aimBonus, -50, 50);
            closeRangeBonus = Mathf.Clamp(closeBonus, -50, 50);
            closeRangeCells = Mathf.Max(0f, closeCells);
        }

        /// <summary>Maniement de l'arme (étape 132), appliqué par les outils d'éditeur et les tests.</summary>
        public void ConfigureHandling(int actionPointsPerShot, int movementCells, float sightFactor)
        {
            shotCost = Mathf.Clamp(actionPointsPerShot, 1, 2);
            movementModifier = Mathf.Clamp(movementCells, -3, 3);
            sightMultiplier = Mathf.Clamp(sightFactor, 1f, 2f);
        }

        /// <summary>Arme destructrice d'armure ou non (appliqué par les outils d'éditeur et les tests).</summary>
        public void SetDestroysArmor(bool destroys)
        {
            destroysArmor = destroys;
        }

        /// <summary>Arme qui assomme (zat'nik'tel), appliqué par les outils d'éditeur et les tests.</summary>
        public void SetStunsTarget(bool stuns)
        {
            stunsTarget = stuns;
        }

        /// <summary>Perturbateur : dégâts en plus contre les super-soldats (outils d'éditeur, tests).</summary>
        public void SetSuperSoldierBonus(int bonus)
        {
            superSoldierBonus = Mathf.Max(0, bonus);
        }

        /// <summary>Attaque au corps à corps de l'arme (outils d'éditeur, tests).</summary>
        public void ConfigureMelee(string attackName, int minimumDamage, int maximumDamage)
        {
            meleeName = attackName ?? string.Empty;
            meleeMinDamage = Mathf.Max(0, minimumDamage);
            meleeMaxDamage = Mathf.Max(meleeMinDamage, maximumDamage);
        }

        private void OnValidate()
        {
            maxDamage = Mathf.Max(maxDamage, minDamage);
            meleeMaxDamage = Mathf.Max(meleeMaxDamage, meleeMinDamage);
        }
    }
}
