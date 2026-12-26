using System.Collections.Generic;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Trousse de secours (étape 120) : n'importe quel soldat peut soigner, même sans Scientifique. Il n'y a rien à viser : elle va à celui qui
    /// en a le plus besoin parmi le soldat et ses voisins, et son nom est écrit sur le bouton avant de s'en servir.
    /// </summary>
    public static class MedkitRules
    {
        /// <summary>
        /// Soldat à soigner : d'abord un camarade à terre (celui à qui il reste le moins de tours), puis le plus blessé. Null s'il n'y a personne.
        /// </summary>
        public static Unit FindPatient(IReadOnlyList<Unit> squad, Unit user)
        {
            if (user == null || squad == null)
            {
                return null;
            }
            Unit best = null;
            int bestNeed = 0;
            for (int i = 0; i < squad.Count; i++)
            {
                Unit soldier = squad[i];
                if (soldier == null || soldier.IsVehicle || !SkillRules.IsHealNeighbor(user.GridPosition, soldier.GridPosition))
                {
                    continue;
                }
                int need = GetNeed(soldier);
                if (need > bestNeed)
                {
                    best = soldier;
                    bestNeed = need;
                }
            }
            return best;
        }

        /// <summary>Soigne ce soldat, ou le relève s'il est à terre. Points de vie rendus.</summary>
        public static int Treat(Unit user, Unit patient, int power)
        {
            if (patient.TryGetComponent(out UnitDowned downed) && downed.CanBeRescued)
            {
                return downed.Rescue(power, user) ? patient.GetComponent<Health>().Current : 0;
            }
            return patient.TryGetComponent(out Health health) ? health.Heal(power) : 0;
        }

        // Un soldat à terre passe toujours avant un blessé.
        private const int DownedNeed = 1000;

        private static int GetNeed(Unit soldier)
        {
            if (soldier.TryGetComponent(out UnitDowned downed) && downed.CanBeRescued)
            {
                return DownedNeed - downed.TurnsLeft;
            }
            return TargetFinder.IsInPlay(soldier) && soldier.TryGetComponent(out Health health) && health.IsWounded ? health.Max - health.Current : 0;
        }
    }
}
