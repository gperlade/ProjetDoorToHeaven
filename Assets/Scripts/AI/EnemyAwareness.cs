using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Alerte collective des gardes, placée sur l'objet "EnemyForces".
    /// Au départ les gardes attendent. Le groupe entier passe en alerte, définitivement, dès que :
    /// - un garde voit un soldat (vérifié après chaque déplacement de soldat et au début de la phase ennemie) ;
    /// - un garde est pris pour cible (tir d'un soldat sur lui).
    /// Pas d'affichage dans le jeu (GameDesign) : seulement un message dans la console.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAwareness : MonoBehaviour
    {
        private const string LogPrefix = "[EnemyAwareness] ";
        private const float DefaultVisionRangeInCells = 20f;

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Contrôleur des tirs (pour savoir quand un garde est pris pour cible). Si vide, il est recherché.")]
        [SerializeField] private ShotController shots;
        [Tooltip("Calques qui arrêtent la vue (relief et obstacles).")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [Tooltip("Réglages des gardes (distance de repérage). Si vide, valeurs par défaut.")]
        [SerializeField] private EnemyBehaviorData behavior;
        [Tooltip("Lanceur de grenades (une explosion alerte tous les gardes). Si vide, il est recherché.")]
        [SerializeField] private GrenadeThrower grenades;

        private readonly List<Unit> enemies = new List<Unit>();
        private readonly List<Unit> soldiers = new List<Unit>();
        private readonly List<UnitMovement> soldierMovements = new List<UnitMovement>();

        /// <summary>Prévient que le groupe de gardes vient de passer en alerte.</summary>
        public event Action Alerted;

        public bool IsAlerted { get; private set; }

        /// <summary>Gardes de la scène (lus au démarrage, y compris ceux éliminés depuis).</summary>
        public IReadOnlyList<Unit> Enemies => enemies;

        /// <summary>Soldats de la scène (lus au démarrage, y compris ceux éliminés depuis).</summary>
        public IReadOnlyList<Unit> Soldiers => soldiers;

        /// <summary>Distance de repérage, en cases (fichier de réglages, ou 20 par défaut).</summary>
        private float VisionRangeInCells => behavior != null ? behavior.VisionRangeInCells : DefaultVisionRangeInCells;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, ShotController shotController, LayerMask sightBlockers, EnemyBehaviorData behaviorData)
        {
            gridManager = grid;
            shots = shotController;
            sightBlockingLayers = sightBlockers;
            behavior = behaviorData;
        }

        /// <summary>
        /// Vérifie si un garde voit un soldat ; si oui, le groupe passe en alerte.
        /// Retourne true si le groupe est en alerte (déjà, ou à la suite de cette vérification).
        /// </summary>
        public bool CheckForVisibleSoldiers()
        {
            if (IsAlerted)
            {
                return true;
            }
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                return false;
            }

            for (int e = 0; e < enemies.Count; e++)
            {
                Unit enemy = enemies[e];
                if (!TargetFinder.IsInPlay(enemy))
                {
                    continue;
                }
                for (int s = 0; s < soldiers.Count; s++)
                {
                    Unit soldier = soldiers[s];
                    if (TargetFinder.IsInPlay(soldier) && TargetFinder.CanSee(grid, enemy, soldier, VisionRangeInCells, sightBlockingLayers))
                    {
                        Alert($"{enemy.DisplayName} a repéré {soldier.DisplayName}");
                        return true;
                    }
                }
            }
            return false;
        }

        private void Awake()
        {
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (shots == null)
            {
                shots = FindAnyObjectByType<ShotController>();
            }
            if (grenades == null)
            {
                grenades = FindAnyObjectByType<GrenadeThrower>();
            }
        }

        private void Start()
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy)
                {
                    enemies.Add(unit);
                    if (unit.TryGetComponent(out UnitSuppression suppression))
                    {
                        suppression.Changed += OnEnemySuppressed;
                    }
                }
                else
                {
                    soldiers.Add(unit);
                    if (unit.TryGetComponent(out UnitMovement movement))
                    {
                        soldierMovements.Add(movement);
                        movement.MovementFinished += OnSoldierMovementFinished;
                    }
                }
            }

            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
            }
            if (grenades != null)
            {
                grenades.Exploded += OnGrenadeExploded;
            }
            else
            {
                Debug.LogWarning(LogPrefix + "Aucun ShotController : un tir sur un garde ne déclenchera pas l'alerte.", this);
            }
        }

        private void OnDestroy()
        {
            foreach (Unit enemy in enemies)
            {
                if (enemy != null && enemy.TryGetComponent(out UnitSuppression suppression))
                {
                    suppression.Changed -= OnEnemySuppressed;
                }
            }
            foreach (UnitMovement movement in soldierMovements)
            {
                if (movement != null)
                {
                    movement.MovementFinished -= OnSoldierMovementFinished;
                }
            }
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
            }
            if (grenades != null)
            {
                grenades.Exploded -= OnGrenadeExploded;
            }
        }

        private void OnSoldierMovementFinished(UnitMovement movement)
        {
            CheckForVisibleSoldiers();
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            if (!IsAlerted && target != null && target.Team == UnitTeam.Enemy)
            {
                Alert($"{target.DisplayName} est pris pour cible par {shooter.DisplayName}");
            }
        }

        // Un garde mis sous suppression (Tir de suppression du Jaffa) est pris pour cible : tous les gardes sont alertés.
        private void OnEnemySuppressed(UnitSuppression suppression)
        {
            if (!IsAlerted && suppression.IsActive)
            {
                Alert($"{suppression.Unit.DisplayName} est mis sous suppression");
            }
        }

        // GameDesign, « Arsenal » : toute explosion alerte tous les gardes (le bruit).
        private void OnGrenadeExploded(GrenadeExplosion explosion)
        {
            if (!IsAlerted)
            {
                Alert($"Explosion d'une grenade en {explosion.Center}");
            }
        }

        private void Alert(string reason)
        {
            if (IsAlerted)
            {
                return;
            }

            IsAlerted = true;
            Debug.Log(LogPrefix + reason + " : tous les gardes sont en alerte.", this);
            Alerted?.Invoke();
        }
    }
}
