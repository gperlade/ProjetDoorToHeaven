namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Contrat "je peux occuper une case de la grille".
    /// La grille sait ainsi qu'une case est prise, sans dépendre du code des soldats
    /// (ni, plus tard, de celui des ennemis ou des objets).
    /// </summary>
    public interface IGridOccupant
    {
        /// <summary>Nom lisible, utilisé dans les messages de la Console.</summary>
        string OccupantName { get; }

        /// <summary>Couverture offerte aux cases voisines par ce qui occupe celle-ci (étape 106 : un véhicule). Un personnage n'en offre pas.</summary>
        CoverLevel OccupantCover => CoverLevel.None;
    }
}
