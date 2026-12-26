using DoorToHeaven.Units;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Règles du moral (étape 66, logique pure testée) : voir tomber un camarade peut secouer un personnage. Personne ne perd jamais
    /// le contrôle de ses soldats : un personnage secoué agit moins et vise moins bien pendant un tour, c'est tout.
    /// </summary>
    public static class MoraleRules
    {
        /// <summary>Chance (0 à 100) d'être secoué par la chute d'un camarade.</summary>
        /// <param name="rank">Grade du témoin (soldats seulement : les ennemis n'en ont pas).</param>
        /// <param name="officerFell">Vrai si celui qui tombe est un officier ennemi.</param>
        /// <param name="immune">Super-soldat, chef unique, ou binôme de celui qui tombe : jamais secoué.</param>
        public static int GetChance(MoraleSettings settings, UnitTeam team, int rank, bool officerFell, bool immune)
        {
            if (settings == null || !settings.Enabled || immune)
            {
                return 0;
            }
            int chance = team == UnitTeam.Enemy
                ? officerFell ? settings.OfficerChance : settings.EnemyChance
                : settings.SoldierChance - settings.ChancePerRank * (rank > 0 ? rank : 0);
            return chance < 0 ? 0 : chance > 100 ? 100 : chance;
        }

        /// <summary>
        /// Tirage de 0 à 99, toujours le même pour la même carte, le même tour et les mêmes personnages : rien à enregistrer avec
        /// la mission, et recharger ne change pas le résultat (comme les autres tirages du combat, étape 55).
        /// </summary>
        public static int Roll(int seed, int turn, string fallen, string witness)
        {
            unchecked
            {
                uint hash = 2166136261;
                hash = (hash ^ (uint)seed) * 16777619;
                hash = (hash ^ (uint)turn) * 16777619;
                hash = Add(hash, fallen);
                hash = Add(hash, witness);
                // Mélange final : deux noms qui ne diffèrent que par leur dernière lettre donnent des tirages sans rapport.
                hash ^= hash >> 16;
                hash *= 0x85ebca6b;
                hash ^= hash >> 13;
                hash *= 0xc2b2ae35;
                hash ^= hash >> 16;
                return (int)(hash % 100);
            }
        }

        private static uint Add(uint hash, string text)
        {
            unchecked
            {
                for (int i = 0; i < (text ?? string.Empty).Length; i++)
                {
                    hash = (hash ^ text[i]) * 16777619;
                }
                return (hash ^ '|') * 16777619;
            }
        }
    }
}
