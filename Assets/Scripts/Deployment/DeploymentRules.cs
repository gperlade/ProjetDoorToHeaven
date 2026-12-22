using DoorToHeaven.Grid;

namespace DoorToHeaven.Deployment
{
    /// <summary>Résultat d'un clic sur une case pendant le déploiement.</summary>
    public enum DeploymentPlacement
    {
        /// <summary>Case refusée : hors de la zone, impraticable, ou occupée par autre chose qu'un soldat.</summary>
        Invalid,

        /// <summary>Le soldat est déjà sur cette case : rien à faire.</summary>
        None,

        /// <summary>Case libre de la zone : le soldat s'y place.</summary>
        Move,

        /// <summary>Case d'un autre soldat : les deux échangent leurs places.</summary>
        Swap
    }

    /// <summary>Règles du déploiement (GameDesign, section « Phase de déploiement »), sans dépendance à la scène.</summary>
    public static class DeploymentRules
    {
        /// <param name="isInZone">La case fait partie de la zone de déploiement de la carte.</param>
        /// <param name="isWalkable">La case a un sol et pas d'obstacle.</param>
        /// <param name="occupant">Occupant actuel de la case (null si libre).</param>
        /// <param name="occupantIsSoldier">L'occupant est un soldat de l'escouade.</param>
        /// <param name="moving">Soldat à placer.</param>
        public static DeploymentPlacement GetPlacement(bool isInZone, bool isWalkable, IGridOccupant occupant, bool occupantIsSoldier,
            IGridOccupant moving)
        {
            if (moving == null || !isInZone || !isWalkable)
            {
                return DeploymentPlacement.Invalid;
            }
            if (occupant == null)
            {
                return DeploymentPlacement.Move;
            }
            if (occupant == moving)
            {
                return DeploymentPlacement.None;
            }
            return occupantIsSoldier ? DeploymentPlacement.Swap : DeploymentPlacement.Invalid;
        }
    }
}
