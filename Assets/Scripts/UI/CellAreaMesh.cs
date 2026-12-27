using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Maillage d'une zone de cases posée au sol : un carré par case, un peu plus petit qu'elle (zone de déploiement, zone de retour).
    /// </summary>
    public static class CellAreaMesh
    {
        /// <summary>Remplit le maillage avec les cases du sol (niveau 0) ; retourne le nombre de cases dessinées.</summary>
        public static int Build(Mesh mesh, TacticalGrid grid, IReadOnlyList<Vector2Int> cells, float cellDrawRatio)
        {
            var ground = new List<GridPosition>();
            for (int i = 0; cells != null && i < cells.Count; i++)
            {
                ground.Add(new GridPosition(cells[i].x, cells[i].y));
            }
            return Build(mesh, grid, ground, cellDrawRatio);
        }

        /// <summary>Même maillage, avec l'étage de chaque case (un toit plat).</summary>
        public static int Build(Mesh mesh, TacticalGrid grid, IReadOnlyList<GridPosition> cells, float cellDrawRatio)
        {
            mesh.Clear();
            if (grid == null || cells == null || cells.Count == 0)
            {
                return 0;
            }
            var vertices = new List<Vector3>(cells.Count * 4);
            var normals = new List<Vector3>(cells.Count * 4);
            var triangles = new List<int>(cells.Count * 6);
            float half = grid.CellSize * cellDrawRatio / 2f;
            for (int i = 0; i < cells.Count; i++)
            {
                Vector3 center = grid.GridToWorld(cells[i]) + Vector3.up * GroundOverlay.AreaHeight;
                int start = vertices.Count;
                vertices.Add(center + new Vector3(-half, 0f, -half));
                vertices.Add(center + new Vector3(-half, 0f, half));
                vertices.Add(center + new Vector3(half, 0f, half));
                vertices.Add(center + new Vector3(half, 0f, -half));
                for (int n = 0; n < 4; n++)
                {
                    normals.Add(Vector3.up);
                }
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return cells.Count;
        }
    }
}
