namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Tirage au hasard reproductible des cartes générées (étape 40) : la même graine donne toujours la même suite de nombres,
    /// donc la même carte (« Recommencer la mission », sauvegarde du départ). Indépendant du hasard de Unity et du combat.
    /// Méthode xorshift (rapide, suffisante pour un jeu) ; Hash01 donne une valeur fixe par case, pour le bruit du relief.
    /// </summary>
    public sealed class MapRandom
    {
        private uint state;

        public MapRandom(int seed)
        {
            state = Mix(unchecked((uint)seed) ^ 0x9E3779B9u);
            if (state == 0u)
            {
                state = 0x6D2B79F5u;
            }
        }

        /// <summary>Position dans la suite de tirages, enregistrée avec une mission (étape 55). 0 est interdit : la suite resterait à 0.</summary>
        public uint State
        {
            get => state;
            set => state = value != 0u ? value : 0x6D2B79F5u;
        }

        /// <summary>Nombre entier au hasard (32 bits).</summary>
        public uint NextUInt()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }

        /// <summary>Nombre décimal au hasard entre 0 (compris) et 1 (non compris).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>Entier au hasard entre minInclusive et maxExclusive − 1 (minInclusive si l'intervalle est vide).</summary>
        public int Next(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                return minInclusive;
            }
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }

        /// <summary>Vrai avec la probabilité donnée (0 à 1).</summary>
        public bool Chance(float probability) => NextFloat() < probability;

        /// <summary>Valeur fixe entre 0 et 1 pour une case (x, z), une graine et un usage (salt) : la base du bruit du relief.</summary>
        public static float Hash01(int x, int z, int seed, int salt)
        {
            uint h = unchecked((uint)x * 0x8DA6B343u ^ (uint)z * 0xD8163841u ^ (uint)seed * 0xCB1AB31Fu ^ (uint)salt * 0x165667B1u);
            return (Mix(h) >> 8) * (1f / 16777216f);
        }

        private static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16;
                x *= 0x7FEB352Du;
                x ^= x >> 15;
                x *= 0x846CA68Bu;
                x ^= x >> 16;
                return x;
            }
        }
    }
}
