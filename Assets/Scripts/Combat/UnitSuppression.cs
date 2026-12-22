using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// État « sous suppression » d'un personnage (GameDesign, « Classes et compétences », Tir de suppression du Jaffa) :
    /// ses tirs ont un malus pour toucher jusqu'à la fin de son prochain tour. Placé sur les gardes.
    /// L'effet est posé pendant le tour du joueur ; il se termine au début du tour suivant du joueur,
    /// c'est-à-dire après le tour du garde, ou si le personnage est éliminé.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitSuppression : MonoBehaviour, IUnitStatus
    {
        [Tooltip("Gestionnaire des tours (fin de l'effet au début du tour du joueur). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private Unit unit;

        /// <summary>Prévient que l'effet a commencé ou s'est terminé.</summary>
        public event Action<UnitSuppression> Changed;

        /// <summary>Même avertissement que Changed, pour les affichages communs à tous les états (IUnitStatus).</summary>
        public event Action<IUnitStatus> StatusChanged;

        public bool IsActive { get; private set; }

        /// <summary>Malus pour toucher de ses tirs, en points (0 hors effet).</summary>
        public int AimPenalty => IsActive ? aimPenalty : 0;

        public Unit Unit => unit != null ? unit : GetComponent<Unit>();

        /// <summary>Personnage qui a posé l'effet (le Jaffa), pour l'animation des tirs de suppression ; null s'il est inconnu.</summary>
        public Unit Source { get; private set; }

        private int aimPenalty;

        /// <summary>Malus de suppression d'un tireur (0 s'il n'en a pas, ou si l'effet est terminé).</summary>
        public static int GetPenalty(Unit shooter)
        {
            return shooter != null && shooter.TryGetComponent(out UnitSuppression suppression) ? suppression.AimPenalty : 0;
        }

        /// <summary>Pose l'effet (un nouvel effet remplace l'ancien). source : le tireur, pour l'animation.</summary>
        public void Apply(int penalty, Unit source = null)
        {
            Source = source;
            aimPenalty = Mathf.Max(0, penalty);
            bool wasActive = IsActive;
            IsActive = aimPenalty > 0;
            if (IsActive != wasActive)
            {
                Changed?.Invoke(this);
                StatusChanged?.Invoke(this);
            }
        }

        /// <summary>Termine l'effet (début du tour du joueur, élimination).</summary>
        public void End()
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            aimPenalty = 0;
            Source = null;
            Changed?.Invoke(this);
            StatusChanged?.Invoke(this);
        }

        private void Awake()
        {
            unit = GetComponent<Unit>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        private void OnEnable()
        {
            if (unit != null)
            {
                unit.Eliminated += OnEliminated;
            }
            if (turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
            }
        }

        private void OnDisable()
        {
            if (unit != null)
            {
                unit.Eliminated -= OnEliminated;
            }
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
            }
        }

        private void OnTurnStarted(int turnNumber)
        {
            End();
        }

        private void OnEliminated(Unit eliminatedUnit)
        {
            End();
        }
    }
}
