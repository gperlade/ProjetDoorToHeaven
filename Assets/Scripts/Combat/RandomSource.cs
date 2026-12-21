using System;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Source de hasard. Les règles de combat la reçoivent de l'extérieur : le jeu utilise un vrai hasard,
    /// les tests automatiques un hasard "truqué" dont ils choisissent les résultats.
    /// </summary>
    public interface IRandomSource
    {
        /// <summary>Entier aléatoire entre minInclusive (compris) et maxExclusive (non compris).</summary>
        int Range(int minInclusive, int maxExclusive);
    }

    /// <summary>Vrai hasard, basé sur System.Random (tirage uniforme : aucune correction cachée).</summary>
    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random random;

        public SystemRandomSource() : this(Environment.TickCount) { }

        /// <param name="seed">Graine : la même graine donne toujours la même suite de tirages.</param>
        public SystemRandomSource(int seed)
        {
            random = new Random(seed);
        }

        public int Range(int minInclusive, int maxExclusive) => random.Next(minInclusive, maxExclusive);
    }
}
