using System;
using System.Collections.Generic;
using DoorToHeaven.AI;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Venue de l'Ashrak sur une carte (étape 89), logique pure testée : seul, en plus des ennemis tirés d'après la menace. Il ne bouge pas tant
    /// que l'alerte n'est pas donnée (EnemyAwareness).
    /// </summary>
    public static class AshrakSpawn
    {
        public const string Key = "ashrak";

        /// <summary>Points de vie en plus selon le niveau de menace : les Ashraks envoyés plus tard sont plus coriaces.</summary>
        public static int GetHealthBonus(int threatLevel) => Math.Max(0, (EnemyForceRules.ClampLevel(threatLevel) - 2) / 2);

        /// <summary>Ajoute son groupe, en dernier : les autres gardent leur place et leur numéro. À appeler après ApplyStory.</summary>
        public static void Apply(MapGenerationSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }
            AddGroup(settings, new[] { Key }, EnemyGroupBehavior.Assault);
        }

        /// <summary>Ajoute un groupe d'ennemis à la suite des autres (l'Ashrak ; une garnison renforcée, étape 93).</summary>
        internal static void AddGroup(MapGenerationSettings settings, string[] members, EnemyGroupBehavior behavior)
        {
            settings.EnemyGroups ??= new List<string[]>();
            settings.GroupBehaviors ??= new List<EnemyGroupBehavior>();
            while (settings.GroupBehaviors.Count < settings.EnemyGroups.Count)
            {
                settings.GroupBehaviors.Add(EnemyGroupBehavior.Assault);
            }
            settings.EnemyGroups.Add(members);
            settings.GroupBehaviors.Add(behavior);
        }
    }
}
