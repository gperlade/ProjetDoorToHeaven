namespace DoorToHeaven.Maps
{
    /// <summary>Où se trouve le soldat sélectionné par rapport à un bâtiment.</summary>
    public enum FloorPlace
    {
        Outside,
        Inside,
        OnRoof
    }

    /// <summary>Ce que montre une maison à étage (étape 146).</summary>
    public enum FloorView
    {
        /// <summary>Tout est affiché : murs, étage et toit.</summary>
        Closed,
        /// <summary>Le toit s'efface : on voit l'étage.</summary>
        Upper,
        /// <summary>Le toit et l'étage s'effacent : on voit le rez-de-chaussée.</summary>
        Ground
    }

    /// <summary>
    /// Étage montré quand la souris survole un bâtiment (étape 77), sans dépendre de la scène : son toit (on peut alors
    /// cliquer dessus) ou son intérieur (le toit s'efface). Le jeu montre l'étage le plus proche du soldat sélectionné,
    /// en cases à parcourir : près de l'échelle, le toit ; près de la porte, l'intérieur. Alt gauche montre l'autre.
    /// </summary>
    public static class FloorViewRules
    {
        /// <summary>
        /// Vrai si le toit reste affiché. viaLadder : la souris est arrivée par l'échelle. pointsAtRoof : elle est sur le toit
        /// (faux : sur un mur ou une porte). Distances en cases jusqu'à chaque étage, négatives s'il est hors d'atteinte.
        /// </summary>
        public static bool ShowsRoof(bool viaLadder, bool pointsAtRoof, FloorPlace selected, int roofDistance, int interiorDistance)
        {
            if (viaLadder || selected == FloorPlace.OnRoof)
            {
                return true;
            }
            if (selected == FloorPlace.Inside || !pointsAtRoof || roofDistance < 0)
            {
                return false;
            }
            return interiorDistance < 0 || roofDistance <= interiorDistance;
        }

        /// <summary>
        /// Vue d'une maison à étage que la souris ne survole pas (étape 146). Le soldat choisi décide ; sinon le rez-de-chaussée dès qu'un des nôtres
        /// y est, l'étage dès que quelqu'un s'y montre, et la maison entière s'efface si elle cache quelqu'un derrière elle.
        /// </summary>
        public static FloorView GetView(FloorPlace selected, bool hasSoldierDownstairs, bool hasSomeoneUpstairs, bool hidesSomeone)
        {
            if (selected != FloorPlace.Outside)
            {
                return selected == FloorPlace.OnRoof ? FloorView.Upper : FloorView.Ground;
            }
            return hasSoldierDownstairs ? FloorView.Ground : hasSomeoneUpstairs ? FloorView.Upper : hidesSomeone ? FloorView.Ground : FloorView.Closed;
        }
    }
}
