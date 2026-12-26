using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Personnage assommé par un zat'nik'tel (étape 38), placé sur chaque soldat et chaque ennemi.
    /// - Au moment du tir, il perd les points d'action qui lui restent, sa vigilance et son abri.
    /// - Il perd aussi son prochain tour : au début de la phase de son camp, ses points d'action sont retirés.
    /// - À la fin de ce tour perdu, il se réveille.
    /// Un second tir de zat'nik'tel pendant qu'il est assommé le neutralise (ShotController).
    /// Les super-soldats ne peuvent pas être assommés (type d'ennemi).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitStun : MonoBehaviour, IUnitStatus
    {
        private const string LogPrefix = "[UnitStun] ";

        private TurnManager turnManager;
        private Unit unit;
        private readonly StunState state = new StunState();

        public event Action<IUnitStatus> StatusChanged;

        /// <summary>Vrai tant que le personnage est assommé (et encore en jeu).</summary>
        public bool IsActive => state.IsStunned && TargetFinder.IsInPlay(Unit);

        public Unit Unit => unit != null ? unit : unit = GetComponent<Unit>();

        /// <summary>Vrai si ce personnage est assommé.</summary>
        public static bool IsStunned(Unit target)
        {
            return target != null && target.TryGetComponent(out UnitStun stun) && stun.IsActive;
        }

        /// <summary>Vrai si ce personnage ne peut pas être assommé : par nature, ou grâce à une doublure isolante (étape 120).</summary>
        public static bool IsImmune(Unit target)
        {
            return IsImmuneByNature(target) || Skills.UnitPerks.Get(target, Skills.PerkType.StunProof) > 0;
        }

        /// <summary>Super-soldat ou machine.</summary>
        public static bool IsImmuneByNature(Unit target)
        {
            return target != null && (target.IsVehicle // étape 106
                || (target.TryGetComponent(out UnitEnemyType type) && type.Data != null && type.Data.ImmuneToStun));
        }

        /// <summary>Assomme le personnage. Retourne false s'il ne peut pas l'être (insensible, hors jeu).</summary>
        public bool TryStun()
        {
            if (IsImmune(Unit) || !TargetFinder.IsInPlay(Unit))
            {
                return false;
            }
            state.Stun();
            if (TryGetComponent(out UnitActionPoints points))
            {
                points.SpendAll();
            }
            if (TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive)
            {
                overwatch.End();
            }
            if (TryGetComponent(out UnitHunker hunker) && hunker.IsActive)
            {
                hunker.End();
            }
            Debug.Log(LogPrefix + $"{Unit.DisplayName} est assommé : il perd son prochain tour.", this);
            StatusChanged?.Invoke(this);
            return true;
        }

        /// <summary>État enregistré avec la mission (étape 55) : tour à perdre, tour en cours de perte.</summary>
        internal bool SavedPending => state.IsPending;
        internal bool SavedSkipping => state.IsSkippingPhase;

        internal void RestoreState(bool pending, bool skipping)
        {
            state.Restore(pending, skipping);
            StatusChanged?.Invoke(this);
        }

        /// <summary>Réveil immédiat (tests, soldat relevé).</summary>
        public void Clear()
        {
            if (state.Clear())
            {
                StatusChanged?.Invoke(this);
            }
        }

        /// <summary>
        /// Début de la phase d'un camp (appelé par les événements du TurnManager ; public pour les tests).
        /// Phase de son camp : le tour en attente est perdu. Phase de l'autre camp : le tour perdu est terminé, il se réveille.
        /// </summary>
        public void OnPhaseStarted(UnitTeam phaseTeam)
        {
            if (Unit == null)
            {
                return;
            }
            switch (state.OnPhaseStarted(phaseTeam == Unit.Team))
            {
                case StunPhaseEffect.LoseTurn:
                    if (TryGetComponent(out UnitActionPoints points))
                    {
                        points.SpendAll();
                    }
                    break;
                case StunPhaseEffect.WakeUp:
                    Debug.Log(LogPrefix + $"{Unit.DisplayName} reprend ses esprits.", this);
                    StatusChanged?.Invoke(this);
                    break;
            }
        }

        private void Awake()
        {
            turnManager = FindAnyObjectByType<TurnManager>();
        }

        private void OnEnable()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        // Tour du joueur : TurnStarted vient après le remplissage des points (UnitActionPoints s'abonne au même événement :
        // l'ordre n'a pas d'importance, SpendAll est rappelé à la fin de l'image).
        private void OnTurnStarted(int turnNumber)
        {
            OnPhaseStarted(UnitTeam.Player);
            if (state.IsSkippingPhase && Unit.Team == UnitTeam.Player)
            {
                pendingSpend = true;
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Enemy)
            {
                OnPhaseStarted(UnitTeam.Enemy);
            }
        }

        // Les points d'action sont remplis par le même événement TurnStarted : on les retire à nouveau juste après.
        private bool pendingSpend;

        private void LateUpdate()
        {
            if (!pendingSpend)
            {
                return;
            }
            pendingSpend = false;
            if (state.IsSkippingPhase && TryGetComponent(out UnitActionPoints points))
            {
                points.SpendAll();
            }
        }
    }
}
