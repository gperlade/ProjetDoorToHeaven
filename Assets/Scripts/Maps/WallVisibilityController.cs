using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Abaisse les murs qui gênent la vue (étape 78), d'après la position de la caméra :
    /// - bâtiment ouvert (toit effacé, ou sans toit avec un soldat ou la souris dedans) : les murs du côté de la caméra
    ///   et les cloisons qui lui font face ;
    /// - partout : les morceaux entre la caméra et un soldat, un ennemi repéré ou la case sous la souris.
    /// Alt gauche maintenu : seuls les murs du bâtiment dont on regarde l'intérieur restent abaissés.
    /// Affichage seulement (WallSection). Ajouté par MissionMapBuilder.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WallVisibilityController : MonoBehaviour
    {
        // Vingt fois par seconde suffisent pour l'œil.
        private const float RefreshDelay = 0.05f;

        // On regarde les pieds : une case se lit au sol.
        private const float FootHeight = 0.2f;

        private readonly List<Vector3> focusPoints = new List<Vector3>();
        private Camera viewCamera;
        private ViewFocus focus;
        private MapLayout layout;
        private RoofSection[] roofs;   // un par bâtiment du plan (null : pas de toit)
        private bool[] openBuildings;
        private bool[] openFloors;     // étape 146 : le toit au-dessus de l'étage est effacé
        private float nextRefresh;

        /// <summary>Nombre de morceaux abaissés en ce moment (poteaux compris).</summary>
        public int CutCount
        {
            get
            {
                int count = 0;
                foreach (WallSection wall in WallSection.ActiveWalls)
                {
                    count += wall.IsCut ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>Réglage appliqué par MissionMapBuilder. groundLayers : ce que touche la souris (le sol, pas les murs).</summary>
        public void Configure(Camera sceneCamera, LayerMask groundLayers, UnitSelectionController squad, Transform enemies, MapLayout map)
        {
            viewCamera = sceneCamera;
            focus = new ViewFocus(squad, enemies, groundLayers);
            layout = map;
            openBuildings = new bool[map.Structures.Count];
            openFloors = new bool[map.Structures.Count];
            roofs = new RoofSection[map.Structures.Count];
            for (int i = 0; i < roofs.Length; i++)
            {
                foreach (RoofSection roof in RoofSection.ActiveRoofs)
                {
                    RectInt area = map.Structures[i].Area;
                    if (roof.Below == null && roof.Footprint.position == area.position && roof.Footprint.size == area.size)
                    {
                        roofs[i] = roof;
                    }
                }
            }
        }

        // Après RoofVisibilityController la plupart du temps ; sinon les murs suivent le toit au passage suivant.
        private void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshDelay;
            Refresh();
        }

        /// <summary>Met à jour tous les murs d'après la caméra, les personnages, la souris et les toits effacés.</summary>
        internal void Refresh()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }
            IReadOnlyList<WallSection> walls = WallSection.ActiveWalls;
            if (viewCamera == null || focus == null || walls.Count == 0)
            {
                return;
            }

            focusPoints.Clear();
            IReadOnlyList<Unit> units = focus.CollectUnits();
            for (int i = 0; i < units.Count; i++)
            {
                focusPoints.Add(units[i].transform.position + Vector3.up * FootHeight);
            }
            if (focus.TryGetPointed(viewCamera, out Vector3 pointed))
            {
                focusPoints.Add(pointed + Vector3.up * FootHeight);
            }
            FindOpenBuildings();
            if (ViewFocus.ShowsEverything())
            {
                focusPoints.Clear();
            }

            Vector3 cameraPosition = viewCamera.transform.position;
            for (int i = 0; i < walls.Count; i++)
            {
                if (walls[i].Neighbours == null)
                {
                    walls[i].SetCut(IsInTheWay(walls[i], cameraPosition));
                }
            }
            // Les poteaux d'angle ensuite : ils suivent leurs murs.
            for (int i = 0; i < walls.Count; i++)
            {
                if (walls[i].Neighbours != null)
                {
                    walls[i].SetCut(AreAllCut(walls[i].Neighbours));
                }
            }
        }

        private bool IsInTheWay(WallSection wall, Vector3 cameraPosition)
        {
            Vector3 center = wall.transform.position;
            if (wall.Building >= 0 && (wall.IsUpper ? openFloors : openBuildings)[wall.Building] && WallCutRules.FacesCamera(cameraPosition, center, wall.Outward, wall.IsInner))
            {
                return true;
            }
            float margin = wall.IsCut ? WallCutRules.RestoreMargin : WallCutRules.CutMargin;
            for (int i = 0; i < focusPoints.Count; i++)
            {
                if (WallCutRules.Blocks(cameraPosition, focusPoints[i], center, wall.Outward, wall.Height, margin))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Un bâtiment est ouvert quand son toit est effacé ; sans toit (ruine, base), quand il y a quelque chose à y voir.</summary>
        private void FindOpenBuildings()
        {
            for (int i = 0; i < openBuildings.Length; i++)
            {
                MapStructure structure = layout.Structures[i];
                openBuildings[i] = roofs[i] != null ? roofs[i].IsHidden
                    : structure.Roof == RoofKind.None && !structure.IsEnclosure && ContainsFocus(structure);
                openFloors[i] = roofs[i] != null && roofs[i].Above != null && roofs[i].Above.IsHidden;
            }
        }

        private bool ContainsFocus(MapStructure structure)
        {
            foreach (Vector3 point in focusPoints)
            {
                if (structure.Contains(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z)))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool AreAllCut(IReadOnlyList<WallSection> walls)
        {
            foreach (WallSection wall in walls)
            {
                if (wall != null && !wall.IsCut)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
