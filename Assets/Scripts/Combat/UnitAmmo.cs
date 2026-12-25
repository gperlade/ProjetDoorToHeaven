using System;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Munitions du chargeur d'un personnage (soldat ou garde), GameDesign, section « Arsenal ».
    /// La taille du chargeur vient de l'arme (WeaponData.MagazineSize). Le personnage commence chargeur plein.
    /// Chaque tir dépense 1 munition (ShotController) ; recharger remet le chargeur plein.
    /// Arme à munitions infinies (lance Jaffa) : le chargeur n'est jamais vide, il n'y a jamais besoin de recharger.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Combatant))]
    public sealed class UnitAmmo : MonoBehaviour
    {
        // -1 : pas encore de tir, le chargeur est plein (sa taille peut encore changer si l'arme change).
        private int current = -1;
        private Combatant combatant;

        /// <summary>Prévient que le nombre de munitions a changé (tir ou rechargement).</summary>
        public event Action<UnitAmmo> Changed;

        /// <summary>Prévient que l'arme vient d'être rechargée (son, étape 54).</summary>
        public event Action<UnitAmmo> Reloaded;

        /// <summary>Taille du chargeur de l'arme (1 au minimum).</summary>
        public int Max
        {
            get
            {
                if (combatant == null)
                {
                    combatant = GetComponent<Combatant>();
                }
                // Compétences de l'arbre (étape 37) : munitions en plus.
                return combatant != null && combatant.Weapon != null
                    ? Mathf.Max(1, combatant.Weapon.MagazineSize + Skills.UnitPerks.Get(this, Skills.PerkType.Ammo))
                    : 1;
            }
        }

        /// <summary>Vrai si l'arme a des munitions infinies.</summary>
        public bool IsInfinite
        {
            get
            {
                if (combatant == null)
                {
                    combatant = GetComponent<Combatant>();
                }
                return combatant != null && combatant.Weapon != null && combatant.Weapon.InfiniteAmmo;
            }
        }

        /// <summary>Munitions restantes dans le chargeur.</summary>
        public int Current => IsInfinite || current < 0 ? Max : Mathf.Min(current, Max);

        public bool IsEmpty => Current <= 0;
        public bool IsFull => Current >= Max;

        /// <summary>
        /// Vrai si le personnage peut tirer : il a au moins une munition, ou il n'a pas de composant UnitAmmo
        /// (munitions illimitées, par exemple un ancien prefab).
        /// </summary>
        public static bool HasAmmo(Unit unit)
        {
            return unit != null && (!unit.TryGetComponent(out UnitAmmo ammo) || !ammo.IsEmpty);
        }

        /// <summary>Munitions enregistrées avec la mission (étape 55) ; -1 : chargeur encore plein.</summary>
        internal int SavedRounds => current;

        internal void RestoreState(int rounds)
        {
            current = rounds;
            Changed?.Invoke(this);
        }

        /// <summary>Dépense 1 munition. Retourne false, sans rien changer, si le chargeur est vide.</summary>
        public bool TrySpend()
        {
            if (IsInfinite)
            {
                return true; // munitions infinies : rien à décompter
            }
            if (IsEmpty)
            {
                return false;
            }

            current = Current - 1;
            Changed?.Invoke(this);
            return true;
        }

        /// <summary>Remet le chargeur plein. Les points d'action sont dépensés par l'appelant.</summary>
        public void Reload()
        {
            current = Max;
            Changed?.Invoke(this);
            Reloaded?.Invoke(this);
        }
    }
}
