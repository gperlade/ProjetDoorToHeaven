using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.Rendering;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Efface les feuillages qui cachent un soldat, un ennemi repéré ou la case sous la souris (étape 73), une case où le
    /// soldat sélectionné peut aller, ou le milieu de l'écran (étape 78). Il reste le tronc, qui sert de couverture, et l'ombre.
    /// Un ennemi que l'escouade ne voit pas n'efface rien : cela trahirait sa position.
    /// Alt gauche maintenu : tous les feuillages restent affichés, comme les toits.
    /// Affichage seulement : ni la ligne de vue ni les couvertures ne changent. Ajouté par MissionMapBuilder.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CanopyVisibilityController : MonoBehaviour
    {
        private const float ChestHeight = 0.9f;
        private const float FootHeight = 0.2f;

        // Rayon dégagé au milieu de l'écran, autour du point que regarde la caméra, en mètres.
        private const float CenterRadius = 6f;
        private const int CenterRing = 8;

        // Vingt fois par seconde suffisent pour l'œil.
        private const float RefreshDelay = 0.05f;

        // La caméra doit bouger d'autant (en mètres) avant de refaire le calcul des cases accessibles.
        private const float AreaCameraStep = 0.25f;

        private sealed class Canopy
        {
            public Renderer[] Renderers;
            public Vector3 Center;
            public Vector3 Extents;
            public bool IsHidden;
            /// <summary>Cache une case accessible (relu quand la caméra ou la zone change, pas à chaque passage).</summary>
            public bool HidesArea;
        }

        private readonly List<Canopy> canopies = new List<Canopy>();
        private readonly List<Vector3> focusPoints = new List<Vector3>();
        private readonly List<Vector3> areaPoints = new List<Vector3>();
        private Camera viewCamera;
        private ViewFocus focus;
        private UnitMoveController moves;
        private bool areaChanged;
        private Vector3 areaCameraPosition;
        private float nextRefresh;

        /// <summary>Nombre d'arbres au feuillage assez large pour cacher quelqu'un.</summary>
        public int Count => canopies.Count;

        /// <summary>Nombre de feuillages effacés en ce moment.</summary>
        public int HiddenCount
        {
            get
            {
                int count = 0;
                foreach (Canopy canopy in canopies)
                {
                    count += canopy.IsHidden ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>Réglage appliqué par MissionMapBuilder. trees : l'objet qui contient les arbres et les rochers de la carte.</summary>
        public void Configure(Camera sceneCamera, LayerMask layers, UnitSelectionController squadSelection, Transform enemyUnits, Transform trees)
        {
            viewCamera = sceneCamera;
            focus = new ViewFocus(squadSelection, enemyUnits, layers);
            if (moves != null)
            {
                moves.AreaChanged -= OnAreaChanged;
            }
            moves = squadSelection != null ? squadSelection.GetComponent<UnitMoveController>() : null;
            if (moves != null)
            {
                moves.AreaChanged += OnAreaChanged;
            }
            areaChanged = true;
            canopies.Clear();
            for (int i = 0; trees != null && i < trees.childCount; i++)
            {
                AddCanopy(trees.GetChild(i));
            }
        }

        /// <summary>Le feuillage d'un arbre : tout ce qui est affiché sans collider (le tronc et les rochers en ont un).</summary>
        private void AddCanopy(Transform tree)
        {
            var leaves = new List<Renderer>();
            Bounds bounds = default;
            foreach (Renderer part in tree.GetComponentsInChildren<Renderer>())
            {
                if (part.GetComponent<Collider>() != null)
                {
                    continue;
                }
                if (leaves.Count == 0)
                {
                    bounds = part.bounds;
                }
                else
                {
                    bounds.Encapsulate(part.bounds);
                }
                leaves.Add(part);
            }
            if (leaves.Count > 0 && CanopyRules.IsBigEnough(bounds.extents))
            {
                canopies.Add(new Canopy { Renderers = leaves.ToArray(), Center = bounds.center, Extents = bounds.extents });
            }
        }

        private void OnDestroy()
        {
            if (moves != null)
            {
                moves.AreaChanged -= OnAreaChanged;
            }
        }

        private void OnAreaChanged()
        {
            areaChanged = true;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshDelay;
            Refresh();
        }

        /// <summary>Met à jour tous les feuillages d'après la caméra, les personnages et la souris.</summary>
        internal void Refresh()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }
            if (viewCamera == null || focus == null || canopies.Count == 0)
            {
                return;
            }
            focusPoints.Clear();
            bool showsEverything = ViewFocus.ShowsEverything();
            Vector3 cameraPosition = viewCamera.transform.position;
            if (!showsEverything)
            {
                CollectFocusPoints();
                RefreshArea(cameraPosition);
            }
            foreach (Canopy canopy in canopies)
            {
                float margin = canopy.IsHidden ? CanopyRules.ShowMargin : CanopyRules.HideMargin;
                bool hidden = canopy.HidesArea && !showsEverything;
                for (int i = 0; i < focusPoints.Count && !hidden; i++)
                {
                    hidden = CanopyRules.Blocks(cameraPosition, focusPoints[i], canopy.Center, canopy.Extents, margin);
                }
                SetHidden(canopy, hidden);
            }
        }

        /// <summary>Ce que le joueur doit voir : les personnages, le point du décor sous la souris, et le milieu de l'écran.</summary>
        private void CollectFocusPoints()
        {
            IReadOnlyList<Unit> units = focus.CollectUnits();
            for (int i = 0; i < units.Count; i++)
            {
                focusPoints.Add(units[i].transform.position + Vector3.up * ChestHeight);
            }
            if (focus.TryGetPointed(viewCamera, out Vector3 pointed))
            {
                focusPoints.Add(pointed);
            }

            // La caméra du jeu est l'enfant de son pivot, posé au sol au milieu de l'écran (CameraController).
            Transform pivot = viewCamera.transform.parent;
            if (pivot == null)
            {
                return;
            }
            Vector3 center = pivot.position + Vector3.up * FootHeight;
            focusPoints.Add(center);
            for (int i = 0; i < CenterRing; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, 360f * i / CenterRing, 0f) * Vector3.forward;
                focusPoints.Add(center + direction * (CenterRadius / 2f));
                focusPoints.Add(center + direction * CenterRadius);
            }
        }

        /// <summary>
        /// Feuillages devant une case bleue ou jaune du soldat sélectionné. Des centaines de cases : le calcul n'est refait
        /// que si la zone a changé ou si la caméra a bougé.
        /// </summary>
        private void RefreshArea(Vector3 cameraPosition)
        {
            if (!areaChanged && (cameraPosition - areaCameraPosition).sqrMagnitude < AreaCameraStep * AreaCameraStep)
            {
                return;
            }
            areaChanged = false;
            areaCameraPosition = cameraPosition;
            areaPoints.Clear();
            ReachableArea area = moves != null ? moves.CurrentArea : null;
            if (area != null)
            {
                IReadOnlyList<GridPosition> cells = area.ReachableCells;
                for (int i = 0; i < cells.Count; i++)
                {
                    areaPoints.Add(area.Grid.GridToWorld(cells[i]) + Vector3.up * FootHeight);
                }
            }
            foreach (Canopy canopy in canopies)
            {
                canopy.HidesArea = false;
                for (int i = 0; i < areaPoints.Count && !canopy.HidesArea; i++)
                {
                    canopy.HidesArea = CanopyRules.Blocks(cameraPosition, areaPoints[i], canopy.Center, canopy.Extents, 1f);
                }
            }
        }

        private static void SetHidden(Canopy canopy, bool hidden)
        {
            if (canopy.IsHidden == hidden)
            {
                return;
            }
            canopy.IsHidden = hidden;
            foreach (Renderer leaves in canopy.Renderers)
            {
                if (leaves != null) // l'arbre a pu être détruit
                {
                    leaves.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                }
            }
        }
    }
}
