using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Tir préparé d'un tireur d'élite (étape 137), comme celui du Chasseur de XCOM 2 : il désigne un soldat pendant son tour, et tire au début du
    /// suivant. Le joueur a donc un tour entier pour réagir. Le tir est perdu :
    /// - si le soldat a quitté sa ligne de vue (ou sa portée) au moment où il tire ;
    /// - si le tireur est blessé, assommé, mis sous suppression ou déplacé, ou si le soldat n'est plus en jeu.
    /// Ajouté au tireur la première fois qu'il vise ; joué par EnemyTurnController.Sniper, affiché par PreparedShotView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitPreparedShot : MonoBehaviour
    {
        /// <summary>Bonus de visée du tir préparé.</summary>
        public const int AimBonus = 30;
        public const string BonusLabel = "Tir préparé";
        /// <summary>Un soldat plus proche que cela, en cases : le tireur n'a plus le temps de viser.</summary>
        public const float MinDistance = 6f;

        private static readonly List<UnitPreparedShot> ActiveShots = new List<UnitPreparedShot>();

        private Unit shooter;
        private Unit target;
        private GridPosition shooterCell;
        private bool isAiming; // à part de target : au changement de scène, le soldat peut être détruit avant le tireur

        /// <summary>Un tireur vise un soldat, ou cesse de viser.</summary>
        public static event Action<UnitPreparedShot> Changed;

        /// <summary>Les tireurs qui visent un soldat en ce moment.</summary>
        public static IReadOnlyList<UnitPreparedShot> Active => ActiveShots;

        public Unit Shooter => shooter != null ? shooter : shooter = GetComponent<Unit>();

        /// <summary>Le soldat visé (null : aucun).</summary>
        public Unit Target => target;

        public bool IsActive => isAiming && target != null;

        public static UnitPreparedShot GetOrAdd(Unit unit)
        {
            return unit.TryGetComponent(out UnitPreparedShot shot) ? shot : unit.gameObject.AddComponent<UnitPreparedShot>();
        }

        /// <summary>Le tir préparé contre ce soldat (null : personne ne le vise).</summary>
        public static UnitPreparedShot FindAgainst(Unit soldier)
        {
            for (int i = 0; soldier != null && i < ActiveShots.Count; i++)
            {
                if (ActiveShots[i].target == soldier)
                {
                    return ActiveShots[i];
                }
            }
            return null;
        }

        /// <summary>Vise ce soldat, depuis la case actuelle du tireur.</summary>
        public void Begin(Unit soldier)
        {
            End();
            if (soldier == null)
            {
                return;
            }
            isAiming = true;
            target = soldier;
            shooterCell = Shooter.GridPosition;
            ActiveShots.Add(this);
            Watch(true);
            Changed?.Invoke(this);
        }

        /// <summary>Cesse de viser : le tir est parti, ou perdu.</summary>
        public void End()
        {
            if (!isAiming)
            {
                return;
            }
            isAiming = false;
            Watch(false);
            target = null;
            ActiveShots.Remove(this);
            Changed?.Invoke(this);
        }

        /// <summary>Vrai si le tir partirait contre le soldat, s'il se trouvait sur cette case : à portée et en ligne de vue, sans voile.</summary>
        public bool WouldHitAt(TacticalGrid grid, GridPosition cell, LayerMask sightBlockingLayers)
        {
            return IsActive && grid != null && Shooter.IsPlacedOnGrid && Shooter.GridPosition == shooterCell
                && Shooter.TryGetComponent(out Combatant combatant) && !UnitVeil.Hides(target, shooterCell)
                && TargetFinder.CanSeeFrom(grid, shooterCell, cell, combatant.ShotRangeInCells, sightBlockingLayers);
        }

        private void OnDisable() => End();

        private void Watch(bool on)
        {
            if (on)
            {
                Shooter.Eliminated += OnUnitChanged;
                target.Eliminated += OnUnitChanged;
                target.DownedChanged += OnUnitChanged;
                target.CaptivityChanged += OnUnitChanged;
                target.Evacuated += OnUnitChanged;
            }
            else
            {
                Shooter.Eliminated -= OnUnitChanged;
                target.Eliminated -= OnUnitChanged;
                target.DownedChanged -= OnUnitChanged;
                target.CaptivityChanged -= OnUnitChanged;
                target.Evacuated -= OnUnitChanged;
            }
            if (Shooter.TryGetComponent(out Health health))
            {
                if (on) { health.Damaged += OnDamaged; } else { health.Damaged -= OnDamaged; }
            }
            if (Shooter.TryGetComponent(out UnitStun stun))
            {
                if (on) { stun.StatusChanged += OnStatusChanged; } else { stun.StatusChanged -= OnStatusChanged; }
            }
            if (Shooter.TryGetComponent(out UnitSuppression suppression))
            {
                if (on) { suppression.StatusChanged += OnStatusChanged; } else { suppression.StatusChanged -= OnStatusChanged; }
            }
        }

        private void OnUnitChanged(Unit unit)
        {
            if (Shooter.IsEliminated || !TargetFinder.IsInPlay(target) || target.IsDowned)
            {
                End();
            }
        }

        private void OnDamaged(Health health, int amount)
        {
            if (amount > 0)
            {
                Debug.Log($"[UnitPreparedShot] {Shooter.DisplayName} est blessé : il ne vise plus {target.DisplayName}.", this);
                End();
            }
        }

        private void OnStatusChanged(IUnitStatus status)
        {
            if (status.IsActive)
            {
                End();
            }
        }
    }
}
