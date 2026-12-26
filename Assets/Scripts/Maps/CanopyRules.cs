using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Géométrie des feuillages (étape 73), sans dépendre de la scène : un feuillage gêne quand la ligne droite
    /// entre la caméra et ce que le joueur regarde le traverse. Un feuillage est un ellipsoïde (une boule aplatie
    /// ou allongée) : centre et demi-tailles sur les trois axes.
    /// </summary>
    public static class CanopyRules
    {
        /// <summary>Un feuillage s'efface un peu avant de cacher le personnage…</summary>
        public const float HideMargin = 1.1f;

        /// <summary>… et ne revient qu'un peu plus loin : il ne clignote pas quand la caméra bouge à peine.</summary>
        public const float ShowMargin = 1.3f;

        /// <summary>En dessous de cette demi-largeur (cactus, branches mortes), rien n'est assez gros pour cacher quelqu'un.</summary>
        public const float MinHalfWidth = 0.5f;

        /// <summary>Vrai si le feuillage est assez large pour cacher un personnage.</summary>
        public static bool IsBigEnough(Vector3 extents)
        {
            return Mathf.Min(extents.x, extents.z) >= MinHalfWidth;
        }

        /// <summary>Vrai si le segment de la caméra au point regardé traverse le feuillage grossi de margin.</summary>
        public static bool Blocks(Vector3 cameraPosition, Vector3 focus, Vector3 center, Vector3 extents, float margin)
        {
            // Dans ce repère déformé, le feuillage est une boule de rayon 1 autour de zéro.
            Vector3 start = Shrink(cameraPosition - center, extents * margin);
            Vector3 end = Shrink(focus - center, extents * margin);
            Vector3 along = end - start;
            float length = along.sqrMagnitude;
            float t = length > 0f ? Mathf.Clamp01(-Vector3.Dot(start, along) / length) : 0f;
            return (start + along * t).sqrMagnitude < 1f;
        }

        private static Vector3 Shrink(Vector3 value, Vector3 size)
        {
            return new Vector3(value.x / Mathf.Max(size.x, 0.01f), value.y / Mathf.Max(size.y, 0.01f), value.z / Mathf.Max(size.z, 0.01f));
        }
    }
}
