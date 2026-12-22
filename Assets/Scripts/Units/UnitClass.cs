using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Classe d'un soldat (Soldat, Scientifique, Jaffa, Archéologue), placée sur chaque soldat.
    /// Au démarrage, elle applique les points de vie et l'arme de sa classe : le fichier de la classe fait foi.
    /// Elle s'exécute avant les autres scripts, pour que la barre de vie et le panneau lisent déjà les bonnes valeurs.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class UnitClass : MonoBehaviour
    {
        [Tooltip("Classe du soldat (fichier de données dans Assets/Data/Classes/).")]
        [SerializeField] private SoldierClassData classData;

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

        /// <summary>Applique les points de vie, l'arme et l'armure de la classe aux composants du soldat.</summary>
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
            if (classData.Weapon != null && TryGetComponent(out Combatant combatant))
            {
                combatant.SetWeapon(classData.Weapon);
            }
            if (TryGetComponent(out UnitArmor armor))
            {
                armor.Configure(classData.Armor);
            }
        }

        private void Awake()
        {
            Apply();
        }
    }
}
