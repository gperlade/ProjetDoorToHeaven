using DoorToHeaven.Grid;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Règles des compétences actives (logique pure, testée). GameDesign, « Classes et compétences » :
    /// temps de repos compté en tours du joueur (repos de 2 : utilisée au tour 3, indisponible aux tours 4 et 5,
    /// de nouveau disponible au tour 6), nombre d'utilisations par mission, voisinage des Soins.
    /// </summary>
    public static class SkillRules
    {
        /// <summary>Valeur de « dernier tour d'utilisation » d'une compétence jamais utilisée.</summary>
        public const int NeverUsed = -1;

        /// <summary>Premier tour où la compétence est de nouveau disponible.</summary>
        public static int GetAvailableTurn(int lastUsedTurn, int cooldownTurns)
        {
            return lastUsedTurn == NeverUsed ? 0 : lastUsedTurn + cooldownTurns + 1;
        }

        /// <summary>Vrai si le temps de repos est écoulé au tour currentTurn.</summary>
        public static bool IsOffCooldown(int lastUsedTurn, int cooldownTurns, int currentTurn)
        {
            return currentTurn >= GetAvailableTurn(lastUsedTurn, cooldownTurns);
        }

        /// <summary>
        /// Nombre de tours de repos encore à attendre, affiché sur le bouton (« REPOS 2 ») :
        /// le tour d'utilisation ne compte pas, le tour en cours compte s'il est un tour de repos.
        /// </summary>
        public static int GetRestTurnsLeft(int lastUsedTurn, int cooldownTurns, int currentTurn)
        {
            if (lastUsedTurn == NeverUsed)
            {
                return 0;
            }
            int left = GetAvailableTurn(lastUsedTurn, cooldownTurns) - currentTurn;
            if (left <= 0)
            {
                return 0;
            }
            return left > cooldownTurns ? cooldownTurns : left;
        }

        /// <summary>Vrai s'il reste au moins une utilisation (usesLeft négatif = illimité).</summary>
        public static bool HasUsesLeft(int usesLeft)
        {
            return usesLeft != 0;
        }

        /// <summary>
        /// Coordination : vrai si l'allié peut regagner un point (il lui en manque au moins 1, le maximum n'est jamais
        /// dépassé) et n'est ni en vigilance ni à l'abri (GameDesign : ces alliés ne peuvent pas être choisis).
        /// </summary>
        public static bool CanReceiveCoordination(int currentActionPoints, int maxActionPoints, bool onOverwatch, bool hunkered)
        {
            return currentActionPoints < maxActionPoints && !onOverwatch && !hunkered;
        }

        /// <summary>Soins : vrai si la case cible est celle du soigneur ou l'une des 8 cases autour (diagonales comprises).</summary>
        public static bool IsHealNeighbor(GridPosition healer, GridPosition target)
        {
            int dx = healer.X - target.X;
            int dz = healer.Z - target.Z;
            return dx >= -1 && dx <= 1 && dz >= -1 && dz <= 1;
        }

        /// <summary>
        /// Effets de zone (étape 37 : Soins d'urgence, Cri de guerre) : vrai si la case cible est à rangeInCells cases ou moins
        /// du centre, une case en diagonale comptant pour une (carré de 5 × 5 cases pour une portée de 2).
        /// </summary>
        public static bool IsWithinArea(GridPosition center, GridPosition target, float rangeInCells)
        {
            int range = (int)rangeInCells;
            int dx = center.X - target.X;
            int dz = center.Z - target.Z;
            return dx >= -range && dx <= range && dz >= -range && dz <= range;
        }
    }
}
