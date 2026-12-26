using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Efface les feuillages qui cachent un soldat, un ennemi repéré ou la case sous la souris (étape 73). Il reste le
    /// tronc, qui sert de couverture, et l'ombre. Un ennemi que l'escouade ne voit pas n'efface rien : cela trahirait
    /// sa position. Alt gauche maintenu : tous les feuillages restent affichés, comme les toits.
    /// Affichage seulement : ni la ligne de vue ni les couvertures ne changent. Ajouté par MissionMapBuilder.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CanopyVisibilityController : MonoBehaviour
    {
        private const float ChestHeight = 0.9f;
        private const float MaxPointerDistance = 200f;

        // Vingt fois par seconde suffisent pour l'œil.
        private const float RefreshDelay = 0.05f;

        private sealed class Canopy
        {
            public Renderer[] Renderers;
            public Vector3 Center;
            public Vector3 Extents;
            public bool IsHidden;
        }

        private readonly List<Canopy> canopies = new List<Canopy>();
        private readonly List<Vector3> focusPoints = new List<Vector3>();
        private readonly List<Unit> enemies = new List<Unit>();
        private Camera viewCamera;
        private LayerMask pointerLayers;
        private UnitSelectionController squad;
        private Transform enemiesRoot;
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
            pointerLayers = layers;
            squad = squadSelection;
            enemiesRoot = enemyUnits;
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
            if (viewCamera == null || canopies.Count == 0)
            {
                return;
            }
            focusPoints.Clear();
            if (Keyboard.current == null || !Keyboard.current.leftAltKey.isPressed || UiPointerGuard.IsTyping())
            {
                CollectFocusPoints();
            }

            Vector3 cameraPosition = viewCamera.transform.position;
            foreach (Canopy canopy in canopies)
            {
                float margin = canopy.IsHidden ? CanopyRules.ShowMargin : CanopyRules.HideMargin;
                bool hidden = false;
                for (int i = 0; i < focusPoints.Count && !hidden; i++)
                {
                    hidden = CanopyRules.Blocks(cameraPosition, focusPoints[i], canopy.Center, canopy.Extents, margin);
                }
                SetHidden(canopy, hidden);
            }
        }

        /// <summary>Ce que le joueur doit voir : ses soldats, les ennemis repérés, et le point du décor sous la souris.</summary>
        private void CollectFocusPoints()
        {
            if (squad != null)
            {
                IReadOnlyList<Unit> units = squad.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    AddUnit(units[i]);
                }
            }
            if (enemiesRoot != null)
            {
                enemiesRoot.GetComponentsInChildren(false, enemies);
                foreach (Unit enemy in enemies)
                {
                    if (UnitVisibility.IsVisibleToPlayer(enemy))
                    {
                        AddUnit(enemy);
                    }
                }
            }
            if (Mouse.current != null && !UiPointerGuard.IsPointerOverUi()
                && PointerRaycast.Raycast(viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue()), out RaycastHit hit, MaxPointerDistance, pointerLayers))
            {
                focusPoints.Add(hit.point);
            }
        }

        private void AddUnit(Unit unit)
        {
            if (TargetFinder.IsInPlay(unit))
            {
                focusPoints.Add(unit.transform.position + Vector3.up * ChestHeight);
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
