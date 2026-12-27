using DoorToHeaven.Campaign;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Habitants d'un lieu tenu par l'ennemi (étape 149) : des villageois cachés dans leurs maisons, ou des mineurs captifs au fond de la mine.
    /// Dans quelles missions, et leurs noms à l'écran. Leur place est choisie par MapGenerator, leur aide par InhabitantHelpRules.
    /// Logique pure, testée automatiquement.
    /// </summary>
    public static class InhabitantRules
    {
        /// <summary>Habitants à trouver au plus, dans les réglages par défaut et hors campagne.</summary>
        public const int DefaultCount = 3;
        /// <summary>Écart entre deux habitants, en cases.</summary>
        public const int MinGap = 5;
        /// <summary>Jamais collés à l'objectif ni à une cache : un soldat ne doit pas hésiter entre deux actions.</summary>
        public const float MinObjectGap = 2f;

        /// <summary>L'ennemi tient le terrain, et rien ne presse déjà le joueur : ni défense, ni évacuation, ni vaisseau, ni monde envahi, ni base.</summary>
        public static bool IsPossible(MissionPlan plan)
        {
            return plan != null && plan.IsSet && !plan.testMap && !plan.infested && !plan.trust && !plan.IsInsideShip && !plan.IsInsideBase
                && !MissionTypeRules.IsEnemyAttack(plan.type) && plan.type != MissionType.Ambush && plan.type != MissionType.Recapture;
        }

        /// <summary>Les lieux où l'on trouve des gens.</summary>
        public static bool IsInhabited(SiteKind site) => site == SiteKind.Village || site == SiteKind.NaquadahMine;

        /// <summary>Dans une mine, ce sont des captifs qui creusent pour les Goa'uld ; ailleurs, des villageois chez eux.</summary>
        public static bool AreMiners(SiteKind site) => site == SiteKind.NaquadahMine;

        /// <summary>« 1 habitant », « 2 mineurs ».</summary>
        public static string FormatCount(int count, bool miners)
        {
            string name = miners ? "mineur" : "habitant";
            return count + " " + name + (count > 1 ? "s" : string.Empty);
        }
    }
}
