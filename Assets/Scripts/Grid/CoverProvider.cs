using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Indique la couverture offerte par un obstacle (arbre, rocher…), placé sur son prefab.
    /// Le scan de la grille la lit et l'enregistre dans la case de l'obstacle.
    /// Un obstacle sans ce composant offre une couverture totale par défaut.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoverProvider : MonoBehaviour
    {
        [Tooltip("Partielle : rocher, muret. Totale : arbre, mur.")]
        [SerializeField] private CoverLevel cover = CoverLevel.Full;

        public CoverLevel Cover => cover;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des prefabs).</summary>
        public void Configure(CoverLevel coverLevel)
        {
            cover = coverLevel;
        }
    }
}
