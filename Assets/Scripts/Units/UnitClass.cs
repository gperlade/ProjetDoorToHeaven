using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Classe d'un soldat (Soldat, Scientifique, Jaffa, Archéologue), placée sur chaque soldat.
    /// Au démarrage, elle applique les points de vie, l'arme et l'armure de sa classe ; en campagne, l'équipement choisi
    /// à la préparation de l'équipe (SetEquipment) remplace l'arme et l'armure de la classe.
    /// Elle s'exécute avant les autres scripts, pour que la barre de vie et le panneau lisent déjà les bonnes valeurs.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class UnitClass : MonoBehaviour
    {
        [Tooltip("Classe du soldat (fichier de données dans Assets/Data/Classes/).")]
        [SerializeField] private SoldierClassData classData;

        // Équipement de campagne (étape 31) : remplace celui de la classe quand il est donné.
        private bool hasEquipment;
        private WeaponData equippedWeapon;
        private WeaponData equippedSidearm;
        private ArmorData equippedArmor;
        // Bonus du grade (étape 34).
        private int rankHealthBonus;
        private int rankAimBonus;

        /// <summary>Classe du soldat (null si aucune).</summary>
        public SoldierClassData Data => classData;

        /// <summary>Nom de la classe, ou chaîne vide sans classe.</summary>
        public string DisplayName => classData != null ? classData.DisplayName : string.Empty;

        /// <summary>Vrai si ce soldat sait pirater un canon goa'uld (Scientifique, étape 94).</summary>
        public static bool CanHack(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitClass soldier) && soldier.classData != null && soldier.classData.CanHack;
        }

        /// <summary>Vrai si ce soldat lit couramment la langue des Anciens (Archéologue, étape 125).</summary>
        public static bool CanDecipher(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitClass soldier) && soldier.classData != null && soldier.classData.CanDecipher;
        }

        /// <summary>Points ajoutés aux chances qu'un ennemi se rende à ce soldat (Jaffa, Archéologue : étape 139).</summary>
        public static int GetPersuasion(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitClass soldier) && soldier.classData != null ? soldier.classData.Persuasion : 0;
        }

        /// <summary>Change la classe et l'applique tout de suite (outils d'éditeur, tests).</summary>
        public void Configure(SoldierClassData data)
        {
            classData = data;
            Apply();
        }

        /// <summary>Bonus du grade du soldat en campagne (étape 34) : points de vie et précision en plus. Appliqué tout de suite.</summary>
        public void SetRankBonus(int healthBonus, int aimBonus)
        {
            rankHealthBonus = healthBonus;
            rankAimBonus = aimBonus;
            Apply();
        }

        /// <summary>
        /// Équipement choisi à la préparation de l'équipe : arme (null = celle de la classe), armure (null = aucune) et arme de poing
        /// (null = aucune, étape 82).
        /// Appliqué tout de suite, et à nouveau si Apply est rappelé.
        /// </summary>
        public void SetEquipment(WeaponData weapon, ArmorData armor, WeaponData sidearm = null)
        {
            hasEquipment = true;
            equippedWeapon = weapon;
            equippedArmor = armor;
            equippedSidearm = sidearm;
            Apply();
        }

        /// <summary>Applique les points de vie, l'arme et l'armure (de la classe, ou de l'équipement choisi) aux composants du soldat.</summary>
        public void Apply()
        {
            if (classData == null)
            {
                return;
            }
            if (TryGetComponent(out Health health))
            {
                health.SetMaxHealth(CampaignOptionRules.ScaleHealth(MissionConditions.Options, Mathf.Max(1, classData.MaxHealth + rankHealthBonus)));
            }
            WeaponData weapon = hasEquipment && equippedWeapon != null ? equippedWeapon : classData.Weapon;
            if (TryGetComponent(out Combatant combatant))
            {
                if (weapon != null)
                {
                    combatant.SetWeapon(weapon);
                }
                combatant.SetAimBonus(rankAimBonus);
                UnitSidearm.Equip(gameObject, combatant.Weapon, hasEquipment ? equippedSidearm : classData.Sidearm);
            }
            if (TryGetComponent(out UnitArmor armor))
            {
                armor.Configure(hasEquipment ? equippedArmor : classData.Armor);
            }
        }

        private void Awake()
        {
            Apply();
        }
    }
}
