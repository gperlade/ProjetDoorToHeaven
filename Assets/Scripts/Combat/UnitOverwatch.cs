using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Vigilance d'un personnage, placée sur chaque soldat et, depuis l'étape 42, sur chaque ennemi.
    /// Active : il surveille un cône (Direction) et tirera une fois sur le premier adversaire qui s'y déplace.
    /// Elle se termine après ce tir de réaction, ou au plus tard au début du tour suivant de son camp.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitOverwatch : MonoBehaviour, IUnitStatus
    {
        private const string LogPrefix = "[UnitOverwatch] ";

        [Tooltip("Gestionnaire des tours (fin de la vigilance au début du tour du joueur). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private Unit unit;

        /// <summary>Prévient que la vigilance a commencé ou s'est terminée.</summary>
        public event Action<UnitOverwatch> Changed;

        /// <summary>Même avertissement que Changed, pour les affichages communs à tous les états (IUnitStatus).</summary>
        public event Action<IUnitStatus> StatusChanged;

        public bool IsActive { get; private set; }

        /// <summary>Direction surveillée, à plat et normalisée (valable seulement si IsActive).</summary>
        public Vector3 Direction { get; private set; }

        public Unit Unit => unit != null ? unit : GetComponent<Unit>();

        /// <summary>Active la vigilance dans une direction. Les points d'action sont dépensés par l'appelant.</summary>
        public void Activate(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                Debug.LogWarning(LogPrefix + "Direction de vigilance nulle : ignorée.", this);
                return;
            }

            Direction = direction.normalized;
            IsActive = true;
            Changed?.Invoke(this);
            StatusChanged?.Invoke(this);
        }

        /// <summary>Termine la vigilance (après le tir de réaction, ou au début du tour du joueur).</summary>
        public void End()
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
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
                unit.DownedChanged += OnDownedChanged;
            }
            if (turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (unit != null)
            {
                unit.Eliminated -= OnEliminated;
                unit.DownedChanged -= OnDownedChanged;
            }
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        private void OnTurnStarted(int turnNumber)
        {
            if (Unit == null || Unit.Team != UnitTeam.Enemy)
            {
                End();
            }
        }

        /// <summary>Étape 42 : l'état d'un ennemi dure pendant le tour du joueur et se termine au début du tour ennemi.</summary>
        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Enemy && Unit != null && Unit.Team == UnitTeam.Enemy)
            {
                End();
            }
        }

        /// <summary>Un soldat à terre (étape 33) ne garde ni sa vigilance ni son abri.</summary>
        private void OnDownedChanged(Unit changed)
        {
            if (changed.IsDowned)
            {
                OnEliminated(changed);
            }
        }

        private void OnEliminated(Unit eliminatedUnit)
        {
            End(); // un soldat éliminé ne surveille plus rien
        }
    }
}
