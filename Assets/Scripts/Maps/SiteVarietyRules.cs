using DoorToHeaven.Campaign;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Lieux ajoutés à l'étape 143 : mine de naquadah à ciel ouvert, pyramide à degrés, forteresse. Une partie des missions s'y passe, à la place
    /// d'un village, d'un temple, d'un camp ou d'un avant-poste. Le lieu est tiré au départ et gardé dans le plan de mission : les missions déjà
    /// commencées gardent leur carte. Logique pure testée.
    /// </summary>
    public static class SiteVarietyRules
    {
        public static readonly SiteKind[] Kinds = { SiteKind.NaquadahMine, SiteKind.Pyramid, SiteKind.Fortress };

        /// <summary>
        /// Missions où le lieu peut changer : l'ennemi y tient le terrain (ni défense, ni vaisseau, ni monde envahi, ni garde imposée par
        /// l'histoire), et rien n'impose déjà un lieu.
        /// </summary>
        public static bool IsPossible(MissionPlan plan)
        {
            return CannonRules.IsPossible(plan) && !plan.IsInsideBase && plan.type != MissionType.Ambush && plan.site == SiteKind.None;
        }

        /// <summary>Un de ces lieux pour cette mission ? D'après sa graine ; None : un lieu ordinaire.</summary>
        public static SiteKind Draw(MissionPlan plan, int chance)
        {
            if (!IsPossible(plan))
            {
                return SiteKind.None;
            }
            var random = new MapRandom(unchecked(plan.seed * 101 + 827)); // suite à part : rien d'autre ne change
            if (random.Next(0, 100) >= chance)
            {
                return SiteKind.None;
            }
            int total = 0;
            foreach (SiteKind kind in Kinds)
            {
                total += GetFactor(plan.type, kind);
            }
            int roll = random.Next(0, total);
            foreach (SiteKind kind in Kinds)
            {
                roll -= GetFactor(plan.type, kind);
                if (roll < 0)
                {
                    return kind;
                }
            }
            return Kinds[Kinds.Length - 1];
        }

        /// <summary>
        /// Importance d'un lieu pour ce type de mission : un artefact ou une dalle en haut d'une pyramide, un prisonnier à la mine ou dans un
        /// cachot, une machine à détruire à la mine, un chef dans sa forteresse.
        /// </summary>
        public static int GetFactor(MissionType type, SiteKind site)
        {
            switch (type)
            {
                case MissionType.Recovery:
                case MissionType.Study:
                    return site == SiteKind.Pyramid ? 4 : 1;
                case MissionType.Rescue:
                    return site == SiteKind.Pyramid ? 1 : 2;
                case MissionType.Sabotage:
                    return site == SiteKind.NaquadahMine ? 4 : site == SiteKind.Fortress ? 2 : 1;
                case MissionType.Capture:
                    return site == SiteKind.Fortress ? 3 : 1;
                default:
                    return 1;
            }
        }
    }
}
