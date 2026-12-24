using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Posé sur un mur, un muret, une fenêtre ou une porte placé sur le bord d'une case (étape 40b).
    /// Le scan de la grille lit ce composant sur les colliders qu'il croise en passant d'une case à sa voisine,
    /// au niveau des genoux : il enregistre la sorte de séparation et sa couverture sur les deux cases.
    /// Les colliders d'un tel objet sont sur le calque des obstacles (ils arrêtent la vue), mais assez fins
    /// pour ne pas être pris pour un obstacle de la case par la boîte de détection du scan.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EdgeBarrier : MonoBehaviour
    {
        [SerializeField] private EdgeKind kind = EdgeKind.Wall;
        [Tooltip("Couverture offerte à un personnage collé à ce côté.")]
        [SerializeField] private CoverLevel cover = CoverLevel.Full;

        public EdgeKind Kind => kind;
        public CoverLevel Cover => cover;

        /// <summary>Réglage appliqué par le constructeur de cartes et les outils d'éditeur.</summary>
        public void Configure(EdgeKind edgeKind, CoverLevel coverLevel)
        {
            kind = edgeKind;
            cover = coverLevel;
        }
    }
}
