using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Soldats à découvert en ce moment (étape 173), pour les vignettes de l'escouade. Le calcul lance des rayons : il n'est refait que si
    /// quelqu'un a bougé, est apparu, est tombé, ou si le terrain a changé. Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SquadExposure : MonoBehaviour
    {
        private const float CheckDelay = 0.2f;

        private static SquadExposure active;

        private readonly List<Unit> soldiers = new List<Unit>();
        private readonly List<Unit> threats = new List<Unit>();
        private readonly HashSet<Unit> exposed = new HashSet<Unit>();
        private IReadOnlyList<Unit> enemies;
        private GridManager grid;
        private LayerMask sightBlockingLayers;
        private int signature;
        private bool dirty = true;
        private float nextCheck;

        /// <summary>Vrai si un ennemi repéré peut tirer sur ce soldat sans qu'une couverture le protège.</summary>
        public static bool IsExposed(Unit soldier) => active != null && active.exposed.Contains(soldier);

        /// <summary>Nombre de soldats à découvert en ce moment.</summary>
        public static int Count => active != null ? active.exposed.Count : 0;

        public static SquadExposure Create(GridManager gridManager, IReadOnlyList<Unit> knownEnemies, LayerMask sightBlockers)
        {
            var exposure = new GameObject("SquadExposure").AddComponent<SquadExposure>();
            exposure.grid = gridManager;
            exposure.enemies = knownEnemies;
            exposure.sightBlockingLayers = sightBlockers;
            gridManager.CellChanged += exposure.OnCellChanged;
            return exposure;
        }

        private void Awake()
        {
            active = this;
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Player && !unit.IsVehicle)
                {
                    soldiers.Add(unit);
                }
            }
        }

        private void OnDestroy()
        {
            if (active == this)
            {
                active = null;
            }
            if (grid != null)
            {
                grid.CellChanged -= OnCellChanged;
            }
        }

        private void OnCellChanged(GridPosition cell) => dirty = true;

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                Refresh();
            }
        }

        internal void Refresh()
        {
            nextCheck = Time.unscaledTime + CheckDelay;
            int current = ComputeSignature();
            if (!dirty && current == signature)
            {
                return;
            }
            dirty = false;
            signature = current;
            exposed.Clear();
            if (IsSquadHidden())
            {
                return;
            }
            foreach (Unit soldier in soldiers)
            {
                if (TargetFinder.IsInPlay(soldier) && !soldier.IsDowned)
                {
                    ExposureCheck.Collect(grid.Grid, soldier, soldier.GridPosition, enemies, sightBlockingLayers, threats);
                    if (threats.Count > 0)
                    {
                        exposed.Add(soldier);
                    }
                }
            }
        }

        /// <summary>Approche discrète : personne ne sait que l'escouade est là.</summary>
        private static bool IsSquadHidden() => SquadConcealment.Active != null && SquadConcealment.Active.IsConcealed;

        /// <summary>Un nombre qui change dès que la situation change : places de tous, ennemis repérés et en état de tirer.</summary>
        private int ComputeSignature()
        {
            unchecked
            {
                int hash = IsSquadHidden() ? 17 : 19;
                foreach (Unit soldier in soldiers)
                {
                    bool counts = TargetFinder.IsInPlay(soldier) && !soldier.IsDowned && !UnitVeil.IsVeiled(soldier);
                    hash = hash * 31 + (counts ? soldier.GridPosition.GetHashCode() : 1);
                }
                for (int i = 0; i < enemies.Count; i++)
                {
                    hash = hash * 31 + (ExposureCheck.CanThreaten(enemies[i], out float range) ? enemies[i].GridPosition.GetHashCode() + (int)(range * 10f) : 1);
                }
                return hash;
            }
        }
    }
}
