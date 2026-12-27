using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Leurre holographique pendant le tour ennemi (étape 90), comme la balise mimétique de XCOM 2 : un ennemi armé à distance qui voit un
    /// leurre à portée lui tire dessus, avant tout autre choix. Les ennemis de corps à corps, l'Ashrak et les Réplicateurs ne s'y trompent pas :
    /// leur tour passe par un autre chemin (PlayMeleeEnemy, PlayHunter).
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        /// <summary>Un ennemi va tirer sur un leurre (paramètre : lui).</summary>
        public event System.Action<Unit> DecoyShotAnnounced;

        private bool lastDecoyShotSucceeded;

        /// <summary>Leurre le plus proche que cet ennemi voit à portée de tir (null : aucun, ou chargeur vide).</summary>
        private FieldDevice FindDecoy(TacticalGrid grid, Unit enemy, Combatant combatant, int actionPoints)
        {
            FieldDevices field = FieldDevices.Active;
            if (field == null || field.Devices.Count == 0 || actionPoints < ShotController.GetShotCost(enemy) || shots == null || !UnitAmmo.HasAmmo(enemy))
            {
                return null;
            }
            return ChooseDecoy(grid, field.Devices, enemy.GridPosition, combatant.ShotRangeInCells, sightBlockingLayers);
        }

        /// <summary>Leurre le plus proche, en vue et à portée depuis cette case (public pour les tests).</summary>
        public static FieldDevice ChooseDecoy(TacticalGrid grid, IReadOnlyList<FieldDevice> devices, GridPosition from, float rangeInCells, LayerMask sightBlockers)
        {
            FieldDevice best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < devices.Count; i++)
            {
                FieldDevice device = devices[i];
                if (device.Kind != FieldDeviceKind.Decoy || device.Power <= 0
                    || !TargetFinder.CanSeeFrom(grid, from, device.Cell, rangeInCells, sightBlockers))
                {
                    continue;
                }
                float distance = (grid.GetFlatCellCenter(device.Cell) - grid.GetFlatCellCenter(from)).sqrMagnitude;
                if (distance < bestDistance)
                {
                    best = device;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private IEnumerator ShootDecoy(Unit enemy, FieldDevice decoy, bool focusCamera)
        {
            lastDecoyShotSucceeded = false;
            if (vision != null)
            {
                vision.Reveal(enemy); // brouillard de guerre : il se trahit, comme pour tout tir
            }
            if (focusCamera && cameraController != null)
            {
                cameraController.FocusOn(enemy.transform.position);
                yield return new WaitForSeconds(behavior.DelayAfterFocus);
            }
            if (reactionFire != null)
            {
                yield return reactionFire.ReactBeforeShot(enemy); // les soldats en vigilance réagissent d'abord
            }
            if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
            {
                yield break;
            }
            DecoyShotAnnounced?.Invoke(enemy);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            if (!IsEnemyPhase || !shots.FireAtDecoy(enemy, decoy))
            {
                yield break;
            }
            lastDecoyShotSucceeded = true;
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }
    }
}
