using System;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Combat;
using UnityEngine;
using DoorToHeaven.Units;
using DoorToHeaven.Grid;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Objectif posé sur la carte (étape 40d) : base commune de l'artefact, du prisonnier et du générateur.
    /// Il connaît sa case, sa limite de tours, le texte à afficher, et prévient MissionController quand il est atteint ou perdu.
    /// Créé et réglé par MissionMapBuilder au lancement de la mission.
    /// </summary>
    public abstract class MissionObjective : MonoBehaviour, IMissionInteraction
    {
        protected const string LogPrefix = "[MissionObjective] ";

        private bool subscribed;

        /// <summary>Prévient que l'état a changé (l'interface se met à jour).</summary>
        public event Action Changed;

        protected MissionController Mission { get; private set; }
        protected TurnManager Turns { get; private set; }
        protected GridManager GridManager { get; private set; }
        protected ExtractionController Extraction { get; private set; }

        /// <summary>Case de l'objectif (celle de l'artefact change quand son porteur tombe).</summary>
        public GridPosition Cell { get; protected set; }

        /// <summary>Dernier tour pour atteindre l'objectif (0 : pas de limite).</summary>
        public int TurnLimit { get; private set; }

        /// <summary>Vrai tant que la limite de tours court (objectif pas encore atteint).</summary>
        public abstract bool IsTimed { get; }

        /// <summary>Tours restants, celui en cours compris (0 sans limite, ou une fois l'objectif atteint).</summary>
        public int TurnsLeft => IsTimed && TurnLimit > 0 ? Mathf.Max(0, TurnLimit - (Turns != null ? Turns.TurnNumber : 1) + 1) : 0;

        /// <summary>Consigne du moment, pour le panneau OBJECTIF.</summary>
        public abstract string Describe();

        /// <summary>Texte du repère au-dessus de l'objectif ; vide : pas de repère.</summary>
        public abstract string MarkerText { get; }

        /// <summary>Position du repère dans la scène.</summary>
        public virtual Vector3 MarkerPosition => transform.position + Vector3.up * 1.9f;

        /// <summary>Vrai si l'escouade n'a plus qu'à rentrer (objectif en main, atteint ou perdu) : la porte est alors signalée.</summary>
        public abstract bool ShouldLeave { get; }

        public abstract string Label { get; }
        public virtual int Priority => 0;

        /// <summary>Appelé par MissionMapBuilder, avant le démarrage des autres systèmes.</summary>
        public void Initialize(MissionController mission, TurnManager turns, GridManager grid, ExtractionController extraction, GridPosition cell,
            int turnLimit)
        {
            Mission = mission;
            Turns = turns;
            GridManager = grid;
            Extraction = extraction;
            Cell = cell;
            TurnLimit = Mathf.Max(0, turnLimit);
            Subscribe();
        }

        public virtual bool CanInteract(Unit unit)
        {
            return IsInReach(unit);
        }

        public abstract void Interact(Unit unit);

        /// <summary>Le délai est passé (fin du dernier tour) : l'objectif est perdu.</summary>
        protected abstract void OnTimeOut();

        /// <summary>Fin du tour du joueur n° turnNumber.</summary>
        protected virtual void OnPlayerTurnEnded(int turnNumber)
        {
        }

        /// <summary>Ce personnage est sur le point de passer la porte des étoiles.</summary>
        protected virtual void OnUnitLeaving(Unit unit)
        {
        }

        /// <summary>État de l'objectif, pour la sauvegarde en mission (étape 55). Chaque objectif complète ses propres champs.</summary>
        internal virtual void Capture(ObjectiveSnapshot saved)
        {
            saved.cell = new SavedCell(Cell);
        }

        /// <summary>Remet l'état enregistré, sans terminer ni faire échouer la mission. findUnit : personnage d'après le nom de son objet.</summary>
        internal virtual void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            NotifyChanged();
        }

        protected bool IsInReach(Unit unit)
        {
            TacticalGrid grid = GridManager != null ? GridManager.Grid : null;
            return grid != null && unit != null && unit.IsPlacedOnGrid && InteractionRules.CanReach(grid, unit.GridPosition, Cell);
        }

        /// <summary>L'objet disparaît ; sa case redevient libre (couvertures et passages relus).</summary>
        protected void RemoveFromMap()
        {
            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                part.enabled = false;
            }
            foreach (Collider part in GetComponentsInChildren<Collider>())
            {
                part.enabled = false;
            }
            if (GridManager != null)
            {
                Physics.SyncTransforms();
                GridManager.RescanCell(Cell);
            }
        }

        protected void NotifyChanged()
        {
            Changed?.Invoke();
        }

        protected virtual void OnDestroy()
        {
            if (!subscribed)
            {
                return;
            }
            if (Turns != null)
            {
                Turns.PhaseChanged -= OnPhaseChanged;
            }
            if (Extraction != null)
            {
                Extraction.UnitLeaving -= OnUnitLeaving;
            }
        }

        private void Subscribe()
        {
            if (subscribed)
            {
                return;
            }
            subscribed = true;
            if (Turns != null)
            {
                Turns.PhaseChanged += OnPhaseChanged;
            }
            if (Extraction != null)
            {
                Extraction.UnitLeaving += OnUnitLeaving;
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Enemy)
            {
                int turn = Turns.TurnNumber;
                if (IsTimed && TurnLimit > 0 && turn >= TurnLimit)
                {
                    OnTimeOut();
                }
                OnPlayerTurnEnded(turn);
            }
            NotifyChanged();
        }
    }
}
