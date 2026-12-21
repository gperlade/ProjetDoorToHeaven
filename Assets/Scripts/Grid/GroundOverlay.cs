namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Hauteurs de référence pour tout ce qui s'affiche "au sol" (zones, cercles, repères).
    ///
    /// La grille mesure la hauteur du sol sur les colliders. Mais un décor sans collider peut dépasser
    /// au-dessus : la couche d'herbe posée sur les blocs de relief fait 4 cm d'épaisseur.
    /// Un affichage au sol doit donc être placé plus haut que ce décor, sinon il est caché dessous.
    /// </summary>
    public static class GroundOverlay
    {
        /// <summary>Épaisseur maximale du décor posé sur le sol sans collider (herbe des blocs), en mètres.</summary>
        public const float DecorationThickness = 0.04f;

        /// <summary>Hauteur des surfaces colorées (zone de déplacement), juste au-dessus du décor.</summary>
        public const float AreaHeight = DecorationThickness + 0.025f;

        /// <summary>Hauteur des cercles (sélection, cibles), au-dessus des surfaces colorées.</summary>
        public const float MarkerHeight = DecorationThickness + 0.04f;
    }
}
