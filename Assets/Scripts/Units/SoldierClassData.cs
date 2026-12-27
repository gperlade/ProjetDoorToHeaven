using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>Origine des soldats d'une classe : elle décide de la forme de leur nom et de leur nationalité.</summary>
    public enum SoldierOrigin
    {
        /// <summary>Humain de la Terre : prénom, nom et nationalité tirés au hasard.</summary>
        Earth = 0,
        /// <summary>Jaffa : un seul nom, de forme jaffa ; nationalité « Jaffa ».</summary>
        Jaffa = 1
    }

    /// <summary>
    /// Une promotion (étape 34) : améliorations automatiques propres à la classe (points de vie, précision).
    /// Les deux compétences proposées ici sont des emplacements réservés sans effet (« comp_active_soldat_1 »), utilisés
    /// seulement par une classe sans arbre de compétences (étape 37 : SkillTreeData).
    /// </summary>
    [System.Serializable]
    public struct PromotionStep
    {
        [Tooltip("Points de vie en plus à partir de ce grade.")]
        public int healthBonus;
        [Tooltip("Précision en plus à partir de ce grade (en points de pourcentage).")]
        public int aimBonus;
        [Tooltip("Compétence active proposée (identifiant).")]
        public string activeChoice;
        [Tooltip("Compétence passive proposée (identifiant).")]
        public string passiveChoice;

        public PromotionStep(int health, int aim, string active, string passive)
        {
            healthBonus = health;
            aimBonus = aim;
            activeChoice = active;
            passiveChoice = passive;
        }
    }

    /// <summary>
    /// Classe d'un soldat (GameDesign, section « Classes et compétences »), enregistrée dans un fichier de données
    /// (Assets/Data/Classes/). Modifiable dans l'Inspector. Les compétences s'y ajouteront.
    /// Création d'une nouvelle classe : clic droit dans la fenêtre Project > Create > Door to Heaven > Soldier Class.
    /// </summary>
    [CreateAssetMenu(fileName = "Class_New", menuName = "Door to Heaven/Soldier Class")]
    public sealed class SoldierClassData : ScriptableObject
    {
        [Tooltip("Nom affiché de la classe (« Soldat », « Jaffa »…).")]
        [SerializeField] private string displayName = "Soldat";
        [Tooltip("Points de vie au début de la mission.")]
        [SerializeField, Min(1)] private int maxHealth = 5;
        [Tooltip("Arme de la classe (fichier de données dans Assets/Data/Weapons/).")]
        [SerializeField] private WeaponData weapon;
        [Tooltip("Seconde arme de la classe, une arme de poing (étape 82). Vide : aucune, le joueur peut en donner une à la préparation de l'équipe.")]
        [SerializeField] private WeaponData sidearm;
        [Tooltip("Compétence active de la classe (fichier de données dans Assets/Data/Skills/), touche 6.")]
        [SerializeField] private SkillData activeSkill;
        [Tooltip("Compétence passive de la classe (fichier de données dans Assets/Data/Skills/).")]
        [SerializeField] private PassiveData passive;
        [Tooltip("Armure de départ de la classe (fichier de données dans Assets/Data/Armors/). Vide : aucune armure. Plus tard : l'équipement choisi avant la mission.")]
        [SerializeField] private ArmorData armor;
        [Tooltip("Origine des soldats de cette classe : forme du nom et nationalité tirés au hasard.")]
        [SerializeField] private SoldierOrigin origin = SoldierOrigin.Earth;
        [Tooltip("Catégories d'armes que cette classe peut porter (préparation de l'équipe, étape 31).")]
        [SerializeField] private WeaponCategory[] allowedWeaponCategories = System.Array.Empty<WeaponCategory>();
        [Tooltip("Promotions de la classe (étape 34), dans l'ordre : 2e grade, 3e grade… Améliorations (et compétences réservées sans arbre).")]
        [SerializeField] private PromotionStep[] promotions = System.Array.Empty<PromotionStep>();
        [Tooltip("Arbre de compétences de la classe (étape 37, Assets/Data/SkillTrees/). Vide : compétences réservées de l'étape 34.")]
        [SerializeField] private SkillTreeData skillTree;

        [Tooltip("Sait pirater la technologie goa'uld (canon de défense, étape 94) : le Scientifique.")]
        [SerializeField] private bool canHack;

        [Tooltip("Lit la langue des Anciens deux fois plus vite que les autres (exploration, étape 125) : l'Archéologue.")]
        [SerializeField] private bool canDecipher;

        [Tooltip("Talent pour convaincre un ennemi de se rendre (étape 139), en points de chance : le Jaffa parle aux siens, l'Archéologue connaît leur langue.")]
        [SerializeField, Range(0, 50)] private int persuasion;

        public int Persuasion => persuasion;
        public bool CanHack => canHack;
        public bool CanDecipher => canDecipher;
        public string DisplayName => displayName;
        public int MaxHealth => maxHealth;
        public WeaponData Weapon => weapon;
        public WeaponData Sidearm => sidearm;
        public SkillData ActiveSkill => activeSkill;
        public PassiveData Passive => passive;
        public ArmorData Armor => armor;
        public SoldierOrigin Origin => origin;
        public WeaponCategory[] AllowedWeaponCategories => allowedWeaponCategories;
        public PromotionStep[] Promotions => promotions;
        public SkillTreeData SkillTree => skillTree;

        /// <summary>Arbre de compétences appliqué par les outils d'éditeur.</summary>
        public void SetSkillTree(SkillTreeData tree)
        {
            skillTree = tree;
        }

        /// <summary>Promotions appliquées par les outils d'éditeur.</summary>
        public void SetPromotions(PromotionStep[] steps)
        {
            promotions = steps ?? System.Array.Empty<PromotionStep>();
        }

        /// <summary>Catégories d'armes autorisées, appliquées par les outils d'éditeur.</summary>
        public void SetAllowedWeaponCategories(WeaponCategory[] categories)
        {
            allowedWeaponCategories = categories ?? System.Array.Empty<WeaponCategory>();
        }

        /// <summary>Origine appliquée par les outils d'éditeur.</summary>
        public void SetOrigin(SoldierOrigin soldierOrigin)
        {
            origin = soldierOrigin;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (création automatique des classes).</summary>
        public void Configure(string className, int health, WeaponData classWeapon)
        {
            displayName = className;
            maxHealth = Mathf.Max(1, health);
            weapon = classWeapon;
        }

        /// <summary>Seconde arme appliquée par les outils d'éditeur (null : aucune).</summary>
        public void SetSidearm(WeaponData sidearmData)
        {
            sidearm = sidearmData;
        }

        /// <summary>Compétence active appliquée par les outils d'éditeur.</summary>
        public void SetActiveSkill(SkillData skill)
        {
            activeSkill = skill;
        }

        /// <summary>Armure de départ appliquée par les outils d'éditeur (null : aucune).</summary>
        public void SetArmor(ArmorData armorData)
        {
            armor = armorData;
        }

        /// <summary>Compétence passive appliquée par les outils d'éditeur.</summary>
        public void SetPassive(PassiveData passiveData)
        {
            passive = passiveData;
        }
    }
}
