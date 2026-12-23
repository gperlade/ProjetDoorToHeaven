using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Dessin des 39 symboles de la porte (étape 32) : des étoiles reliées par des traits, d'après la forme des constellations
    /// (dessins originaux et simplifiés, faits pour le jeu). Coordonnées entre 0 et 1, y vers le haut.
    /// Le symbole 1 (point d'origine de la Terre) est une pyramide surmontée d'un soleil.
    /// </summary>
    public static class GateGlyphShapes
    {
        public readonly struct Shape
        {
            public readonly Vector2[] Stars;
            /// <summary>Traits : paires d'indices d'étoiles (0-1, 1-2…).</summary>
            public readonly int[] Lines;

            public Shape(Vector2[] stars, int[] lines)
            {
                Stars = stars;
                Lines = lines;
            }
        }

        private static readonly Shape Empty = new Shape(new Vector2[0], new int[0]);

        // Index 0 inutilisé : les symboles sont numérotés de 1 à 39.
        private static readonly Shape[] Shapes =
        {
            Empty,
            // 1 Terre : pyramide et soleil.
            S(new[] { 0.12f, 0.1f, 0.88f, 0.1f, 0.5f, 0.62f, 0.5f, 0.86f }, 0, 1, 1, 2, 2, 0),
            // 2 Coupe
            S(new[] { 0.2f, 0.8f, 0.35f, 0.5f, 0.65f, 0.5f, 0.8f, 0.8f, 0.42f, 0.28f, 0.58f, 0.28f, 0.5f, 0.08f }, 0, 1, 1, 2, 2, 3, 1, 4, 2, 5, 4, 5, 4, 6),
            // 3 Vierge
            S(new[] { 0.08f, 0.62f, 0.3f, 0.55f, 0.45f, 0.45f, 0.6f, 0.52f, 0.82f, 0.72f, 0.55f, 0.2f, 0.35f, 0.08f, 0.92f, 0.38f }, 0, 1, 1, 2, 2, 3, 3, 4, 2, 5, 5, 6, 3, 7),
            // 4 Bouvier
            S(new[] { 0.5f, 0.95f, 0.35f, 0.7f, 0.65f, 0.72f, 0.3f, 0.4f, 0.7f, 0.45f, 0.5f, 0.08f }, 0, 1, 0, 2, 1, 3, 2, 4, 3, 5, 4, 5),
            // 5 Centaure
            S(new[] { 0.18f, 0.9f, 0.35f, 0.7f, 0.5f, 0.76f, 0.65f, 0.6f, 0.5f, 0.45f, 0.3f, 0.4f, 0.75f, 0.3f, 0.86f, 0.08f, 0.58f, 0.12f }, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 3, 6, 6, 7, 6, 8),
            // 6 Balance
            S(new[] { 0.5f, 0.9f, 0.2f, 0.6f, 0.8f, 0.55f, 0.25f, 0.22f, 0.75f, 0.18f }, 0, 1, 0, 2, 1, 2, 1, 3, 2, 4),
            // 7 Tête du Serpent
            S(new[] { 0.7f, 0.92f, 0.88f, 0.8f, 0.74f, 0.7f, 0.6f, 0.58f, 0.5f, 0.44f, 0.38f, 0.3f, 0.16f, 0.14f }, 0, 1, 1, 2, 2, 0, 2, 3, 3, 4, 4, 5, 5, 6),
            // 8 Règle
            S(new[] { 0.25f, 0.25f, 0.75f, 0.3f, 0.7f, 0.75f, 0.3f, 0.7f }, 0, 1, 1, 2, 2, 3, 3, 0),
            // 9 Scorpion
            S(new[] { 0.82f, 0.92f, 0.94f, 0.72f, 0.8f, 0.6f, 0.66f, 0.6f, 0.55f, 0.45f, 0.5f, 0.3f, 0.4f, 0.15f, 0.24f, 0.08f, 0.12f, 0.2f, 0.18f, 0.36f },
                0, 2, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9),
            // 10 Couronne australe
            S(new[] { 0.12f, 0.58f, 0.22f, 0.36f, 0.38f, 0.22f, 0.6f, 0.2f, 0.76f, 0.3f, 0.88f, 0.5f }, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5),
            // 11 Écu de Sobieski
            S(new[] { 0.3f, 0.8f, 0.7f, 0.85f, 0.76f, 0.42f, 0.5f, 0.12f, 0.24f, 0.4f }, 0, 1, 1, 2, 2, 3, 3, 4, 4, 0),
            // 12 Sagittaire (la « théière »)
            S(new[] { 0.15f, 0.35f, 0.45f, 0.28f, 0.45f, 0.6f, 0.22f, 0.66f, 0.58f, 0.8f, 0.7f, 0.56f, 0.88f, 0.44f, 0.62f, 0.34f },
                0, 1, 1, 7, 7, 5, 5, 2, 2, 3, 3, 0, 2, 4, 4, 5, 5, 6),
            // 13 Aigle
            S(new[] { 0.5f, 0.55f, 0.38f, 0.62f, 0.62f, 0.48f, 0.12f, 0.78f, 0.88f, 0.32f, 0.44f, 0.12f, 0.56f, 0.92f }, 1, 0, 0, 2, 1, 3, 2, 4, 0, 5, 0, 6),
            // 14 Microscope
            S(new[] { 0.3f, 0.86f, 0.3f, 0.2f, 0.7f, 0.14f, 0.7f, 0.8f }, 0, 1, 1, 2, 2, 3),
            // 15 Capricorne
            S(new[] { 0.08f, 0.76f, 0.5f, 0.16f, 0.92f, 0.66f, 0.62f, 0.55f, 0.3f, 0.62f }, 0, 1, 1, 2, 2, 3, 3, 4, 4, 0),
            // 16 Poisson austral
            S(new[] { 0.12f, 0.5f, 0.34f, 0.72f, 0.66f, 0.72f, 0.88f, 0.5f, 0.62f, 0.28f, 0.34f, 0.3f }, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 0),
            // 17 Petit Cheval
            S(new[] { 0.25f, 0.3f, 0.75f, 0.35f, 0.7f, 0.75f, 0.3f, 0.7f }, 0, 1, 1, 2, 2, 3),
            // 18 Verseau
            S(new[] { 0.14f, 0.86f, 0.35f, 0.7f, 0.5f, 0.76f, 0.56f, 0.55f, 0.45f, 0.35f, 0.66f, 0.18f, 0.88f, 0.3f, 0.28f, 0.14f },
                0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 4, 7),
            // 19 Pégase
            S(new[] { 0.3f, 0.3f, 0.7f, 0.3f, 0.7f, 0.7f, 0.3f, 0.7f, 0.08f, 0.14f, 0.9f, 0.88f, 0.94f, 0.56f }, 0, 1, 1, 2, 2, 3, 3, 0, 0, 4, 2, 5, 1, 6),
            // 20 Sculpteur
            S(new[] { 0.18f, 0.2f, 0.5f, 0.5f, 0.82f, 0.44f, 0.7f, 0.82f }, 0, 1, 1, 2, 2, 3),
            // 21 Poissons
            S(new[] { 0.08f, 0.9f, 0.28f, 0.6f, 0.48f, 0.18f, 0.7f, 0.34f, 0.86f, 0.36f, 0.82f, 0.56f, 0.95f, 0.6f }, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 4),
            // 22 Andromède
            S(new[] { 0.08f, 0.18f, 0.34f, 0.4f, 0.6f, 0.56f, 0.88f, 0.8f, 0.44f, 0.68f, 0.72f, 0.34f }, 0, 1, 1, 2, 2, 3, 1, 4, 2, 5),
            // 23 Triangle
            S(new[] { 0.18f, 0.28f, 0.84f, 0.4f, 0.4f, 0.82f }, 0, 1, 1, 2, 2, 0),
            // 24 Bélier
            S(new[] { 0.1f, 0.38f, 0.55f, 0.6f, 0.74f, 0.56f, 0.86f, 0.4f }, 0, 1, 1, 2, 2, 3),
            // 25 Persée
            S(new[] { 0.5f, 0.92f, 0.45f, 0.66f, 0.3f, 0.5f, 0.18f, 0.24f, 0.6f, 0.45f, 0.76f, 0.26f, 0.64f, 0.08f }, 0, 1, 1, 2, 2, 3, 1, 4, 4, 5, 5, 6),
            // 26 Baleine
            S(new[] { 0.84f, 0.82f, 0.74f, 0.66f, 0.92f, 0.6f, 0.6f, 0.45f, 0.4f, 0.36f, 0.2f, 0.46f, 0.08f, 0.24f, 0.34f, 0.14f },
                0, 1, 1, 2, 2, 0, 1, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 4),
            // 27 Taureau
            S(new[] { 0.45f, 0.45f, 0.35f, 0.56f, 0.25f, 0.7f, 0.55f, 0.56f, 0.7f, 0.7f, 0.08f, 0.9f, 0.92f, 0.86f, 0.6f, 0.18f },
                0, 1, 1, 2, 2, 5, 0, 3, 3, 4, 4, 6, 0, 7),
            // 28 Cocher
            S(new[] { 0.5f, 0.9f, 0.18f, 0.64f, 0.3f, 0.22f, 0.7f, 0.22f, 0.82f, 0.64f }, 0, 1, 1, 2, 2, 3, 3, 4, 4, 0),
            // 29 Éridan
            S(new[] { 0.9f, 0.92f, 0.7f, 0.8f, 0.6f, 0.64f, 0.76f, 0.5f, 0.5f, 0.4f, 0.3f, 0.5f, 0.18f, 0.3f, 0.36f, 0.1f },
                0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7),
            // 30 Orion
            S(new[] { 0.3f, 0.82f, 0.7f, 0.78f, 0.42f, 0.5f, 0.5f, 0.48f, 0.58f, 0.46f, 0.28f, 0.12f, 0.72f, 0.1f, 0.5f, 0.95f },
                0, 2, 1, 4, 2, 3, 3, 4, 2, 5, 4, 6, 0, 7, 1, 7),
            // 31 Petit Chien
            S(new[] { 0.25f, 0.35f, 0.62f, 0.6f, 0.8f, 0.72f }, 0, 1, 1, 2),
            // 32 Licorne
            S(new[] { 0.08f, 0.62f, 0.35f, 0.55f, 0.5f, 0.74f, 0.6f, 0.4f, 0.88f, 0.3f, 0.55f, 0.12f }, 0, 1, 1, 2, 1, 3, 3, 4, 3, 5),
            // 33 Gémeaux
            S(new[] { 0.3f, 0.9f, 0.3f, 0.14f, 0.7f, 0.86f, 0.7f, 0.1f, 0.3f, 0.5f, 0.7f, 0.48f }, 0, 4, 4, 1, 2, 5, 5, 3, 0, 2),
            // 34 Hydre
            S(new[] { 0.1f, 0.8f, 0.2f, 0.92f, 0.26f, 0.76f, 0.36f, 0.56f, 0.5f, 0.5f, 0.6f, 0.34f, 0.76f, 0.4f, 0.92f, 0.18f },
                0, 1, 1, 2, 2, 0, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7),
            // 35 Lynx
            S(new[] { 0.86f, 0.9f, 0.7f, 0.75f, 0.56f, 0.6f, 0.45f, 0.45f, 0.3f, 0.3f, 0.14f, 0.1f }, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5),
            // 36 Cancer
            S(new[] { 0.5f, 0.5f, 0.45f, 0.9f, 0.2f, 0.14f, 0.8f, 0.2f }, 0, 1, 0, 2, 0, 3),
            // 37 Sextant
            S(new[] { 0.18f, 0.3f, 0.5f, 0.56f, 0.82f, 0.4f }, 0, 1, 1, 2),
            // 38 Petit Lion
            S(new[] { 0.14f, 0.34f, 0.45f, 0.5f, 0.7f, 0.62f, 0.86f, 0.44f }, 0, 1, 1, 2, 2, 3),
            // 39 Lion
            S(new[] { 0.3f, 0.28f, 0.3f, 0.5f, 0.36f, 0.7f, 0.26f, 0.86f, 0.14f, 0.76f, 0.64f, 0.56f, 0.9f, 0.38f, 0.66f, 0.28f },
                0, 1, 1, 2, 2, 3, 3, 4, 1, 5, 5, 6, 6, 7, 7, 0)
        };

        public static int Count => Shapes.Length - 1;

        /// <summary>Dessin d'un symbole (vide pour un numéro invalide).</summary>
        public static Shape Get(int glyph) => glyph >= 1 && glyph < Shapes.Length ? Shapes[glyph] : Empty;

        /// <summary>Crée un dessin depuis une liste de coordonnées (x, y, x, y…) et des paires d'indices.</summary>
        private static Shape S(float[] coordinates, params int[] lines)
        {
            var stars = new Vector2[coordinates.Length / 2];
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i] = new Vector2(coordinates[2 * i], coordinates[2 * i + 1]);
            }
            return new Shape(stars, lines);
        }
    }
}
