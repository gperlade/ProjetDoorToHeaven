namespace DoorToHeaven.Combat
{
    /// <summary>Issue d'une mission.</summary>
    public enum MissionOutcome
    {
        InProgress,
        Victory,
        Defeat
    }

    /// <summary>
    /// Règles de fin de mission (logique pure, testée) : victoire quand tous les ennemis sont éliminés,
    /// défaite quand toute l'escouade l'est.
    /// </summary>
    public static class MissionRules
    {
        public static MissionOutcome Evaluate(int playersAlive, int enemiesAlive)
        {
            if (playersAlive <= 0)
            {
                return MissionOutcome.Defeat; // la défaite l'emporte si les deux camps tombent en même temps
            }
            return enemiesAlive <= 0 ? MissionOutcome.Victory : MissionOutcome.InProgress;
        }
    }
}
