using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Tirs de réaction, placé sur "Squad" (GameDesign, section « Vigilance ») :
    /// - chaque fois qu'un personnage arrive sur une case de son trajet pendant le tour de son camp, on regarde si un
    ///   adversaire en vigilance surveille cette case. Si oui, le personnage s'arrête, chaque adversaire concerné tire
    ///   une fois (malus de tir de réaction), puis le personnage repart s'il est encore en état de marcher ;
    /// - juste avant le tir d'un garde, l'IA appelle ReactBeforeShot : même règle sur la case où il se trouve.
    /// Depuis l'étape 42, les ennemis se mettent aussi en vigilance : les soldats qui se déplacent devant eux sont visés.
    /// Un soldat qui tire sans bouger ne déclenche rien (comme dans XCOM).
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
        private readonly List<UnitMovement> watchedMovements = new List<UnitMovement>();
        private readonly List<UnitOverwatch> triggeredWatchers = new List<UnitOverwatch>();
        private readonly ShotPrediction prediction = new ShotPrediction();
        private readonly ShotPrediction threatPrediction = new ShotPrediction();
        private SquadVision vision;

        /// <summary>Prévient que les tirs de réaction sur un personnage sont terminés (l'annonce peut disparaître).</summary>
        public event Action ReactionEnded;

        /// <summary>
        /// Prévient qu'un personnage va faire un tir de réaction (tireur, cible, chance de toucher), juste avant le tir :
        /// l'interface affiche l'annonce pendant settings.DelayAfterAnnouncement secondes.
        /// </summary>
        public event Action<Unit, Unit, int> ReactionShotAnnounced;

        /// <summary>Vrai pendant qu'un personnage est arrêté pour des tirs de réaction.</summary>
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
            vision = FindAnyObjectByType<SquadVision>(); // facultatif : sans lui, pas de brouillard de guerre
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
                if (unit.TryGetComponent(out UnitOverwatch overwatch))
                {
                    watchers.Add(overwatch);
                }
                if (unit.TryGetComponent(out UnitMovement movement))
                {
                    watchedMovements.Add(movement);
                    movement.CellReached += OnCellReached;
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < watchedMovements.Count; i++)
            {
                if (watchedMovements[i] != null)
                {
                    watchedMovements[i].CellReached -= OnCellReached;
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
            if (!CanReact(guard) || !CollectTriggeredWatchers(guard, guard.GridPosition))
            {
                yield break;
            }

            yield return FireReactionShots(guard, guard.GridPosition);
        }

        private void OnCellReached(UnitMovement movement, GridPosition cell)
        {
            if (!CanReact(movement.Unit) || !CollectTriggeredWatchers(movement.Unit, cell))
            {
                return;
            }

            movement.Pause();
            StartCoroutine(ResolveDuringMove(movement, cell));
        }

        /// <summary>
        /// Vrai si des tirs de réaction sont possibles maintenant sur ce personnage : il est en jeu et c'est le tour de son camp
        /// (ou, pour un garde, le déplacement d'alerte pendant le tour du joueur).
        /// </summary>
        private bool CanReact(Unit target)
        {
            if (!enabled || IsResolving || turnManager == null || gridManager == null || gridManager.Grid == null || !TargetFinder.IsInPlay(target))
            {
                return false;
            }
            if (target.Team != UnitTeam.Enemy)
            {
                return turnManager.Phase == TurnPhase.Player;
            }
            return turnManager.Phase == TurnPhase.Enemy || (outOfTurnReactionsAllowed && turnManager.Phase == TurnPhase.Player);
        }

        /// <summary>
        /// Remplit triggeredWatchers avec les adversaires en vigilance qui surveillent cette case.
        /// La liste est réutilisée : aucune allocation par case. Retourne vrai s'il y en a au moins un.
        /// </summary>
        private bool CollectTriggeredWatchers(Unit target, GridPosition cell)
        {
            TacticalGrid grid = gridManager.Grid;
            triggeredWatchers.Clear();
            if (UnitCloak.IsCloaked(target) && (vision == null || !vision.IsCloakPierced(cell)))
            {
                return false; // étape 89 : personne ne voit passer un Ashrak camouflé, sauf de près
            }
            for (int i = 0; i < watchers.Count; i++)
            {
                if (WouldReact(watchers[i], target, grid, cell))
                {
                    triggeredWatchers.Add(watchers[i]);
                }
            }
            return triggeredWatchers.Count > 0;
        }

        /// <summary>Vrai si ce personnage en vigilance tirerait sur la cible quand elle arrive sur cette case.</summary>
        private bool WouldReact(UnitOverwatch overwatch, Unit target, TacticalGrid grid, GridPosition cell)
        {
            return overwatch != null && overwatch.IsActive && overwatch.Unit.Team != target.Team && TargetFinder.IsInPlay(overwatch.Unit) && UnitAmmo.HasAmmo(overwatch.Unit)
                && overwatch.TryGetComponent(out Combatant combatant) && combatant.Weapon != null
                && !UnitVeil.Hides(target, cell, overwatch.Unit.GridPosition) // étape 118
                && !UnitEnemyType.AbsorbsWeapon(target, combatant.Weapon) // étape 85 : il garde sa vigilance pour une cible qu'il peut blesser
                && OverwatchRules.IsCellWatched(grid, overwatch.Unit, overwatch.Direction,
                    PassiveRules.GetOverwatchConeAngle(overwatch.Unit, Settings.ConeAngleDegrees), combatant.WatchRangeInCells,
                    cell, sightBlockingLayers);
        }

        /// <summary>
        /// Tirs de réaction que ce trajet déclencherait (étape 101) : au plus un par ennemi, sur la première case qu'il surveille. Les ennemis
        /// que le joueur ne voit pas n'y sont pas : l'avertissement ne les trahit jamais.
        /// </summary>
        public void CollectThreats(Unit unit, IReadOnlyList<GridPosition> path, List<ReactionThreat> results)
        {
            results.Clear();
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (!enabled || grid == null || unit == null || path == null)
            {
                return;
            }
            foreach (UnitOverwatch overwatch in watchers)
            {
                if (overwatch == null || !overwatch.IsActive || !UnitVisibility.IsVisibleToPlayer(overwatch))
                {
                    continue;
                }
                for (int i = 1; i < path.Count; i++)
                {
                    if (WouldReact(overwatch, unit, grid, path[i]))
                    {
                        threatPrediction.ComputeAt(grid, overwatch.Unit, overwatch.GetComponent<Combatant>(), unit, path[i],
                            PassiveRules.GetReactionPenalty(overwatch.Unit, Settings.ReactionShotPenalty));
                        results.Add(new ReactionThreat(overwatch.Unit, path[i], threatPrediction.HitChance));
                        break;
                    }
                }
            }
        }

        /// <summary>Personnage arrêté en chemin : tirs de réaction, puis il repart s'il est encore en état de marcher.</summary>
        private IEnumerator ResolveDuringMove(UnitMovement movement, GridPosition cell)
        {
            Unit target = movement.Unit;
            yield return FireReactionShots(target, cell);

            // S'il tient debout, il termine son déplacement ; éliminé, à terre ou assommé (zat), il s'arrête là.
            if (movement != null)
            {
                if (TargetFinder.IsInPlay(target) && !UnitStun.IsStunned(target))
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
        /// Chaque tireur de triggeredWatchers tire une fois sur la cible, l'un après l'autre :
        /// caméra recentrée sur la cible, annonce « Bravo : tir de réaction sur Garde A (40 %) », puis tir.
        /// Un ennemi caché qui tire se trahit : il apparaît.
        /// </summary>
        private IEnumerator FireReactionShots(Unit target, GridPosition cell)
        {
            IsResolving = true;
            OverwatchSettings currentSettings = Settings;
            if (cameraController != null)
            {
                cameraController.FocusOn(target.transform.position);
            }
            yield return new WaitForSeconds(currentSettings.DelayAfterFocus);

            for (int i = 0; i < triggeredWatchers.Count; i++)
            {
                UnitOverwatch overwatch = triggeredWatchers[i];
                Unit shooter = overwatch != null ? overwatch.Unit : null;
                if (!TargetFinder.IsInPlay(target))
                {
                    break; // cible déjà éliminée par un tir précédent
                }
                if (shooter == null || !overwatch.IsActive || !TargetFinder.IsInPlay(shooter)
                    || !shooter.TryGetComponent(out Combatant combatant) || gridManager.Grid == null)
                {
                    continue;
                }

                if (shooter.Team == UnitTeam.Enemy && vision != null)
                {
                    vision.Reveal(shooter);
                }

                // Pendant un déplacement, la cible est arrêtée sur "cell" (sa case logique est déjà sa destination) :
                // on vise donc cette case-là.
                // Discipline (passif du Soldat) : pas de malus de réaction.
                // Embuscade (étape 79) : pas de malus non plus.
                int penalty = SquadConcealment.IsAmbush(shooter, target) ? 0 : PassiveRules.GetReactionPenalty(shooter, currentSettings.ReactionShotPenalty);
                prediction.ComputeAt(gridManager.Grid, shooter, combatant, target, cell, penalty);
                overwatch.End(); // un seul tir de réaction par vigilance
                Debug.Log(LogPrefix + $"Tir de réaction : {shooter.DisplayName} sur {target.DisplayName} en {cell} "
                    + $"({prediction.HitChance} %).", this);

                ReactionShotAnnounced?.Invoke(shooter, target, prediction.HitChance);
                yield return GameSpeedRules.WaitAfterAnnouncement(currentSettings.DelayAfterAnnouncement);
                if (TargetFinder.IsInPlay(target) && TargetFinder.IsInPlay(shooter) && shots.Fire(prediction, false))
                {
                    yield return new WaitForSeconds(currentSettings.DelayAfterShot);
                }
            }

            triggeredWatchers.Clear();
            IsResolving = false;
            ReactionEnded?.Invoke();
        }
    }
}
