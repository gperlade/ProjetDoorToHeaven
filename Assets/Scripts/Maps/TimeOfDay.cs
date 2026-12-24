namespace DoorToHeaven.Maps
{
    /// <summary>Moment de la journée d'une mission (étape 40c), tiré au départ par la porte et gardé dans la partie.</summary>
    public enum TimeOfDay
    {
        Day = 0,
        Dawn = 1,
        Dusk = 2,
        /// <summary>Nuit : la vue des soldats et des ennemis est réduite (14 cases au lieu de 20).</summary>
        Night = 3
    }

    /// <summary>Règles du moment de la journée (étape 40c) : tirage, vue réduite la nuit, noms affichés.</summary>
    public static class TimeOfDayRules
    {
        /// <summary>La nuit, la distance de vue est multipliée par ce nombre (20 cases → 14).</summary>
        public const float NightVisionFactor = 0.7f;

        /// <summary>
        /// Moment tiré d'après la graine de la mission : jour 1 fois sur 2, aube 1 fois sur 8, crépuscule 1 fois sur 8, nuit 1 fois sur 4.
        /// La même graine redonne le même moment (« Recommencer la mission »).
        /// </summary>
        public static TimeOfDay Draw(int seed)
        {
            // Suite de tirages à part : elle ne change rien à la carte.
            var random = new MapRandom(unchecked(seed * 59 + 4271));
            int roll = random.Next(0, 8);
            if (roll < 4)
            {
                return TimeOfDay.Day;
            }
            if (roll == 4)
            {
                return TimeOfDay.Dawn;
            }
            return roll == 5 ? TimeOfDay.Dusk : TimeOfDay.Night;
        }

        /// <summary>Multiplicateur de la distance de vue (1 de jour, à l'aube et au crépuscule ; 0,7 la nuit).</summary>
        public static float VisionFactor(TimeOfDay time) => time == TimeOfDay.Night ? NightVisionFactor : 1f;

        /// <summary>Nom affiché (« jour », « aube », « crépuscule », « nuit »).</summary>
        public static string DisplayName(TimeOfDay time)
        {
            switch (time)
            {
                case TimeOfDay.Dawn: return "aube";
                case TimeOfDay.Dusk: return "crépuscule";
                case TimeOfDay.Night: return "nuit";
                default: return "jour";
            }
        }
    }
}
