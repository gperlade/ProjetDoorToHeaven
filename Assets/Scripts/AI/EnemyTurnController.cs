using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Déroule le tour ennemi, placé sur l'objet "EnemyForces" à côté d'EnemyAwareness.
    /// Le TurnManager lui donne la main au début de la phase ennemie (IEnemyPhaseRunner) :
    /// - groupe pas encore en alerte : les gardes attendent, la phase dure idlePhaseDuration secondes ;
    /// - en alerte : chaque garde en jeu joue à son tour. La caméra se centre sur lui, puis il tire
    ///   tant qu'il lui reste des points d'action et qu'il voit un soldat (2 tirs au plus par tour).
    /// Livraison 10a : les gardes tirent sans se déplacer. Se mettre à couvert viendra en 10b.
    /// Quand tous ont joué, la main revient au joueur (TurnManager.CompleteEnemyPhase).
    /// Si la mission se termine pendant le tour (dernier soldat éliminé), le déroulé s'arrête aussitôt.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyAwareness))]
    public sealed class EnemyTurnController : MonoBehaviour, IEnemyPhaseRunner
    {
        private const string LogPrefix = "[EnemyTurnController] ";

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Contrôleur des tirs (le même que pour les soldats). Si vide, il est recherché.")]
        [SerializeField] private ShotController shots;
        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Caméra à recentrer sur le garde qui joue. Si vide, elle est recherchée.")]
        [SerializeField] private CameraController cameraController;
        [Tooltip("Calques qui arrêtent la vue (relief et obstacles).")]
        [SerializeField] private LayerMask sightBlockingLayers;

        [Header("Rythme (secondes)")]
        [Tooltip("Durée de la phase ennemie quand les gardes ne sont pas en alerte (le temps de lire « Tour ennemi »).")]
        [SerializeField, Min(0f)] private float idlePhaseDuration = 1f;
        [Tooltip("Pause après le recentrage de la caméra, avant le premier tir du garde.")]
        [SerializeField, Min(0f)] private float delayAfterFocus = 0.6f;
        [Tooltip("Pause après chaque tir (trait lumineux, texte flottant, chute éventuelle).")]
        [SerializeField, Min(0f)] private float delayAfterShot = 1.2f;
        [Tooltip("Pause en fin de phase, avant de rendre la main au joueur.")]
        [SerializeField, Min(0f)] private float delayBeforeEnd = 0.4f;

        private EnemyAwareness awareness;
        private Coroutine phaseRoutine;

        // Listes réutilisées d'un tir à l'autre (pas d'allocation pendant le tour).
        private readonly List<Unit> visibleSoldiers = new List<Unit>();
        private readonly List<ShotPrediction> predictions = new List<ShotPrediction>();
        private readonly List<TargetOption> options = new List<TargetOption>();

        private bool IsEnemyPhase => turnManager != null && turnManager.Phase == TurnPhase.Enemy;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns, ShotController shotController, GridManager grid, CameraController cameraToFocus, LayerMask sightBlockers)
        {
            turnManager = turns;
            shots = shotController;
            gridManager = grid;
            cameraController = cameraToFocus;
            sightBlockingLayers = sightBlockers;
        }

        /// <summary>Appelé par le TurnManager au début de la phase ennemie.</summary>
        public void BeginEnemyPhase()
        {
            if (phaseRoutine != null)
            {
                StopCoroutine(phaseRoutine);
            }
            phaseRoutine = StartCoroutine(RunEnemyPhase());
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (shots == null)
            {
                shots = FindAnyObjectByType<ShotController>();
            }
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<CameraController>();
            }
        }

        private void OnEnable()
        {
            if (turnManager == null)
            {
                Debug.LogError(LogPrefix + "Aucun TurnManager : les gardes ne joueront pas.", this);
                return;
            }
            turnManager.SetEnemyPhaseRunner(this);
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.ClearEnemyPhaseRunner(this);
            }
            // Une coroutine s'arrête quand son objet est désactivé : sans IA inscrite, le TurnManager
            // reprend la phase vide minutée, ce qui évite qu'une phase ennemie interrompue bloque la partie.
            phaseRoutine = null;
        }

        private IEnumerator RunEnemyPhase()
        {
            awareness.CheckForVisibleSoldiers();
            if (!awareness.IsAlerted)
            {
                yield return new WaitForSeconds(idlePhaseDuration);
                FinishPhase();
                yield break;
            }

            IReadOnlyList<Unit> enemies = awareness.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (!IsEnemyPhase)
                {
                    yield break; // mission terminée pendant le tour
                }
                if (TargetFinder.IsInPlay(enemies[i]))
                {
                    yield return PlayEnemy(enemies[i]);
                }
            }

            if (IsEnemyPhase)
            {
                yield return new WaitForSeconds(delayBeforeEnd);
            }
            FinishPhase();
        }

        /// <summary>Tour d'un garde : il tire tant qu'il a des points et une cible en vue.</summary>
        private IEnumerator PlayEnemy(Unit enemy)
        {
            if (!enemy.TryGetComponent(out Combatant combatant) || combatant.Weapon == null
                || !enemy.TryGetComponent(out UnitActionPoints points))
            {
                Debug.LogWarning(LogPrefix + $"{enemy.DisplayName} n'a pas d'arme ou de points d'action : il ne joue pas.", enemy);
                yield break;
            }

            bool hasActed = false;
            while (IsEnemyPhase && TargetFinder.IsInPlay(enemy) && points.CanSpend(ShotController.ShotActionCost))
            {
                // La cible est recalculée avant chaque tir : le premier a pu éliminer un soldat.
                ShotPrediction shot = ChooseShot(enemy, combatant);
                if (shot == null)
                {
                    break;
                }

                if (!hasActed)
                {
                    hasActed = true;
                    if (cameraController != null)
                    {
                        cameraController.FocusOn(enemy.transform.position);
                    }
                    yield return new WaitForSeconds(delayAfterFocus);
                    if (!IsEnemyPhase)
                    {
                        yield break;
                    }
                }

                if (shots == null || !shots.Fire(shot))
                {
                    break;
                }
                yield return new WaitForSeconds(delayAfterShot);
            }

            if (!hasActed)
            {
                Debug.Log(LogPrefix + $"{enemy.DisplayName} ne voit aucun soldat : il attend.", enemy);
            }
        }

        /// <summary>Prévision du meilleur tir possible pour ce garde, ou null s'il ne voit aucun soldat.</summary>
        private ShotPrediction ChooseShot(Unit enemy, Combatant combatant)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                return null;
            }

            TargetFinder.FindVisibleTargets(grid, enemy, awareness.Soldiers, combatant.Weapon.Range, sightBlockingLayers, visibleSoldiers);
            options.Clear();
            for (int i = 0; i < visibleSoldiers.Count; i++)
            {
                if (predictions.Count <= i)
                {
                    predictions.Add(new ShotPrediction());
                }
                Unit soldier = visibleSoldiers[i];
                predictions[i].Compute(grid, enemy, combatant, soldier);
                int health = soldier.TryGetComponent(out Health soldierHealth) ? soldierHealth.Current : 0;
                options.Add(new TargetOption(predictions[i].HitChance, health));
            }

            int choice = EnemyDecisionMaker.ChooseTarget(options);
            return choice >= 0 ? predictions[choice] : null;
        }

        private void FinishPhase()
        {
            phaseRoutine = null;
            if (IsEnemyPhase)
            {
                turnManager.CompleteEnemyPhase();
            }
        }
    }
}
