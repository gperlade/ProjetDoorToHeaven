using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Pièce montée sur l'arme principale d'un soldat (étape 100), posée au départ de la mission par CampaignMissionBridge. Le tir et le
    /// rechargement lui demandent sa valeur ; elle ne compte pas quand l'arme de poing est en main.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitWeaponModule : MonoBehaviour
    {
        /// <summary>Pièce montée (null : aucune).</summary>
        public WeaponModuleData Data { get; private set; }

        /// <summary>Rechargements gratuits déjà faits (enregistré avec la mission).</summary>
        public int Uses { get; private set; }

        /// <summary>Monte une pièce, ou enlève celle qui y est (null).</summary>
        public static void Mount(GameObject soldier, WeaponModuleData module)
        {
            if (!soldier.TryGetComponent(out UnitWeaponModule mounted))
            {
                if (module == null)
                {
                    return;
                }
                mounted = soldier.AddComponent<UnitWeaponModule>();
            }
            mounted.Data = module;
            mounted.Uses = 0;
        }

        /// <summary>Force de cet effet pour l'arme en main (0 : pas cette pièce, ou l'arme de poing est en main).</summary>
        public static int Get(Component soldier, ModuleEffect effect)
        {
            return soldier != null && soldier.TryGetComponent(out UnitWeaponModule mounted) && mounted.Data != null && mounted.Data.Effect == effect
                && !(soldier.TryGetComponent(out UnitSidearm sidearm) && sidearm.IsInHand) ? mounted.Data.Value : 0;
        }

        /// <summary>Précision en plus à cette distance, en cases ; label reçoit le nom de la pièce.</summary>
        public static int GetAimBonus(Component soldier, float distance, out string label)
        {
            int bonus = distance > WeaponModuleData.LongRangeCells ? Get(soldier, ModuleEffect.LongRangeAim) : 0;
            label = bonus > 0 ? soldier.GetComponent<UnitWeaponModule>().Data.DisplayName : string.Empty;
            return bonus;
        }

        /// <summary>Rechargements gratuits qu'il reste au soldat.</summary>
        public static int GetFreeReloads(Component soldier)
        {
            int total = Get(soldier, ModuleEffect.FreeReload);
            return total > 0 ? Mathf.Max(0, total - soldier.GetComponent<UnitWeaponModule>().Uses) : 0;
        }

        /// <summary>Compte un rechargement gratuit. Faux s'il n'en reste pas.</summary>
        public static bool TryUseFreeReload(Component soldier)
        {
            if (GetFreeReloads(soldier) <= 0)
            {
                return false;
            }
            soldier.GetComponent<UnitWeaponModule>().Uses++;
            return true;
        }

        internal void RestoreState(int uses)
        {
            Uses = Mathf.Max(0, uses);
        }
    }
}
