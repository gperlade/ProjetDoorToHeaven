using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Règles de la défense de la base (étape 56, logique pure testée) : les ennemis arrivent en vagues par la porte des étoiles.
    /// La mission est gagnée quand toutes les vagues sont battues, même si le générateur de la base a été détruit (il faudra le
    /// réparer) ; elle est perdue si plus personne n'est debout.
    /// </summary>
    public static class BaseDefenseRules
    {
        /// <summary>Gardes de la base qui se battent avec l'équipe.</summary>
        public const int GuardCount = 2;

        /// <summary>Gardes en plus quand un poste de sécurité fonctionne (étape 72).</summary>
        public const int SecurityGuards = 2;

        public static int GetGuardCount(bool securityPost) => GuardCount + (securityPost ? SecurityGuards : 0);

        /// <summary>
        /// Grenade incapacitante lancée par la porte avant chaque vague : les défenseurs à cette distance au plus (en cases) de la zone
        /// d'arrivée sont assommés. Attendre l'ennemi au pied de l'anneau n'est donc pas la bonne idée ; les côtés de la salle, la salle de
        /// contrôle et les couloirs restent sûrs (le rayon ne sort jamais de la salle de la porte).
        /// </summary>
        public const int ShockRadius = 5;

        /// <summary>Précision des gardes.</summary>
        public const int GuardAim = 65;

        /// <summary>Nombre de vagues selon le niveau de menace : 3, puis 4 à partir du niveau 6.</summary>
        public static int GetWaveCount(int level)
        {
            return EnemyForceRules.ClampLevel(level) >= 6 ? 4 : 3;
        }

        /// <summary>
        /// Ennemis de chaque vague en plus d'un groupe de renforts ordinaire (l'équipe connaît le terrain, tient les portes et a deux
        /// gardes avec elle) : 1, puis 2 dans la seconde moitié de l'attaque à partir du niveau 3. Une très petite équipe n'en a qu'un.
        /// wave : numéro de la vague, à partir de 0.
        /// </summary>
        public static int GetExtraEnemies(int level, int wave, int squadSize)
        {
            bool isSecondHalf = wave >= GetWaveCount(level) / 2;
            return EnemyForceRules.ClampLevel(level) >= 3 && isSecondHalf && squadSize > 2 ? 2 : 1;
        }

        /// <summary>Tours de répit entre l'arrivée d'une vague et l'annonce de la suivante.</summary>
        public const int RestTurns = 1;

        /// <summary>
        /// Noms des gardes (« Garde Müller »), tirés d'après la graine de la mission, différents de ceux des soldats de la partie
        /// (state peut être null hors campagne).
        /// </summary>
        public static List<string> CreateGuardNames(int count, int seed, CampaignState state)
        {
            var taken = new List<string>();
            if (state != null)
            {
                foreach (SoldierRecord soldier in state.soldiers)
                {
                    taken.Add(soldier.name);
                }
            }
            var random = new Random(unchecked(seed * 43 + 29));
            var names = new List<string>();
            for (int i = 0; i < count; i++)
            {
                string fullName = SoldierNames.Generate(random, taken, SoldierOrigin.Earth).Name;
                taken.Add(fullName);
                int space = fullName.IndexOf(' ');
                names.Add("Garde " + (space >= 0 ? fullName.Substring(space + 1) : fullName));
            }
            return names;
        }

        /// <summary>Points du générateur de la base.</summary>
        public static int GetDeviceHealth(int level)
        {
            return 14 + EnemyForceRules.ClampLevel(level);
        }
    }
}
