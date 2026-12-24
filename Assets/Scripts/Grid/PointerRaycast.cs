using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Rayon de la souris vers le décor (étape 40b) : comme Physics.Raycast, mais il traverse les toits effacés
    /// (RoofSection) pour viser le sol à l'intérieur des bâtiments. Utilisé par tous les choix de case à la souris
    /// (déplacement, grenade, vigilance, déploiement).
    /// </summary>
    public static class PointerRaycast
    {
        // Tableau réutilisé : pas d'allocation à chaque image.
        private static readonly RaycastHit[] hits = new RaycastHit[32];

        /// <summary>Premier objet touché par le rayon sur ces calques, toits effacés ignorés.</summary>
        public static bool Raycast(Ray ray, out RaycastHit hit, float maxDistance, int layerMask)
        {
            int count = Physics.RaycastNonAlloc(ray, hits, maxDistance, layerMask, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                if ((best < 0 || hits[i].distance < hits[best].distance) && !RoofSection.IsPartOfHiddenRoof(hits[i].collider))
                {
                    best = i;
                }
            }

            hit = best >= 0 ? hits[best] : default;
            return best >= 0;
        }
    }
}
