using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Tirs de réaction, placé sur "Squad" (GameDesign, section « Vigilance »). Pendant le tour ennemi :
    /// - chaque fois qu'un garde arrive sur une case de son trajet, on regarde si un soldat en vigilance surveille
    ///   cette case. Si oui, le garde s'arrête, chaque soldat concerné tire une fois (malus de tir de réaction),
    ///   puis le garde repart s'il est encore en jeu ;
    /// - juste avant le tir d'un garde, l'IA appelle ReactBeforeShot : même règle sur la case où il se trouve.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReactionFireController : MonoBehaviour
    {
        private const string LogPrefix = "[ReactionFireController] ";

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Résolution des tirs (tirage, dégâts). Si vide, il est recherché.")]
        [SerializeField] private ShotController shots;
        [Tooltip("Calques qui arrêtent la ligne de vue : relief et obstacles.")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [Tooltip("Caméra à recentrer sur le garde visé. Si vide, elle est recherchée.")]
        [SerializeField] private CameraController cameraController;
        [Tooltip("Réglages de la vigilance (malus, ouverture du cône, rythme). Si vide, valeurs par défaut.")]
        [SerializeField] private OverwatchSettings settings;

        private readonly List<UnitOverwatch> watchers = new List<UnitOverwatch>();
        private readonly List<UnitMovement> enemyMovements = new List<UnitMovement>();
        private readonly List<UnitOverwatch> triggeredWatchers = new List<UnitOverwatch>();
        private readonly ShotPrediction prediction = new ShotPrediction();

        /// <summary>
        /// Prévient qu'un soldat va faire un tir de réaction (soldat, garde, chance de toucher), juste avant le tir :
        /// l'interface affiche l'annonce pendant settings.DelayAfterAnnouncement secondes.
        /// </summary>
        public event Action<Unit, Unit, int> ReactionShotAnnounced;

        /// <summary>Vrai pendant qu'un garde est arrêté pour des tirs de réaction.</summary>
        public bool IsResolving { get; private set; }

        private bool outOfTurnReactionsAllowed;

        /// <summary>
        /// Autorise les tirs de réaction pendant le tour du joueur (déplacement gratuit des gardes à l'alerte,
        /// GameDesign « Réaction à l'alerte »). Remis à faux par EnemyAlertReaction à la fin de ce déplacement.
        /// </summary>
        public void SetOutOfTurnReactionsAllowed(bool allowed)
        {
            outOfTurnReactionsAllowed = allowed;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns, ShotController shotController, LayerMask sightBlockers,
            CameraController cameraToFocus = null, OverwatchSettings overwatchSettings = null)
        {
            cameraController = cameraToFocus;
            settings = overwatchSettings;
            gridManager = grid;
            turnManager = turns;
            shots = shotController;
            sightBlockingLayers = sightBlockers;
        }

        private void Awake()
        {
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (shots == null)
            {
                shots = FindAnyObjectByType<ShotController>();
            }
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<CameraController>();
            }
        }

        private void Start()
        {
            if (shots == null)
            {
                Debug.LogWarning(LogPrefix + "Aucun ShotController : les tirs de réaction sont désactivés.", this);
                enabled = false;
                return;
            }

            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Player && unit.TryGetComponent(out UnitOverwatch overwatch))
                {
                    watchers.Add(overwatch);
                }
                else if (unit.Team == UnitTeam.Enemy && unit.TryGetComponent(out UnitMovement movement))
                {
                    enemyMovements.Add(movement);
                    movement.CellReached += OnEnemyCellReached;
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < enemyMovements.Count; i++)
            {
                if (enemyMovements[i] != null)
                {
                    enemyMovements[i].CellReached -= OnEnemyCellReached;
                }
            }
        }

        /// <summary>
        /// À appeler par l'IA juste avant le tir d'un garde : si un soldat en vigilance surveille la case du garde,
        /// les tirs de réaction ont lieu d'abord (GameDesign, section « Vigilance »). Sinon, ne fait rien.
        /// À utiliser avec « yield return » dans une coroutine : elle se termine quand les tirs sont résolus.
        /// </summary>
        public IEnumerator ReactBeforeShot(Unit guard)
        {
            if (!CanReact(guard) || !CollectTriggeredWatchers(guard.GridPosition))
            {
                yield break;
            }

            yield return FireReactionShots(guard, guard.GridPosition);
        }

        private void OnEnemyCellReached(UnitMovement movement, GridPosition cell)
        {
            if (!CanReact(movement.Unit) || !CollectTriggeredWatchers(cell))
            {
                return;
            }

            movement.Pause();
            StartCoroutine(ResolveDuringMove(movement, cell));
        }

        /// <summary>Vrai si des tirs de réaction sont possibles maintenant sur ce garde (tour ennemi ou déplacement d'alerte, garde en jeu).</summary>
        private bool CanReact(Unit guard)
        {
            return enabled && !IsResolving && turnManager != null
                && (turnManager.Phase == TurnPhase.Enemy || (outOfTurnReactionsAllowed && turnManager.Phase == TurnPhase.Player))
                && gridManager != null && gridManager.Grid != null && TargetFinder.IsInPlay(guard);
        }

        /// <summary>
        /// Remplit triggeredWatchers avec les soldats en vigilance qui surveillent cette case.
        /// La liste est réutilisée : aucune allocation par case. Retourne vrai s'il y en a au moins un.
        /// </summary>
        private bool CollectTriggeredWatchers(GridPosition cell)
        {
            TacticalGrid grid = gridManager.Grid;
            triggeredWatchers.Clear();
            for (int i = 0; i < watchers.Count; i++)
            {
                UnitOverwatch overwatch = watchers[i];
                if (overwatch != null && overwatch.IsActive && TargetFinder.IsInPlay(overwatch.Unit) && UnitAmmo.HasAmmo(overwatch.Unit)
                    && overwatch.TryGetComponent(out Combatant combatant) && combatant.Weapon != null
                    && OverwatchRules.IsCellWatched(grid, overwatch.Unit, overwatch.Direction,
                        PassiveRules.GetOverwatchConeAngle(overwatch.Unit, Settings.ConeAngleDegrees), combatant.ShotRangeInCells,
                        cell, sightBlockingLayers))
                {
                    triggeredWatchers.Add(overwatch);
                }
            }
            return triggeredWatchers.Count > 0;
        }

        /// <summary>Garde arrêté en chemin : tirs de réaction, puis il repart s'il est encore en jeu.</summary>
        private IEnumerator ResolveDuringMove(UnitMovement movement, GridPosition cell)
        {
            Unit guard = movement.Unit;
            yield return FireReactionShots(guard, cell);

            // S'il survit, le garde termine son déplacement ; sinon son déplacement s'arrête là.
            if (movement != null)
            {
                if (TargetFinder.IsInPlay(guard))
                {
                    movement.Resume();
                }
                else
                {
                    movement.Interrupt();
                }
            }
        }

        private OverwatchSettings Settings => OverwatchSettings.OrDefault(settings);

        /// <summary>
        /// Chaque soldat de triggeredWatchers tire une fois sur le garde, l'un après l'autre :
        /// caméra recentrée sur le garde, annonce « Bravo : tir de réaction sur Garde A (40 %) », puis tir.
        /// </summary>
        private IEnumerator FireReactionShots(Unit guard, GridPosition cell)
        {
            IsResolving = true;
            OverwatchSettings currentSettings = Settings;
            if (cameraController != null)
            {
                cameraController.FocusOn(guard.transform.position);
            }
            yield return new WaitForSeconds(currentSettings.DelayAfterFocus);

            for (int i = 0; i < triggeredWatchers.Count; i++)
            {
                UnitOverwatch overwatch = triggeredWatchers[i];
                Unit soldier = overwatch != null ? overwatch.Unit : null;
                if (!TargetFinder.IsInPlay(guard))
                {
                    break; // garde déjà éliminé par un tir précédent
                }
                if (soldier == null || !overwatch.IsActive || !TargetFinder.IsInPlay(soldier)
                    || !soldier.TryGetComponent(out Combatant combatant) || gridManager.Grid == null)
                {
                    continue;
                }

                // Pendant un déplacement, le garde est arrêté sur "cell" (sa case logique est déjà sa destination) :
                // on vise donc cette case-là.
                // Discipline (passif du Soldat) : pas de malus de réaction.
                prediction.ComputeAt(gridManager.Grid, soldier, combatant, guard, cell,
                    PassiveRules.GetReactionPenalty(soldier, currentSettings.ReactionShotPenalty));
                overwatch.End(); // un seul tir de réaction par vigilance
                Debug.Log(LogPrefix + $"Tir de réaction : {soldier.DisplayName} sur {guard.DisplayName} en {cell} "
                    + $"({prediction.HitChance} %).", this);

                ReactionShotAnnounced?.Invoke(soldier, guard, prediction.HitChance);
                yield return GameSpeedRules.WaitAfterAnnouncement(currentSettings.DelayAfterAnnouncement);
                if (TargetFinder.IsInPlay(guard) && TargetFinder.IsInPlay(soldier) && shots.Fire(prediction, false))
                {
                    yield return new WaitForSeconds(currentSettings.DelayAfterShot);
                }
            }

            triggeredWatchers.Clear();
            IsResolving = false;
        }
    }
}
