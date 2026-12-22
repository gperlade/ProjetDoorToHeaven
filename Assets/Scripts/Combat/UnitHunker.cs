using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// État « à l'abri » d'un soldat, placé sur chaque soldat (GameDesign, section « Couverture avancée ») :
    /// sa couverture compte un cran de plus face aux tireurs qu'elle couvre.
    /// Il se termine au début du tour suivant du joueur, ou si le soldat est éliminé.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitHunker : MonoBehaviour
    {
        [Tooltip("Gestionnaire des tours (fin de l'abri au début du tour du joueur). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private Unit unit;

        /// <summary>Prévient que l'abri a commencé ou s'est terminé.</summary>
        public event Action<UnitHunker> Changed;

        public bool IsActive { get; private set; }

        public Unit Unit => unit != null ? unit : GetComponent<Unit>();

        /// <summary>Met le soldat à l'abri. Les points d'action sont dépensés par l'appelant.</summary>
        public void Activate()
        {
            if (IsActive)
            {
                return;
            }

            IsActive = true;
            Changed?.Invoke(this);
        }

        /// <summary>Termine l'abri (début du tour du joueur, élimination).</summary>
        public void End()
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            Changed?.Invoke(this);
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
