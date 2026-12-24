using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// État « sous suppression » d'un personnage (GameDesign, « Classes et compétences », Tir de suppression du Jaffa) :
    /// ses tirs ont un malus pour toucher et il ne peut pas se déplacer, jusqu'à la fin de son prochain tour.
    /// Placé sur les gardes et, depuis l'étape 42, sur les soldats (suppression des gardes d'élite).
    /// L'effet est posé pendant le tour d'un camp ; il se termine quand l'autre camp a fini de jouer. Il s'arrête aussi
    /// si le personnage est éliminé, ou si celui qui l'a posé n'est plus en état de tirer (éliminé, à terre ou assommé).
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
            WatchSource(source);
            aimPenalty = Mathf.Max(0, penalty);
            bool wasActive = IsActive;
            IsActive = aimPenalty > 0;
            if (IsActive != wasActive)
            {
                Changed?.Invoke(this);
                StatusChanged?.Invoke(this);
            }
        }

        /// <summary>Suit celui qui a posé l'effet : hors de combat, il ne maintient plus personne sous son feu.</summary>
        private void WatchSource(Unit source)
        {
            if (Source != null)
            {
                Source.Eliminated -= OnSourceChanged;
                Source.DownedChanged -= OnSourceChanged;
                if (Source.TryGetComponent(out UnitStun oldStun))
                {
                    oldStun.StatusChanged -= OnSourceStunChanged;
                }
            }
            Source = source;
            if (Source != null)
            {
                Source.Eliminated += OnSourceChanged;
                Source.DownedChanged += OnSourceChanged;
                if (Source.TryGetComponent(out UnitStun newStun))
                {
                    newStun.StatusChanged += OnSourceStunChanged;
                }
            }
        }

        private void OnSourceChanged(Unit source)
        {
            if (source == null || source.IsEliminated || source.IsDowned)
            {
                End();
            }
        }

        private void OnSourceStunChanged(IUnitStatus stun)
        {
            if (stun.IsActive)
            {
                End();
            }
        }

        /// <summary>Termine l'effet (fin du tour du personnage, élimination, tireur hors de combat).</summary>
        public void End()
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            aimPenalty = 0;
            WatchSource(null);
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
                turnManager.PhaseChanged += OnPhaseChanged;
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
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
            WatchSource(null);
        }

        private void OnTurnStarted(int turnNumber)
        {
            if (Unit != null && Unit.Team == UnitTeam.Enemy)
            {
                End(); // l'ennemi vient de jouer son tour sous suppression
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Enemy && Unit != null && Unit.Team != UnitTeam.Enemy)
            {
                End(); // le soldat vient de jouer son tour sous suppression
            }
        }

        private void OnEliminated(Unit eliminatedUnit)
        {
            End();
        }
    }
}
