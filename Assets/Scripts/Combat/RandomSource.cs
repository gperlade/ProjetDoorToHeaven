using System;
using DoorToHeaven.Maps;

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

    /// <summary>
    /// Vrai hasard du combat (tirage uniforme : aucune correction cachée). Son état tient dans un nombre : il est enregistré avec la
    /// mission (étape 55), si bien que recharger puis refaire la même action donne le même résultat, comme dans XCOM 2.
    /// </summary>
    public sealed class CombatRandomSource : IRandomSource
    {
        private readonly MapRandom random;

        /// <summary>Graine différente à chaque création (deux sources créées au même instant ne tirent pas la même suite).</summary>
        public CombatRandomSource() : this(Guid.NewGuid().GetHashCode()) { }

        /// <param name="seed">Graine : la même graine donne toujours la même suite de tirages.</param>
        public CombatRandomSource(int seed)
        {
            random = new MapRandom(seed);
        }

        /// <summary>Position dans la suite de tirages (jamais 0).</summary>
        public uint State
        {
            get => random.State;
            set => random.State = value;
        }

        public int Range(int minInclusive, int maxExclusive) => random.Next(minInclusive, maxExclusive);

        /// <summary>État d'une source, ou 0 si elle ne s'enregistre pas (hasard truqué des tests).</summary>
        public static uint GetState(IRandomSource source) => source is CombatRandomSource combat ? combat.State : 0u;

        /// <summary>Remet une source dans un état enregistré (0 : rien ne change).</summary>
        public static void SetState(IRandomSource source, uint state)
        {
            if (state != 0u && source is CombatRandomSource combat)
            {
                combat.State = state;
            }
        }
    }
}
