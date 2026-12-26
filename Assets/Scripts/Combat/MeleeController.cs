using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Corps à corps (étape 38), placé sur "Squad" : touche 9 (ou bouton CORPS À CORPS).
    /// Le soldat sélectionné frappe un ennemi sur l'une des 8 cases autour de lui (MeleeRules) : 1 point d'action,
    /// coup toujours réussi, dégâts de son arme au contact (lance jaffa) ou coup de crosse. S'il y a plusieurs ennemis
    /// au contact, le plus facile à abattre est frappé.
    /// Les ennemis utilisent la même méthode Strike (intelligence artificielle) : Unas, Goa'uld, guerriers jaffa.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class MeleeController : MonoBehaviour
    {
        private const string LogPrefix = "[MeleeController] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Grille de la scène (différence de hauteur entre les cases). Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction meleeAction;
        private IRandomSource random = new CombatRandomSource();
        private readonly List<Unit> enemies = new List<Unit>();
        private readonly List<Unit> scratchTargets = new List<Unit>();
        private readonly List<int> scratchScores = new List<int>();

        /// <summary>Prévient qu'un coup vient d'être porté (attaquant, cible, résultat : toujours réussi).</summary>
        public event Action<Unit, Unit, ShotResult> Struck;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns, GridManager grid)
        {
            turnManager = turns;
            gridManager = grid;
        }

        /// <summary>État des dés, enregistré avec la mission (étape 55).</summary>
        internal uint RandomState
        {
            get => CombatRandomSource.GetState(random);
            set => CombatRandomSource.SetState(random, value);
        }

        /// <summary>Remplace la source de hasard (tests).</summary>
        public void SetRandomSource(IRandomSource source)
        {
            random = source ?? new CombatRandomSource();
        }

        private TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        /// <summary>Vrai si le soldat sélectionné a un ennemi au contact (le bouton est alors affiché).</summary>
        public bool HasTargetInReach
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return unit != null && unit.Team == UnitTeam.Player && !unit.IsVehicle && FindTarget(unit) != null;
            }
        }

        /// <summary>Vrai si le soldat sélectionné peut frapper : tour du joueur, mode déplacement, 1 point, un ennemi au contact.</summary>
        public bool CanStrike
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return (turnManager == null || turnManager.IsPlayerTurn)
                    && modeState.Current == TacticalMode.Move
                    && unit != null && unit.Team == UnitTeam.Player && TargetFinder.IsInPlay(unit) && !unit.IsCarrying && !unit.IsVehicle
                    && unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(MeleeRules.ActionCost)
                    && !IsMoving(unit)
                    && FindTarget(unit) != null;
            }
        }

        /// <summary>Le soldat sélectionné frappe l'ennemi au contact. Retourne false si c'est impossible.</summary>
        public bool TryStrike()
        {
            if (!CanStrike)
            {
                return false;
            }
            Unit attacker = selection.SelectedUnit;
            Unit target = FindTarget(attacker);
            if (!attacker.GetComponent<UnitActionPoints>().TrySpend(MeleeRules.ActionCost))
            {
                return false;
            }
            Strike(attacker, target);
            return true;
        }

        /// <summary>
        /// Porte un coup (soldat ou ennemi) : dégâts tirés au hasard, armure de la cible, pas de bouclier ni de critique.
        /// Les points d'action sont dépensés par l'appelant. Retourne le résultat (toujours réussi).
        /// </summary>
        public ShotResult Strike(Unit attacker, Unit target)
        {
            if (attacker == null || target == null)
            {
                return default;
            }
            MeleeAttack attack = MeleeRules.GetAttack(attacker);
            int damage = MeleeRules.RollDamage(attack, random);
            var result = new ShotResult(true, damage, 0, false, 0, 0, StunOutcome.None, true);
            ArmorHit hit = DamageRules.ApplyDamage(target, damage, false, false, attacker, true);
            result = result.WithAbsorbed(hit);
            Debug.Log(LogPrefix + $"{attacker.DisplayName} frappe {target.DisplayName} ({attack.Name}) : {damage} dégât(s), "
                + $"{hit.HealthDamage} aux points de vie.", this);
            Struck?.Invoke(attacker, target, result);
            return result;
        }

        /// <summary>Ennemi du soldat à frapper : au contact, en jeu, visible ; le plus facile à abattre. Null s'il n'y en a pas.</summary>
        public Unit FindTarget(Unit attacker)
        {
            if (attacker == null || !attacker.IsPlacedOnGrid)
            {
                return null;
            }
            IReadOnlyList<Unit> candidates = attacker.Team == UnitTeam.Player ? (IReadOnlyList<Unit>)enemies : selection.Units;
            return FindTargetAmong(attacker, candidates);
        }

        /// <summary>Cible au contact parmi une liste (utilisée aussi par l'intelligence artificielle).</summary>
        public Unit FindTargetAmong(Unit attacker, IReadOnlyList<Unit> candidates)
        {
            scratchTargets.Clear();
            scratchScores.Clear();
            if (attacker == null || candidates == null)
            {
                return null;
            }
            for (int i = 0; i < candidates.Count; i++)
            {
                Unit candidate = candidates[i];
                if (candidate == null || candidate.Team == attacker.Team || !TargetFinder.IsInPlay(candidate)
                    || !MeleeRules.CanReach(Grid, attacker.GridPosition, candidate.GridPosition))
                {
                    continue;
                }
                if (attacker.Team == UnitTeam.Player && !UnitVisibility.IsVisibleToPlayer(candidate))
                {
                    continue;
                }
                int health = candidate.TryGetComponent(out Health targetHealth) ? targetHealth.Current : 0;
                scratchTargets.Add(candidate);
                scratchScores.Add(health + UnitArmor.GetCurrent(candidate));
            }
            int choice = MeleeRules.ChooseTarget(scratchScores);
            return choice >= 0 ? scratchTargets[choice] : null;
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            meleeAction = map?.FindAction("Melee");
            if (meleeAction == null)
            {
                Debug.LogWarning(LogPrefix + $"Action \"{ActionMapName}/Melee\" introuvable : la touche 9 ne fera rien (le bouton reste utilisable).", this);
            }
        }

        private void Start()
        {
            // Les ennemis sont tous dans la scène dès le départ.
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy)
                {
                    enemies.Add(unit);
                }
            }
        }

        private void OnEnable()
        {
            meleeAction?.actionMap.Enable();
        }

        private void Update()
        {
            if (meleeAction != null && meleeAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
            {
                TryStrike();
            }
        }

        private static bool IsMoving(Unit unit)
        {
            return unit.TryGetComponent(out UnitMovement movement) && movement.IsMoving;
        }
    }
}
