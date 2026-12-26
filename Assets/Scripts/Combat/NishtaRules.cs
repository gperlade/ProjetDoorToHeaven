using System.Collections.Generic;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Nish'ta (étape 119, l'équivalent du contrôle mental de XCOM) : gaz des prêtres goa'uld, qui soumet la volonté d'un humain. Qui peut être
    /// touché, avec quelle chance, et comment on l'en libère. L'état du soldat est dans UnitNishta.
    /// </summary>
    public static class NishtaRules
    {
        public const string Label = "Nish'ta";

        /// <summary>Chance de base, et ce que chaque grade lui retire : un vétéran a plus de volonté.</summary>
        public const int BaseChance = 80;
        public const int ChancePerRank = 5;

        /// <summary>Camarades debout qu'il doit rester : l'équipe garde toujours de quoi répondre.</summary>
        public const int MinFreeComrades = 2;

        /// <summary>Distance, en cases, à laquelle un zat'nik'tel peut libérer un camarade (la décharge électrique dissipe le Nish'ta).</summary>
        public const int ZatRange = 8;

        /// <summary>Chance que ce soldat succombe.</summary>
        public static int GetChance(int rank) => System.Math.Max(0, BaseChance - ChancePerRank * System.Math.Max(0, rank));

        public static int GetChance(Unit soldier) => GetChance(GetRank(soldier));

        /// <summary>
        /// Vrai si le Nish'ta peut agir sur ce soldat : un humain en jeu. Le symbiote d'un Jaffa l'en protège, une machine ne respire pas, et
        /// un soldat déjà libéré est immunisé. Un soldat qui porte un blessé est laissé tranquille.
        /// </summary>
        public static bool CanAffect(Unit soldier)
        {
            return TargetFinder.IsInPlay(soldier) && !soldier.IsVehicle && !soldier.IsCarrying && !UnitNishta.IsImmune(soldier)
                && UnitPerks.Get(soldier, PerkType.ClearMind) <= 0 // antidote (étape 120)
                && !(soldier.TryGetComponent(out UnitRank rank) && rank.IsJaffa) && !PassiveRules.TryGetPassive(soldier, PassiveKind.Symbiote, out _);
        }

        /// <summary>
        /// Soldat que le prêtre choisit parmi ceux qu'il voit : le plus gradé, puis le premier de la liste. Null s'il n'y a personne à prendre,
        /// si un soldat est déjà sous contrôle, ou s'il ne resterait pas assez de camarades debout.
        /// </summary>
        public static Unit ChooseVictim(IReadOnlyList<Unit> squad, System.Func<Unit, bool> isInReach)
        {
            Unit best = null;
            int standing = 0;
            for (int i = 0; i < squad.Count; i++)
            {
                Unit soldier = squad[i];
                if (soldier != null && soldier.IsControlled)
                {
                    return null;
                }
                if (!TargetFinder.IsInPlay(soldier) || soldier.IsVehicle)
                {
                    continue;
                }
                standing++;
                if (CanAffect(soldier) && isInReach(soldier) && (best == null || GetRank(soldier) > GetRank(best)))
                {
                    best = soldier;
                }
            }
            return standing > MinFreeComrades ? best : null;
        }

        /// <summary>Vrai si ce soldat porte un zat'nik'tel, en main ou rangé.</summary>
        public static bool HasZat(Unit soldier)
        {
            return soldier != null && ((soldier.TryGetComponent(out Combatant combatant) && combatant.Weapon != null && combatant.Weapon.StunsTarget)
                || (soldier.TryGetComponent(out UnitSidearm sidearm) && sidearm.Stowed != null && sidearm.Stowed.StunsTarget));
        }

        private static int GetRank(Unit soldier) => soldier != null && soldier.TryGetComponent(out UnitRank rank) ? rank.Rank : 0;
    }
}
