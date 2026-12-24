namespace DoorToHeaven.AI
{
    /// <summary>
    /// Quand un ennemi utilise une posture (vigilance, abri) ou une compétence (étape 42) : logique pure, testée.
    /// Les seuils viennent d'EnemyBehaviorData, réglables dans l'Inspector. Règles : GameDesign.md,
    /// section « Intelligence artificielle ennemie », partie « Compétences des ennemis ».
    /// </summary>
    public static class EnemySkillRules
    {
        /// <summary>
        /// Désignation (officier) : utile si d'autres ennemis tirent après lui. Avec 2 points, un seul allié suffit (il lui
        /// reste un tir) ; avec son dernier point, il faut au moins 2 alliés, sinon il vaut mieux tirer.
        /// </summary>
        public static bool ShouldMark(int actionPoints, int alliesStillToPlay, bool alreadyMarked)
        {
            if (alreadyMarked || actionPoints <= 0)
            {
                return false;
            }
            return alliesStillToPlay >= (actionPoints >= 2 ? 1 : 2);
        }

        /// <summary>Suppression (garde d'élite) : la cible est trop bien protégée pour un tir, il la cloue sur place.</summary>
        public static bool ShouldSuppress(int bestHitChance, bool alreadySuppressed, int maxHitChance)
        {
            return !alreadySuppressed && bestHitChance >= 0 && bestHitChance < maxHitChance;
        }

        /// <summary>
        /// Onde de choc (Goa'uld) : dès que 2 soldats sont à portée ; un seul suffit si le meilleur tir a moins de
        /// lowHitChance % de réussir (l'onde ignore les couvertures).
        /// </summary>
        public static bool ShouldShockwave(int soldiersInReach, int bestHitChance, int lowHitChance)
        {
            return soldiersInReach >= 2 || (soldiersInReach == 1 && bestHitChance < lowHitChance);
        }

        /// <summary>
        /// Vigilance quand il ne sait plus quoi faire d'utile : aucun soldat en vue et plus de déplacement intéressant.
        /// knowsSoldiers : son groupe a une idée de la position d'au moins un soldat (sinon, il ne saurait pas où regarder).
        /// </summary>
        public static bool ShouldWatchInsteadOfWaiting(int actionPoints, int visibleSoldiers, bool knowsSoldiers, bool canWatch)
        {
            return canWatch && actionPoints > 0 && visibleSoldiers <= 0 && knowsSoldiers;
        }

        /// <summary>
        /// Vigilance après une avancée : il s'est déjà déplacé, il lui reste 1 point, aucun soldat n'est en vue et sa case le
        /// protège du soldat connu le plus proche. roll : tirage de 0 à 99, comparé à chancePercent.
        /// </summary>
        public static bool ShouldWatchAfterAdvance(bool hasMoved, int actionPoints, bool coveredTowardNearestSoldier, bool canWatch,
            int roll, int chancePercent)
        {
            return canWatch && hasMoved && actionPoints == 1 && coveredTowardNearestSoldier && roll < chancePercent;
        }

        /// <summary>
        /// Abri : blessé (au plus healthPercent % de ses points de vie), couvert face aux soldats qui le voient, et son meilleur
        /// tir a peu de chances de réussir. Seulement avec son dernier point : avec 2 points, il tire d'abord.
        /// </summary>
        public static bool ShouldHunker(int health, int maxHealth, int healthPercent, int actionPoints, int threats, int uncoveredThreats,
            int bestHitChance, int maxHitChance)
        {
            return actionPoints == 1 && maxHealth > 0 && health * 100 <= maxHealth * healthPercent
                && threats > 0 && uncoveredThreats == 0 && bestHitChance < maxHitChance;
        }
    }
}
