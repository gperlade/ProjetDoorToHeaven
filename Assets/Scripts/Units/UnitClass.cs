using DoorToHeaven.Combat;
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
        private ArmorData equippedArmor;

        /// <summary>Classe du soldat (null si aucune).</summary>
        public SoldierClassData Data => classData;

        /// <summary>Nom de la classe, ou chaîne vide sans classe.</summary>
        public string DisplayName => classData != null ? classData.DisplayName : string.Empty;

        /// <summary>Change la classe et l'applique tout de suite (outils d'éditeur, tests).</summary>
        public void Configure(SoldierClassData data)
        {
            classData = data;
            Apply();
        }

        /// <summary>
        /// Équipement choisi à la préparation de l'équipe : arme (null = celle de la classe) et armure (null = aucune).
        /// Appliqué tout de suite, et à nouveau si Apply est rappelé.
        /// </summary>
        public void SetEquipment(WeaponData weapon, ArmorData armor)
        {
            hasEquipment = true;
            equippedWeapon = weapon;
            equippedArmor = armor;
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
                health.SetMaxHealth(classData.MaxHealth);
            }
            WeaponData weapon = hasEquipment && equippedWeapon != null ? equippedWeapon : classData.Weapon;
            if (weapon != null && TryGetComponent(out Combatant combatant))
            {
                combatant.SetWeapon(weapon);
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
