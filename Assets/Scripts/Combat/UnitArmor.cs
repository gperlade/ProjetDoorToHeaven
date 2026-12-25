using System;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Armure portée par un personnage (GameDesign, « Armures »), placée à côté de Health.
    /// Sans fichier d'armure, le personnage n'a pas d'armure (0 point). Les dégâts passent par Absorb
    /// (voir DamageRules) avant d'atteindre les points de vie.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitArmor : MonoBehaviour
    {
        [Tooltip("Armure portée. Vide : aucune armure. Pour un soldat, remplacée par l'armure de sa classe.")]
        [SerializeField] private ArmorData armor;

        private int current = -1; // -1 : pas encore abîmée, vaut Max
        private int wear;

        /// <summary>Prévient que l'armure a changé (dégâts encaissés, nouvelle armure).</summary>
        public event Action<UnitArmor> Changed;

        public ArmorData Data => armor;

        /// <summary>Points d'armure au début de la mission (compétences de l'arbre comprises, seulement avec une armure).</summary>
        public int Max => armor != null ? Mathf.Max(0, armor.ArmorPoints + Skills.UnitPerks.Get(this, Skills.PerkType.Armor)) : 0;

        /// <summary>Points d'armure restants.</summary>
        public int Current => current < 0 ? Max : Mathf.Min(current, Max);

        /// <summary>Usure accumulée par les armes classiques sur le point suivant (0 à 2).</summary>
        public int Wear => Current > 0 ? wear : 0;

        public bool HasArmor => Max > 0;
        public bool IsDamaged => HasArmor && (Current < Max || Wear > 0);

        /// <summary>
        /// Part de l'armure encore intacte, de 0 à 1, en dégâts classiques encaissables (pour la barre d'armure) :
        /// une armure de 2 points qui a absorbé 4 dégâts classiques (1 point, 1 d'usure) vaut 2/6.
        /// </summary>
        public float RemainingFraction => HasArmor
            ? (float)ArmorRules.GetClassicCapacity(Current, Wear) / ArmorRules.GetClassicCapacity(Max, 0)
            : 0f;

        /// <summary>Points d'armure d'un personnage (0 sans composant) : utilisé par l'IA pour choisir sa cible.</summary>
        public static int GetCurrent(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitArmor unitArmor) ? unitArmor.Current : 0;
        }

        /// <summary>Change d'armure (classe du soldat, équipement) : elle repart intacte.</summary>
        public void Configure(ArmorData armorData)
        {
            armor = armorData;
            current = -1;
            wear = 0;
            Changed?.Invoke(this);
        }

        /// <summary>Points enregistrés avec la mission (étape 55) ; -1 : armure intacte.</summary>
        internal int SavedPoints => current;
        internal int SavedWear => wear;

        internal void RestoreState(int points, int savedWear)
        {
            current = points;
            wear = savedWear;
            Changed?.Invoke(this);
        }

        /// <summary>Encaisse des dégâts et retourne le détail (dégâts restants pour les points de vie, dégâts absorbés).</summary>
        public ArmorHit Absorb(int damage, bool destroysArmor, bool ignoresArmor)
        {
            ArmorHit hit = ArmorRules.Apply(Current, Wear, damage, destroysArmor, ignoresArmor);
            if (hit.ArmorAfter != Current || hit.WearAfter != Wear)
            {
                current = hit.ArmorAfter;
                wear = hit.WearAfter;
                Changed?.Invoke(this);
            }
            return hit;
        }
    }
}
