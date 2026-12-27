using System;
using System.Collections;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Tireur d'élite (étape 137) : un tour sur deux, il vise un soldat lointain (UnitPreparedShot) ; au tour suivant, son tir part avant toute autre
    /// action, sauf si le soldat s'est mis hors de vue. De près ou sous suppression, il tire comme les autres.
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        private readonly ShotPrediction preparedShot = new ShotPrediction();
        private readonly ShotPrediction shownShot = new ShotPrediction();
        private bool hasFiredPreparedShot;

        /// <summary>Un tireur d'élite commence à viser un soldat : son tir partira au prochain tour ennemi.</summary>
        public event Action<Unit, Unit> AimAnnounced;

        /// <summary>Le soldat visé s'est mis hors de vue : le tir préparé est perdu.</summary>
        public event Action<Unit, Unit> AimLostAnnounced;

        /// <summary>Tir préparé au tour précédent. hasFiredPreparedShot est vrai s'il est parti : le tour du tireur est alors fini.</summary>
        private IEnumerator FirePreparedShot(TacticalGrid grid, Unit enemy, Combatant combatant, UnitActionPoints points)
        {
            hasFiredPreparedShot = false;
            if (!enemy.TryGetComponent(out UnitPreparedShot aim) || !aim.IsActive || shots == null)
            {
                yield break;
            }
            Unit soldier = aim.Target;
            if (!aim.WouldHitAt(grid, soldier.GridPosition, sightBlockingLayers) || !UnitAmmo.HasAmmo(enemy) || !points.CanSpend(combatant.ShotCost))
            {
                Debug.Log(LogPrefix + $"{enemy.DisplayName} ne voit plus {soldier.DisplayName} : son tir préparé est perdu.", enemy);
                aim.End();
                AimLostAnnounced?.Invoke(enemy, soldier);
                yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
                yield break;
            }

            RevealShooter(enemy);
            if (cameraController != null)
            {
                cameraController.FocusOn(enemy.transform.position);
            }
            yield return new WaitForSeconds(behavior.DelayAfterFocus);
            if (reactionFire != null && IsEnemyPhase)
            {
                yield return reactionFire.ReactBeforeShot(enemy); // un soldat en vigilance peut le blesser : il ne vise plus
            }
            if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy) || !aim.IsActive)
            {
                yield break;
            }
            preparedShot.SetShotBonus(UnitPreparedShot.AimBonus, 0, UnitPreparedShot.BonusLabel);
            preparedShot.Compute(grid, enemy, combatant, soldier);
            ShotAnnounced?.Invoke(enemy, soldier, preparedShot.HitChance);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            if (!IsEnemyPhase || !TargetFinder.IsInPlay(soldier))
            {
                aim.End();
                yield break;
            }
            hasFiredPreparedShot = shots.Fire(preparedShot);
            aim.End();
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }

        /// <summary>Chance de toucher du tir préparé si le soldat visé se trouvait sur cette case (−1 : le tir serait perdu). Pour l'affichage.</summary>
        internal int GetPreparedShotChance(UnitPreparedShot aim, GridPosition cell)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null || !aim.WouldHitAt(grid, cell, sightBlockingLayers) || !aim.Shooter.TryGetComponent(out Combatant combatant))
            {
                return -1;
            }
            shownShot.SetShotBonus(UnitPreparedShot.AimBonus, 0, UnitPreparedShot.BonusLabel);
            shownShot.ComputeAt(grid, aim.Shooter, combatant, aim.Target, cell, 0);
            return shownShot.HitChance;
        }

        private void RevealShooter(Unit enemy)
        {
            if (vision != null)
            {
                vision.Reveal(enemy);
            }
        }

        /// <summary>Vrai s'il a le temps de viser ce soldat : loin de lui, et sans être cloué sur place.</summary>
        private static bool CanTakeAim(TacticalGrid grid, Unit enemy, Unit soldier, bool suppressed)
        {
            Vector3 offset = grid.GetFlatCellCenter(soldier.GridPosition) - grid.GetFlatCellCenter(enemy.GridPosition);
            offset.y = 0f;
            return !suppressed && offset.magnitude > UnitPreparedShot.MinDistance * grid.CellSize;
        }

        /// <summary>Il vise : tous ses points sont dépensés. Le trait de visée le trahit, le joueur le voit donc.</summary>
        private IEnumerator TakeAim(Unit enemy, UnitActionPoints points, Unit soldier)
        {
            RevealShooter(enemy);
            points.SpendAll();
            UnitPreparedShot.GetOrAdd(enemy).Begin(soldier);
            Debug.Log(LogPrefix + $"{enemy.DisplayName} vise {soldier.DisplayName} : il tirera au prochain tour ennemi.", enemy);
            AimAnnounced?.Invoke(enemy, soldier);
            if (cameraController != null)
            {
                cameraController.FocusOn(soldier.transform.position);
            }
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
        }
    }
}
