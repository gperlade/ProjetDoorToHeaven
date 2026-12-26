using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Géométrie des murs qui s'abaissent (étape 78), sans dépendre de la scène : un mur gêne quand il se trouve entre
    /// la caméra et ce que le joueur regarde.
    /// </summary>
    public static class WallCutRules
    {
        /// <summary>Hauteur de ce qui reste d'un mur abaissé : on voit encore où il passe.</summary>
        public const float StubHeight = 0.35f;

        /// <summary>De chaque côté du personnage, les morceaux voisins s'abaissent aussi (en mètres)…</summary>
        public const float CutMargin = 0.9f;

        /// <summary>… et ne reviennent qu'un peu plus loin, pour ne pas clignoter.</summary>
        public const float RestoreMargin = 1.2f;

        /// <summary>Un mur vu presque de profil ne cache rien : il reste debout (cosinus de l'angle avec la caméra).</summary>
        public const float FacingThreshold = 0.3f;

        private const float HalfWidth = 0.5f;

        /// <summary>
        /// Bâtiment ouvert : vrai si ce mur est entre la caméra et une pièce. outward : direction de l'extérieur, horizontale ;
        /// une cloison (isInner) a une pièce de chaque côté.
        /// </summary>
        public static bool FacesCamera(Vector3 cameraPosition, Vector3 wallCenter, Vector3 outward, bool isInner)
        {
            Vector3 toCamera = cameraPosition - wallCenter;
            toCamera.y = 0f;
            float facing = Vector3.Dot(toCamera.normalized, outward);
            return (isInner ? Mathf.Abs(facing) : facing) > FacingThreshold;
        }

        /// <summary>
        /// Vrai si la droite de la caméra au point regardé passe par ce morceau de mur : une case de large autour de wallBase
        /// (au sol, au milieu du morceau), élargie de margin, haute de height. normal : direction horizontale qui le traverse.
        /// </summary>
        public static bool Blocks(Vector3 cameraPosition, Vector3 focus, Vector3 wallBase, Vector3 normal, float height, float margin)
        {
            float before = Vector3.Dot(cameraPosition - wallBase, normal);
            float after = Vector3.Dot(focus - wallBase, normal);
            if (before * after >= 0f)
            {
                return false; // les deux du même côté
            }
            Vector3 crossing = Vector3.Lerp(cameraPosition, focus, before / (before - after)) - wallBase;
            if (crossing.y < 0f || crossing.y > height + 0.1f)
            {
                return false; // au-dessus du mur
            }
            crossing.y = 0f;
            return crossing.magnitude < HalfWidth + margin;
        }

        /// <summary>
        /// Vrai si le bâtiment (son volume, du sol au toit) cache ce point : devant lui, ou autour de lui. Un point plus haut
        /// que le toit n'est jamais caché.
        /// </summary>
        public static bool BuildingBlocks(Vector3 cameraPosition, Vector3 focus, Bounds building)
        {
            if (focus.y >= building.max.y)
            {
                return false;
            }
            Vector3 along = focus - cameraPosition;
            float length = along.magnitude;
            return building.Contains(focus)
                || (length > 0.01f && building.IntersectRay(new Ray(cameraPosition, along / length), out float distance) && distance < length);
        }
    }
}
