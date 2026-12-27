using System;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Seconde arme d'un soldat (étape 82, comme le pistolet de XCOM) : une arme de poing, portée en plus de l'arme principale.
    /// Passer de l'une à l'autre est gratuit (SidearmController). Chaque arme garde ses propres munitions ; l'arme de poing n'a
    /// qu'un chargeur pour la mission. L'arme en main est toujours celle du Combatant : le tir, la vigilance et les compétences la suivent.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Combatant))]
    public sealed class UnitSidearm : MonoBehaviour
    {
        private WeaponData mainWeapon;
        private WeaponData sidearm;
        private int stowedRounds = -1; // -1 : chargeur plein, comme dans UnitAmmo

        /// <summary>Prévient que le soldat a changé d'arme.</summary>
        public event Action<UnitSidearm> Changed;

        /// <summary>Vrai si l'arme de poing est en main, faux si c'est l'arme principale.</summary>
        public bool IsInHand { get; private set; }

        public bool HasSidearm => sidearm != null;

        /// <summary>L'autre arme, celle qui n'est pas en main (null sans arme de poing).</summary>
        public WeaponData Stowed => sidearm == null ? null : IsInHand ? mainWeapon : sidearm;

        /// <summary>Taille du chargeur de l'arme rangée.</summary>
        public int StowedMagazine => UnitAmmo.GetMagazine(this, Stowed);

        /// <summary>Munitions de l'arme rangée.</summary>
        public int StowedRounds => stowedRounds < 0 || IsStowedInfinite ? StowedMagazine : Mathf.Min(stowedRounds, StowedMagazine);

        public bool IsStowedInfinite => Stowed != null && Stowed.InfiniteAmmo;

        /// <summary>Reprendre une arme de poing vide n'a aucun intérêt ; l'arme principale, elle, se recharge.</summary>
        public bool CanSwap => Stowed != null && (IsInHand || StowedRounds > 0);

        /// <summary>
        /// Équipe un soldat (UnitClass) : l'arme principale est en main, les deux chargeurs sont pleins.
        /// Sans arme de poing (null), le soldat ne garde que son arme principale.
        /// </summary>
        public static void Equip(GameObject soldier, WeaponData main, WeaponData sidearm)
        {
            if (!soldier.TryGetComponent(out UnitSidearm carried))
            {
                if (sidearm == null)
                {
                    return;
                }
                carried = soldier.AddComponent<UnitSidearm>();
            }
            carried.mainWeapon = main;
            carried.sidearm = sidearm;
            carried.IsInHand = false;
            carried.stowedRounds = -1;
            if (soldier.TryGetComponent(out UnitAmmo ammo))
            {
                ammo.SetReloadable(true);
            }
            carried.Changed?.Invoke(carried);
        }

        /// <summary>
        /// Cases de plus ou de moins par déplacement à cause de l'arme principale (étape 132), même rangée dans le dos : prendre son pistolet
        /// n'allège pas une mitrailleuse.
        /// </summary>
        public static int GetMovementModifier(Component unit)
        {
            WeaponData main = unit.TryGetComponent(out UnitSidearm carried) && carried.mainWeapon != null ? carried.mainWeapon
                : unit.TryGetComponent(out Combatant combatant) ? combatant.Weapon : null;
            return main != null ? main.MovementModifier : 0;
        }

        /// <summary>Range l'arme en main et prend l'autre, avec ses munitions. Retourne false si le soldat n'a qu'une arme.</summary>
        public bool TrySwap()
        {
            if (Stowed == null)
            {
                return false;
            }
            WeaponData next = Stowed;
            IsInHand = !IsInHand;
            GetComponent<Combatant>().SetWeapon(next);
            if (TryGetComponent(out UnitAmmo ammo))
            {
                int kept = ammo.SavedRounds;
                ammo.SetReloadable(!IsInHand);
                ammo.RestoreState(stowedRounds);
                stowedRounds = kept;
            }
            Changed?.Invoke(this);
            return true;
        }

        /// <summary>Munitions de l'arme rangée, enregistrées avec la mission.</summary>
        internal int SavedStowedRounds => stowedRounds;

        /// <summary>Remet l'arme en main et les munitions de l'autre ; celles de l'arme en main sont remises ensuite par UnitAmmo.</summary>
        internal void RestoreState(bool inHand, int rounds)
        {
            if (inHand != IsInHand)
            {
                TrySwap();
            }
            stowedRounds = rounds;
            Changed?.Invoke(this);
        }
    }
}
