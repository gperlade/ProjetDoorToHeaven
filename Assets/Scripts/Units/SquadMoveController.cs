using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Units
{
    /// <summary>Pourquoi le déplacement de groupe n'est pas possible.</summary>
    public enum SquadMoveBlock { None, NotYourTurn, EnemyInView, NobodyCanMove }

    /// <summary>
    /// Déplacement de groupe (étape 136), à côté de UnitMoveController : tant qu'aucun ennemi n'est en vue, un clic droit envoie toute l'escouade
    /// autour de la case visée (SquadMovePlanner). Les soldats partent l'un après l'autre, au pas de course ; un ennemi qui apparaît ou l'alerte
    /// arrêtent ceux qui ne sont pas partis. Chaque trajet coûte les mêmes points, et suit les mêmes règles, qu'un déplacement ordinaire.
    /// Créé au début de la mission par SquadOrdersHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SquadMoveController : MonoBehaviour, ITurnEndBlocker
    {
        private const string LogPrefix = "[SquadMoveController] ";
        private const string ActionName = "Tactical/GroupMove";
        /// <summary>Vitesse des soldats : ils se suivent, l'attente serait longue au pas ordinaire.</summary>
        public const float GroupSpeed = 1.7f;

        private readonly SquadMovePlanner planner = new SquadMovePlanner();
        private readonly List<Unit> waiting = new List<Unit>();
        private readonly List<GridPosition> path = new List<GridPosition>();
        private UnitMoveController moves;
        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private TurnManager turns;
        private SquadVision vision;
        private EnemyAwareness awareness;
        private InputAction toggleAction;
        private InputAction moveOrderAction;
        private UnitMovement runner;
        private GridPosition target;
        private bool hasTarget;
        private bool wasConcealed;
        private bool wasAlerted;
        private bool hasSeenEnemy;
        private bool resumesNextTurn;
        private bool membersDirty;

        /// <summary>Prévient que le mode, ou la place prévue des soldats, a changé.</summary>
        public event Action Changed;

        /// <summary>Le clic droit commande toute l'escouade.</summary>
        public bool IsActive { get; private set; }

        /// <summary>L'escouade est en train d'avancer.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Soldats et cases prévues (HasOrder) pour la case survolée.</summary>
        public IReadOnlyList<SquadMovePlanner.Member> Plan => planner.Members;

        /// <summary>Vrai si au moins un soldat ira quelque part.</summary>
        public bool HasPlan { get; private set; }

        bool ITurnEndBlocker.IsBlockingTurnEnd => IsRunning;

        public static SquadMoveController Create(UnitMoveController moveController, TurnManager turnManager)
        {
            var group = moveController.gameObject.AddComponent<SquadMoveController>();
            group.moves = moveController;
            group.turns = turnManager;
            group.selection = moveController.GetComponent<UnitSelectionController>();
            group.modeState = moveController.GetComponent<TacticalModeState>();
            group.vision = FindAnyObjectByType<SquadVision>();
            group.awareness = FindAnyObjectByType<EnemyAwareness>();
            group.toggleAction = InputSystem.actions != null ? InputSystem.actions.FindAction(ActionName) : null;
            group.moveOrderAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Tactical/MoveOrder") : null;
            turnManager.RegisterBlocker(group);
            turnManager.PhaseChanged += group.OnPhaseChanged;
            return group;
        }

        private void OnDestroy()
        {
            if (turns != null)
            {
                turns.UnregisterBlocker(this);
                turns.PhaseChanged -= OnPhaseChanged;
            }
            SetRunner(null);
        }

        /// <summary>Ce qui empêche le déplacement de groupe en ce moment.</summary>
        public SquadMoveBlock GetBlock()
        {
            if (turns == null || !turns.IsPlayerTurn || turns.IsRestoring)
            {
                return SquadMoveBlock.NotYourTurn;
            }
            if (IsEnemyInView())
            {
                return SquadMoveBlock.EnemyInView;
            }
            foreach (Unit soldier in selection.Units)
            {
                if (CanMove(soldier))
                {
                    return SquadMoveBlock.None;
                }
            }
            return SquadMoveBlock.NobodyCanMove;
        }

        private bool IsEnemyInView()
        {
            if (vision == null)
            {
                return false;
            }
            foreach (UnitVisibility visibility in vision.Enemies)
            {
                if (visibility != null && visibility.IsVisible && TargetFinder.IsInPlay(visibility.Unit) && !visibility.Unit.IsHacked)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool CanMove(Unit soldier)
        {
            return TargetFinder.IsInPlay(soldier) && !soldier.IsDowned && !UnitStun.IsStunned(soldier) && UnitSuppression.GetPenalty(soldier) <= 0
                && soldier.TryGetComponent(out UnitActionPoints points) && points.Current > 0 && soldier.TryGetComponent(out UnitMovement _);
        }

        /// <summary>Commence ou arrête (bouton, touche). Retourne vrai si le mode est actif ensuite.</summary>
        public bool Toggle()
        {
            if (IsActive)
            {
                Stop(false);
                return false;
            }
            if (GetBlock() != SquadMoveBlock.None || moves.IsAnyUnitMoving || (modeState != null && modeState.Current != TacticalMode.Move))
            {
                return false;
            }
            IsActive = true;
            resumesNextTurn = false;
            membersDirty = true;
            moves.SetGroupMove(true);
            Changed?.Invoke();
            return true;
        }

        /// <summary>resumes : le mode reviendra au prochain tour (plus de points, ou fin du tour), sauf si le joueur l'a arrêté lui-même.</summary>
        private void Stop(bool resumes)
        {
            bool wasActive = IsActive;
            IsActive = false;
            IsRunning = false;
            resumesNextTurn = resumes;
            waiting.Clear();
            SetRunner(null);
            HasPlan = false;
            hasTarget = false;
            moves.SetGroupMove(false);
            if (wasActive)
            {
                Changed?.Invoke();
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Player)
            {
                if (resumesNextTurn)
                {
                    Toggle();
                }
            }
            else if (IsActive)
            {
                Stop(phase == TurnPhase.Enemy);
            }
        }

        private void Update()
        {
            bool wasPressed = toggleAction != null && toggleAction.WasPressedThisFrame() && (modeState == null || !modeState.ChangedThisFrame);
            if (!IsActive)
            {
                if (wasPressed)
                {
                    Toggle();
                }
                return;
            }
            bool escaped = !UiEscape.ConsumedThisFrame && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame
                && (modeState == null || modeState.Current == TacticalMode.Move && !modeState.ChangedThisFrame);
            if (escaped)
            {
                UiEscape.Consume();
            }
            if (wasPressed || escaped)
            {
                Stop(false);
                return;
            }
            if (IsRunning)
            {
                Continue();
                return;
            }
            SquadMoveBlock block = GetBlock();
            if (block != SquadMoveBlock.None)
            {
                Stop(block == SquadMoveBlock.NobodyCanMove);
                return;
            }
            if ((modeState != null && modeState.Current != TacticalMode.Move) || moves.IsAnyUnitMoving)
            {
                SetTarget(false, default); // une visée ou une vigilance en cours : les places reviendront après
                membersDirty = true;
                return;
            }
            SetTarget(moves.TryGetPointedCell(out GridPosition cell), cell);
            if (HasPlan && moveOrderAction != null && moveOrderAction.WasPressedThisFrame() && !UiPointerGuard.IsPointerOverUi()
                && (modeState == null || !modeState.ChangedThisFrame))
            {
                Go(target);
            }
        }

        private void SetTarget(bool isPointed, GridPosition cell)
        {
            if (!membersDirty && isPointed == hasTarget && (!isPointed || cell == target))
            {
                return;
            }
            hasTarget = isPointed;
            target = cell;
            if (isPointed)
            {
                Prepare(cell, null);
            }
            else
            {
                HasPlan = false;
            }
            Changed?.Invoke();
        }

        /// <summary>Calcule la place de chacun (only : de ceux qui attendent encore leur tour).</summary>
        private void Prepare(GridPosition cell, List<Unit> only)
        {
            if (membersDirty || only != null)
            {
                membersDirty = false;
                planner.Clear(moves.Grid);
                foreach (Unit soldier in selection.Units)
                {
                    if (CanMove(soldier) && (only == null || only.Contains(soldier)))
                    {
                        planner.Add(soldier, soldier.GridPosition, soldier.GetComponent<UnitMovement>().MovementRange,
                            soldier.GetComponent<UnitActionPoints>().Current, soldier.IsVehicle);
                    }
                    else if (TargetFinder.IsInPlay(soldier))
                    {
                        planner.AddStanding(soldier.GridPosition);
                    }
                }
            }
            HasPlan = planner.Plan(cell) > 0;
        }

        /// <summary>Envoie l'escouade autour de cette case. Retourne false si personne n'a où aller.</summary>
        internal bool Go(GridPosition cell)
        {
            if (!IsActive || IsRunning)
            {
                return false;
            }
            waiting.Clear();
            foreach (Unit soldier in selection.Units)
            {
                if (CanMove(soldier))
                {
                    waiting.Add(soldier);
                }
            }
            target = cell;
            wasConcealed = awareness != null && awareness.IsSquadConcealed;
            wasAlerted = awareness != null && awareness.IsAlerted;
            hasSeenEnemy = false;
            IsRunning = true;
            Continue();
            return IsRunning;
        }

        /// <summary>Le précédent est arrivé : le suivant part, si rien n'a changé.</summary>
        private void Continue()
        {
            hasSeenEnemy |= IsEnemyInView(); // même entrevu en chemin, puis caché par un mur à l'arrivée
            if (moves.IsAnyUnitMoving)
            {
                return;
            }
            SetRunner(null);
            bool isInterrupted = hasSeenEnemy || !turns.IsPlayerTurn || (modeState != null && modeState.Current != TacticalMode.Move)
                || (awareness != null && (awareness.IsSquadConcealed != wasConcealed || awareness.IsAlerted != wasAlerted));
            if (isInterrupted)
            {
                Debug.Log(LogPrefix + "Déplacement de groupe interrompu.", this);
                Stop(false);
                return;
            }
            // Les places sont recalculées à chaque départ : ceux qui sont arrivés ne bouchent plus le passage au même endroit.
            Prepare(target, waiting);
            SquadMovePlanner.Member next = planner.First;
            if (next != null && Send(next))
            {
                waiting.Remove(next.Unit);
                Changed?.Invoke();
                return;
            }
            IsRunning = false;
            waiting.Clear();
            membersDirty = true;
            hasTarget = false;
            HasPlan = false;
            Changed?.Invoke();
        }

        private bool Send(SquadMovePlanner.Member member)
        {
            var movement = member.Unit.GetComponent<UnitMovement>();
            var points = member.Unit.GetComponent<UnitActionPoints>();
            if (!points.CanSpend(member.ActionCost) || !SquadMovePlanner.TryGetPath(member, path) || !movement.StartMove(path, true))
            {
                return false;
            }
            points.TrySpend(member.ActionCost);
            SetRunner(movement);
            return true;
        }

        private void SetRunner(UnitMovement movement)
        {
            if (runner != null)
            {
                runner.SpeedFactor = 1f;
            }
            runner = movement;
            if (runner != null)
            {
                runner.SpeedFactor = GroupSpeed;
            }
        }
    }
}
