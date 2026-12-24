using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Maillages des bâtiments construits par le code (étape 40b) : boîtes et toits de tente.
    /// Les coordonnées de texture suivent la position dans la scène (une répétition tous les TextureMeters mètres) :
    /// la texture n'est pas étirée et elle continue d'un morceau de mur au suivant.
    /// </summary>
    internal static class StructureMeshes
    {
        /// <summary>Taille couverte par une répétition de texture, en mètres.</summary>
        public const float TextureMeters = 2f;

        private static readonly List<Vector3> vertices = new List<Vector3>(24);
        private static readonly List<Vector3> normals = new List<Vector3>(24);
        private static readonly List<Vector2> uvs = new List<Vector2>(24);
        private static readonly List<int> triangles = new List<int>(36);

        // Les 6 faces d'une boîte : normale, puis deux côtés U et V tels que U × V = −normale
        // (sommets dans le sens des aiguilles d'une montre vus de l'extérieur, comme le veut Unity).
        private static readonly Vector3[,] Faces =
        {
            { Vector3.right, Vector3.forward, Vector3.up },
            { Vector3.left, Vector3.back, Vector3.up },
            { Vector3.up, Vector3.right, Vector3.forward },
            { Vector3.down, Vector3.forward, Vector3.right },
            { Vector3.forward, Vector3.left, Vector3.up },
            { Vector3.back, Vector3.right, Vector3.up }
        };

        /// <summary>
        /// Boîte de la taille donnée, centrée sur localCenter dans le repère de l'objet ; objectToWorld sert seulement
        /// à calculer les coordonnées de texture d'après la position dans la scène.
        /// </summary>
        public static Mesh Box(Vector3 size, Vector3 localCenter, Matrix4x4 objectToWorld)
        {
            Begin();
            Vector3 half = size / 2f;
            for (int face = 0; face < 6; face++)
            {
                Vector3 normal = Faces[face, 0], u = Faces[face, 1], v = Faces[face, 2];
                Vector3 corner = localCenter + Scale(normal, half) - Scale(u, half) - Scale(v, half);
                Vector3 uSide = Scale(u, size), vSide = Scale(v, size);
                AddQuad(corner, corner + uSide, corner + uSide + vSide, corner + vSide, normal, objectToWorld);
            }
            return End("Box");
        }

        /// <summary>
        /// Toit de tente à deux pans au-dessus d'un rectangle (taille footprint.x × footprint.y, centré sur l'origine de l'objet),
        /// des avant-toits (hauteur eaves) au faîtage (eaves + rise), le faîtage dans le sens de la longueur.
        /// </summary>
        public static Mesh TentRoof(Vector2 footprint, float eaves, float rise, Matrix4x4 objectToWorld)
        {
            Begin();
            bool ridgeAlongX = footprint.x >= footprint.y;
            float halfLength = (ridgeAlongX ? footprint.x : footprint.y) / 2f;
            float halfSpan = (ridgeAlongX ? footprint.y : footprint.x) / 2f;
            Vector3 along = ridgeAlongX ? Vector3.right : Vector3.forward;
            Vector3 across = ridgeAlongX ? Vector3.forward : Vector3.right;
            Vector3 up = Vector3.up;

            Vector3 ridgeA = -along * halfLength + up * (eaves + rise);
            Vector3 ridgeB = along * halfLength + up * (eaves + rise);
            Vector3 eaveA1 = -along * halfLength + across * halfSpan + up * eaves;
            Vector3 eaveB1 = along * halfLength + across * halfSpan + up * eaves;
            Vector3 eaveA2 = -along * halfLength - across * halfSpan + up * eaves;
            Vector3 eaveB2 = along * halfLength - across * halfSpan + up * eaves;

            // Deux pans, puis les deux pignons (triangles), chacun dans les deux sens pour être vu de dedans comme de dehors.
            AddDoubleSidedQuad(eaveA1, eaveB1, ridgeB, ridgeA, objectToWorld);
            AddDoubleSidedQuad(eaveB2, eaveA2, ridgeA, ridgeB, objectToWorld);
            AddDoubleSidedTriangle(eaveA2, eaveA1, ridgeA, objectToWorld);
            AddDoubleSidedTriangle(eaveB1, eaveB2, ridgeB, objectToWorld);
            Mesh mesh = End("TentRoof", recalculateNormals: true);
            return mesh;
        }

        /// <summary>Copie d'un maillage (rampe) dont la texture suit la position dans la scène, comme celle des boîtes.</summary>
        public static Mesh WithWorldUv(Mesh source, Matrix4x4 objectToWorld)
        {
            Mesh mesh = Object.Instantiate(source);
            mesh.name = source.name;
            Vector3[] positions = mesh.vertices;
            Vector3[] directions = mesh.normals;
            var worldUvs = new Vector2[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                worldUvs[i] = WorldUv(objectToWorld.MultiplyPoint3x4(positions[i]), objectToWorld.MultiplyVector(directions[i]));
            }
            mesh.uv = worldUvs;
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Vector3 Scale(Vector3 axis, Vector3 size) => new Vector3(axis.x * size.x, axis.y * size.y, axis.z * size.z);

        private static void Begin()
        {
            vertices.Clear();
            normals.Clear();
            uvs.Clear();
            triangles.Clear();
        }

        private static Mesh End(string name, bool recalculateNormals = false)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            if (recalculateNormals || normals.Count != vertices.Count)
            {
                mesh.RecalculateNormals();
            }
            else
            {
                mesh.SetNormals(normals);
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Quadrilatère a, b, c, d (dans le sens des aiguilles d'une montre vu de l'extérieur) ; texture projetée selon la normale.</summary>
        private static void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Matrix4x4 objectToWorld)
        {
            int start = vertices.Count;
            Vector3 worldNormal = objectToWorld.MultiplyVector(normal);
            foreach (Vector3 corner in new[] { a, b, c, d })
            {
                vertices.Add(corner);
                normals.Add(normal);
                uvs.Add(WorldUv(objectToWorld.MultiplyPoint3x4(corner), worldNormal));
            }
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
            triangles.Add(start);
            triangles.Add(start + 3);
            triangles.Add(start + 2);
        }

        private static void AddDoubleSidedQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Matrix4x4 objectToWorld)
        {
            AddDoubleSidedTriangle(a, b, c, objectToWorld);
            AddDoubleSidedTriangle(a, c, d, objectToWorld);
        }

        private static void AddDoubleSidedTriangle(Vector3 a, Vector3 b, Vector3 c, Matrix4x4 objectToWorld)
        {
            Vector3 worldNormal = objectToWorld.MultiplyVector(Vector3.Cross(b - a, c - a));
            AddTriangle(a, b, c, worldNormal, objectToWorld);
            AddTriangle(a, c, b, -worldNormal, objectToWorld);
        }

        private static void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 worldNormal, Matrix4x4 objectToWorld)
        {
            int start = vertices.Count;
            foreach (Vector3 corner in new[] { a, b, c })
            {
                vertices.Add(corner);
                uvs.Add(WorldUv(objectToWorld.MultiplyPoint3x4(corner), worldNormal));
            }
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        /// <summary>Coordonnées de texture d'un point de la scène, projeté sur le plan le plus proche de sa face.</summary>
        private static Vector2 WorldUv(Vector3 world, Vector3 worldNormal)
        {
            float ax = Mathf.Abs(worldNormal.x), ay = Mathf.Abs(worldNormal.y), az = Mathf.Abs(worldNormal.z);
            Vector2 uv;
            if (ay >= ax && ay >= az)
            {
                uv = new Vector2(world.x, world.z);
            }
            else if (ax >= az)
            {
                uv = new Vector2(world.z, world.y);
            }
            else
            {
                uv = new Vector2(world.x, world.y);
            }
            return uv / TextureMeters;
        }
    }
}
