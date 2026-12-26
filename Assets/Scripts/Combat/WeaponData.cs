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
        StaffWeapon = 3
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
        [Tooltip("Bonus pour toucher à courte portée, en points (0 = aucun).")]
        [SerializeField, Range(0, 50)] private int closeRangeBonus;
        [Tooltip("Distance maximale, en cases, pour le bonus à courte portée.")]
        [SerializeField, Min(0f)] private float closeRangeCells = 6f;
        [Tooltip("Arme destructrice d'armure (lance Jaffa) : chaque dégât absorbé détruit 1 point d'armure, au lieu de 1 pour 3 dégâts.")]
        [SerializeField] private bool destroysArmor;
        [Tooltip("Zat'nik'tel (étape 38) : un premier tir réussi assomme la cible, un second la neutralise (à terre pour un soldat, éliminé pour un ennemi).")]
        [SerializeField] private bool stunsTarget;
        [Tooltip("Perturbateur (étape 47) : dégâts en plus contre les super-soldats (0 : arme ordinaire).")]
        [SerializeField, Min(0)] private int superSoldierBonus;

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

        /// <summary>Bonus pour toucher selon la distance (en cases) : CloseRangeBonus jusqu'à CloseRangeCells, 0 au-delà.</summary>
        public int GetCloseRangeBonus(float distanceInCells)
        {
            return closeRangeBonus > 0 && distanceInCells <= closeRangeCells + 0.01f ? closeRangeBonus : 0;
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
        public void ConfigureTraits(int magazine, int criticalChancePercent, bool infinite, int aimBonus, int closeBonus, float closeCells)
        {
            magazineSize = Mathf.Max(1, magazine);
            criticalChance = Mathf.Clamp(criticalChancePercent, 0, 100);
            infiniteAmmo = infinite;
            aimModifier = Mathf.Clamp(aimBonus, -50, 50);
            closeRangeBonus = Mathf.Clamp(closeBonus, 0, 50);
            closeRangeCells = Mathf.Max(0f, closeCells);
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
