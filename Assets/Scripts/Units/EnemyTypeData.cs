using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Type d'ennemi (étape 38) : Guerrier jaffa, Officier jaffa, Garde au zat, Unas, Goa'uld, Super-soldat…
    /// Un fichier par type dans Assets/Data/Enemies/ (EnemyType_*.asset), choisi pour chaque lettre du plan de carte
    /// (section [TYPES]). Toutes les valeurs se modifient dans l'Inspector.
    /// Inspiré des peuples et des créatures de la série, sans aucun personnage de la série.
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyType_New", menuName = "Door to Heaven/Enemy Type")]
    public sealed class EnemyTypeData : ScriptableObject
    {
        [Tooltip("Identifiant utilisé dans le plan de carte (section [TYPES]) : jaffa, officier, zat, unas, goauld, kull…")]
        [SerializeField] private string key = "jaffa";
        [SerializeField] private string displayName = "Guerrier jaffa";
        [TextArea(2, 4)]
        [SerializeField] private string description = string.Empty;

        [Tooltip("Personnage unique (Montu, étape 48) : son nom est affiché sans lettre.")]
        [SerializeField] private bool unique;

        [Header("Apparence")]
        [Tooltip("Modèle 3D humanoïde du type (fichier FBX dans Assets/Art/Characters, étape 39). "
            + "Vide : modèle du garde, avec la teinte ci-dessous.")]
        [SerializeField] private GameObject model;
        [Tooltip("Teinte provisoire du modèle du garde (blanc : aucune). Ignorée quand le type a son propre modèle.")]
        [SerializeField] private Color tint = Color.white;
        [Tooltip("Taille du modèle (1 = 1,80 m).")]
        [SerializeField, Range(0.5f, 2f)] private float modelScale = 1f;

        [Header("Caractéristiques")]
        [SerializeField, Min(1)] private int maxHealth = 5;
        [SerializeField, Range(0, 100)] private int aim = 55;
        [Tooltip("Arme à distance (vide : aucune, il ne combat qu'au corps à corps).")]
        [SerializeField] private WeaponData weapon;
        [SerializeField] private ArmorData armor;
        [Tooltip("Emporte une grenade.")]
        [SerializeField] private bool carriesGrenade = true;
        [Tooltip("Cases parcourues avec une action de déplacement.")]
        [SerializeField, Min(1)] private int movementRange = 7;

        [Header("Corps à corps")]
        [Tooltip("Nom de son attaque au contact (vide : celle de son arme, ou un coup de crosse).")]
        [SerializeField] private string meleeName = string.Empty;
        [SerializeField, Min(0)] private int meleeMinDamage;
        [SerializeField, Min(0)] private int meleeMaxDamage;

        [Header("Comportement et capacités")]
        [Tooltip("Cherche à se mettre à couvert (faux : il avance et tire à découvert, comme un super-soldat).")]
        [SerializeField] private bool seeksCover = true;
        [Tooltip("Ne peut pas être assommé par un zat'nik'tel.")]
        [SerializeField] private bool immuneToStun;
        [Tooltip("Les armes à énergie (lances, zat'nik'tel, perturbateur) ne lui font rien (Réplicateurs, étape 85).")]
        [SerializeField] private bool immuneToEnergy;
        [Tooltip("Le détruire d'un tir rend le point d'action du tireur (essaim de Réplicateurs, étape 85). "
            + "Deux de ces ennemis comptent pour un seul dans l'expérience gagnée.")]
        [SerializeField] private bool swarm;
        [Tooltip("Corps provisoire fait de blocs de métal, à la place du modèle humanoïde (étape 85).")]
        [SerializeField] private bool blockBody;
        [Tooltip("Porte un camouflage (Ashrak, étape 89) : invisible à plus de quelques cases, il traque un soldat et frappe au contact.")]
        [SerializeField] private bool cloaked;
        [Tooltip("Fixé au sol (canon de défense, étape 94) : il ne se déplace jamais, tire une fois par tour puis surveille. Le Scientifique peut "
            + "le pirater.")]
        [SerializeField] private bool stationary;
        [Tooltip("Tireur d'élite (étape 137) : de loin, il vise un soldat pendant un tour, et tire au suivant si le soldat est toujours en vue.")]
        [SerializeField] private bool takesAim;
        [Tooltip("Peut déposer les armes quand un soldat l'y invite (étape 139) : les Jaffa.")]
        [SerializeField] private bool canSurrender;
        [Tooltip("Dévotion à son dieu : retirée des chances qu'il se rende (garde d'élite, officier).")]
        [SerializeField, Range(0, 100)] private int loyalty;
        [Tooltip("Humain de la Terre (Trust, étape 145) : un Jaffa ou un archéologue ne sait pas mieux qu'un autre lui parler.")]
        [SerializeField] private bool human;
        [Tooltip("Bonus de précision donné aux autres ennemis proches (officier). 0 : aucun.")]
        [SerializeField, Range(0, 50)] private int auraAimBonus;
        [Tooltip("Distance de ce bonus, en cases (diagonales comprises).")]
        [SerializeField, Min(0)] private int auraRadius = 6;
        [Tooltip("Points du bouclier personnel (Goa'uld). 0 : aucun.")]
        [SerializeField, Min(0)] private int energyShield;
        [Tooltip("Points de vie rendus au début de chaque tour ennemi, s'il est blessé (Goa'uld infiltré, étape 112). 0 : aucun.")]
        [SerializeField, Min(0)] private int regeneration;

        [Tooltip("Compétences (étape 42) : Désignation, Tir de suppression ou Onde de choc. Vide : aucune.")]
        [SerializeField] private SkillData[] skills = Array.Empty<SkillData>();

        [Header("Récompense")]
        [Tooltip("Arme récupérée à l'armurerie après une victoire, pour chaque ennemi de ce type éliminé (vide : rien).")]
        [SerializeField] private WeaponData recoveredWeapon;
        [Tooltip("Naquadah récupéré sur chaque ennemi de ce type éliminé, zone sécurisée (étape 46).")]
        [SerializeField, Min(0)] private int naquadah = 1;
        [Tooltip("Trinium récupéré sur chaque ennemi de ce type éliminé, zone sécurisée (étape 46).")]
        [SerializeField, Min(0)] private int trinium = 1;

        public string Key => key;

        /// <summary>Clé du super-soldat (cible du perturbateur, étape 47).</summary>
        public const string SuperSoldierKey = "kull";
        public string DisplayName => displayName;
        public string Description => description;
        public bool IsUnique => unique;
        public Color Tint => tint;
        public float ModelScale => modelScale;
        public GameObject Model => model;

        /// <summary>Vrai si le type a son propre modèle 3D (sinon : modèle du garde teinté).</summary>
        public bool HasOwnModel => model != null;
        public int MaxHealth => maxHealth;
        public int Aim => aim;
        public WeaponData Weapon => weapon;
        public ArmorData Armor => armor;
        public bool CarriesGrenade => carriesGrenade;
        public int MovementRange => movementRange;
        public string MeleeName => meleeName;
        public int MeleeMinDamage => meleeMinDamage;
        public int MeleeMaxDamage => meleeMaxDamage;
        public bool SeeksCover => seeksCover;
        public bool ImmuneToStun => immuneToStun;
        public bool ImmuneToEnergy => immuneToEnergy;
        /// <summary>Ennemi fragile et nombreux : un tir qui le détruit est gratuit.</summary>
        public bool IsSwarm => swarm;
        public bool HasBlockBody => blockBody;
        /// <summary>Invisible, sauf de près ou quand il vient de frapper (UnitCloak).</summary>
        public bool IsCloaked => cloaked;
        /// <summary>Fixé au sol : canon de défense (étape 94).</summary>
        public bool IsStationary => stationary;
        /// <summary>Vise un tour entier avant de tirer de loin : tireur d'élite (étape 137, UnitPreparedShot).</summary>
        public bool TakesAim => takesAim;
        /// <summary>Peut se rendre (étape 139, SurrenderRules).</summary>
        public bool CanSurrender => canSurrender;
        /// <summary>Points retirés de ses chances de se rendre.</summary>
        public int Loyalty => loyalty;
        /// <summary>Humain de la Terre, avec nos armes (étape 145).</summary>
        public bool IsHuman => human;
        public int AuraAimBonus => auraAimBonus;
        public int AuraRadius => auraRadius;
        public int EnergyShield => energyShield;
        public int Regeneration => regeneration;
        public WeaponData RecoveredWeapon => recoveredWeapon;
        public int Naquadah => naquadah;
        public int Trinium => trinium;

        /// <summary>Matériaux récupérés sur chaque ennemi éliminé (outils d'éditeur, tests).</summary>
        public void SetMaterials(int naquadahAmount, int triniumAmount)
        {
            naquadah = Mathf.Max(0, naquadahAmount);
            trinium = Mathf.Max(0, triniumAmount);
        }

        /// <summary>Compétences du type (jamais null).</summary>
        public IReadOnlyList<SkillData> Skills => skills ?? Array.Empty<SkillData>();

        /// <summary>Vrai si le type a sa propre attaque au contact (griffes, appareil à main…).</summary>
        public bool HasMelee => meleeMaxDamage > 0;

        /// <summary>Vrai s'il n'a pas d'arme à distance : il ne combat qu'au corps à corps (Unas).</summary>
        public bool IsMeleeOnly => weapon == null;

        /// <summary>Identité (outils d'éditeur, tests).</summary>
        public void ConfigureIdentity(string typeKey, string typeName, string typeDescription, Color modelTint, float scale)
        {
            key = typeKey ?? string.Empty;
            displayName = typeName ?? string.Empty;
            description = typeDescription ?? string.Empty;
            tint = modelTint;
            modelScale = Mathf.Clamp(scale, 0.5f, 2f);
        }

        /// <summary>Personnage unique (outils d'éditeur, tests).</summary>
        public void SetUnique(bool isUnique)
        {
            unique = isUnique;
        }

        /// <summary>Modèle 3D du type (outils d'éditeur, tests).</summary>
        public void SetModel(GameObject modelAsset)
        {
            model = modelAsset;
        }

        /// <summary>Caractéristiques de combat (outils d'éditeur, tests).</summary>
        public void ConfigureStats(int health, int baseAim, WeaponData rangedWeapon, ArmorData armorData, bool grenade, int movement)
        {
            maxHealth = Mathf.Max(1, health);
            aim = Mathf.Clamp(baseAim, 0, 100);
            weapon = rangedWeapon;
            armor = armorData;
            carriesGrenade = grenade;
            movementRange = Mathf.Max(1, movement);
        }

        /// <summary>Attaque au contact propre au type (outils d'éditeur, tests).</summary>
        public void ConfigureMelee(string attackName, int minimumDamage, int maximumDamage)
        {
            meleeName = attackName ?? string.Empty;
            meleeMinDamage = Mathf.Max(0, minimumDamage);
            meleeMaxDamage = Mathf.Max(meleeMinDamage, maximumDamage);
        }

        /// <summary>Comportement et capacités (outils d'éditeur, tests).</summary>
        public void ConfigureTraits(bool coverSeeker, bool stunImmune, int aura, int radius, int shield, WeaponData reward)
        {
            seeksCover = coverSeeker;
            immuneToStun = stunImmune;
            auraAimBonus = Mathf.Clamp(aura, 0, 50);
            auraRadius = Mathf.Max(0, radius);
            energyShield = Mathf.Max(0, shield);
            recoveredWeapon = reward;
        }

        /// <summary>Réplicateurs (étape 85) : outils d'éditeur, tests.</summary>
        public void ConfigureMachine(bool energyImmune, bool swarmUnit, bool blocks)
        {
            immuneToEnergy = energyImmune;
            swarm = swarmUnit;
            blockBody = blocks;
        }

        /// <summary>Canon de défense (étape 94) : outils d'éditeur, tests.</summary>
        public void SetStationary(bool isFixed)
        {
            stationary = isFixed;
        }

        /// <summary>Tireur d'élite (étape 137) : outils d'éditeur, tests.</summary>
        public void SetTakesAim(bool aims)
        {
            takesAim = aims;
        }

        /// <summary>Reddition (étape 139) : outils d'éditeur, tests.</summary>
        public void ConfigureSurrender(bool isPossible, int devotion)
        {
            canSurrender = isPossible;
            loyalty = Mathf.Clamp(devotion, 0, 100);
        }

        /// <summary>Camouflage (étape 89) : outils d'éditeur, tests.</summary>
        public void SetCloaked(bool hasCloak)
        {
            cloaked = hasCloak;
        }

        /// <summary>Compétences du type (outils d'éditeur, tests).</summary>
        public void SetSkills(params SkillData[] typeSkills)
        {
            skills = typeSkills ?? Array.Empty<SkillData>();
        }

        private void OnValidate()
        {
            meleeMaxDamage = Mathf.Max(meleeMaxDamage, meleeMinDamage);
        }
    }
}
