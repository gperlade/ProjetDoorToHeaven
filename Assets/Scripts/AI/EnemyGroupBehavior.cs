using System;
using System.Collections.Generic;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>Comportement d'un groupe d'ennemis (étape 41). Les numéros sont enregistrés : ne pas les changer.</summary>
    public enum EnemyGroupBehavior
    {
        /// <summary>Attend, puis attaque dès qu'il est en alerte (comportement d'origine).</summary>
        [InspectorName("Assaut")] Assault = 0,
        /// <summary>Tient son poste : reste à quelques cases de sa position, jusqu'à la perte d'un de ses membres.</summary>
        [InspectorName("Poste")] Post = 1,
        /// <summary>Marche en rond tant qu'il n'a rien vu, puis attaque.</summary>
        [InspectorName("Patrouille")] Patrol = 2,
        /// <summary>Une fois en alerte, prévient tous les autres groupes par radio à la fin du tour du joueur.</summary>
        [InspectorName("Sentinelle")] Sentinel = 3,
        /// <summary>Attend, et rejoint le combat dès qu'un autre groupe est en alerte.</summary>
        [InspectorName("Renforts")] Reinforcement = 4
    }

    /// <summary>Appels lancés par les groupes au début de la phase ennemie (EnemyAwareness.ProcessCalls).</summary>
    [Flags]
    public enum EnemyCalls
    {
        None = 0,
        /// <summary>Une sentinelle a prévenu au moins un autre groupe.</summary>
        Radio = 1,
        /// <summary>Un groupe de renforts se met en route.</summary>
        Reinforcements = 2,
        /// <summary>Les derniers ennemis partent à la recherche de l'escouade.</summary>
        Hunt = 4,
        /// <summary>Réplicateurs (étape 85) : un groupe a repéré l'escouade, tout l'essaim le sait.</summary>
        Swarm = 8,
        /// <summary>L'Ashrak entre en chasse (étape 89).</summary>
        Hunter = 16
    }

    /// <summary>Règles des comportements de groupe (étape 41, logique pure).</summary>
    public static class EnemyGroupRules
    {
        /// <summary>Un groupe « Poste » ne s'éloigne pas de plus de ce nombre de cases de sa position de départ.</summary>
        public const int PostRadius = 8;
        /// <summary>
        /// Quand il reste au plus ce nombre d'ennemis et qu'aucun n'est en alerte, ils cherchent l'escouade ; ceux qui sont en alerte mais ont
        /// perdu toute trace d'elle s'y mettent après LostTurns tours (étape 109).
        /// </summary>
        public const int HuntMaxEnemies = 3;
        public const int LostTurns = 2;

        /// <summary>Niveaux de menace (étape 40e) où ces comportements apparaissent.</summary>
        public const int SentinelMinLevel = 2;
        public const int ReinforcementMinLevel = 3;

        private static readonly (EnemyGroupBehavior behavior, string key)[] Keys =
        {
            (EnemyGroupBehavior.Assault, "assaut"),
            (EnemyGroupBehavior.Post, "poste"),
            (EnemyGroupBehavior.Patrol, "patrouille"),
            (EnemyGroupBehavior.Sentinel, "sentinelle"),
            (EnemyGroupBehavior.Reinforcement, "renforts")
        };

        /// <summary>Mot utilisé dans la section [BEHAVIORS] du plan de carte.</summary>
        public static string GetKey(EnemyGroupBehavior behavior)
        {
            foreach ((EnemyGroupBehavior candidate, string key) in Keys)
            {
                if (candidate == behavior)
                {
                    return key;
                }
            }
            return Keys[0].key;
        }

        public static bool TryParse(string text, out EnemyGroupBehavior behavior)
        {
            string wanted = text != null ? text.Trim().ToLowerInvariant() : string.Empty;
            foreach ((EnemyGroupBehavior candidate, string key) in Keys)
            {
                if (key == wanted)
                {
                    behavior = candidate;
                    return true;
                }
            }
            behavior = EnemyGroupBehavior.Assault;
            return false;
        }

        /// <summary>Ligne de la section CAPACITÉS de la fenêtre de détail (F1) ; vide si le joueur n'a rien à savoir.</summary>
        public static string FormatTrait(EnemyGroupBehavior behavior)
        {
            return behavior == EnemyGroupBehavior.Sentinel
                ? "Sentinelle : une fois en alerte, son groupe prévient tous les autres à la fin de votre tour (sauf s'il est éliminé ou assommé)"
                : string.Empty;
        }

        /// <summary>
        /// Comportements d'une carte générée. Le premier groupe garde le site : à son poste, ou sentinelle (1 fois sur 4, à partir du
        /// niveau 2). Les autres : patrouille (4 sur 9), assaut (3 sur 9) ou renforts (2 sur 9, un seul groupe, à partir du niveau 3).
        /// </summary>
        public static List<EnemyGroupBehavior> Draw(int groupCount, int level, MapRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }
            var result = new List<EnemyGroupBehavior>(Math.Max(0, groupCount));
            bool hasReinforcement = false;
            for (int i = 0; i < groupCount; i++)
            {
                if (i == 0)
                {
                    result.Add(random.Chance(0.25f) && level >= SentinelMinLevel ? EnemyGroupBehavior.Sentinel : EnemyGroupBehavior.Post);
                    continue;
                }
                int roll = random.Next(0, 9);
                EnemyGroupBehavior behavior = roll < 4 ? EnemyGroupBehavior.Patrol : EnemyGroupBehavior.Assault;
                if (roll >= 7 && level >= ReinforcementMinLevel && !hasReinforcement)
                {
                    behavior = EnemyGroupBehavior.Reinforcement;
                    hasReinforcement = true;
                }
                result.Add(behavior);
            }
            return result;
        }

        /// <summary>Vrai si les derniers ennemis doivent chercher l'escouade (personne en alerte, et il en reste peu).</summary>
        public static bool ShouldHunt(int enemiesInPlay, int alertedInPlay)
        {
            return enemiesInPlay > 0 && enemiesInPlay <= HuntMaxEnemies && alertedInPlay == 0;
        }
    }
}
