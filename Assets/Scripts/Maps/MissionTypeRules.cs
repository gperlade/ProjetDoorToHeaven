using System;

namespace DoorToHeaven.Maps
{
    /// <summary>Type de mission (étapes 40 et 40d). L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum MissionType
    {
        /// <summary>Éliminer tous les ennemis.</summary>
        [UnityEngine.InspectorName("Élimination")] Elimination = 0,
        /// <summary>Prendre un artefact dans le site et le rapporter par la porte.</summary>
        [UnityEngine.InspectorName("Récupération")] Recovery = 1,
        /// <summary>Libérer un prisonnier avant son transfert et le ramener par la porte.</summary>
        [UnityEngine.InspectorName("Sauvetage")] Rescue = 2,
        /// <summary>Poser une charge sur un générateur ennemi avant son évacuation.</summary>
        [UnityEngine.InspectorName("Sabotage")] Sabotage = 3,
        /// <summary>Protéger le générateur d'un village allié jusqu'à ce que son bouclier soit levé (étape 49).</summary>
        [UnityEngine.InspectorName("Défense")] Defense = 4,
        /// <summary>Repousser une attaque de la base, par vagues, à travers la porte des étoiles (étape 56).</summary>
        [UnityEngine.InspectorName("Défense de la base")] BaseDefense = 5,
        /// <summary>Capturer le chef qui garde le site avant son départ, ou l'éliminer (étape 81).</summary>
        [UnityEngine.InspectorName("Capture")] Capture = 6,
        /// <summary>Sauver les habitants d'un village allié pendant une rafle ennemie (étape 105).</summary>
        [UnityEngine.InspectorName("Évacuation")] Evacuation = 7,
        /// <summary>Deux soldats surpris au retour d'une expédition doivent atteindre la porte (étape 122).</summary>
        [UnityEngine.InspectorName("Embuscade")] Ambush = 8,
        /// <summary>La base est tombée : une équipe revient par la porte pour la reprendre (étape 123).</summary>
        [UnityEngine.InspectorName("Reconquête de la base")] Recapture = 9,
        /// <summary>Déchiffrer des dalles gravées par les Anciens, dispersées sur la carte, puis rentrer (étape 125).</summary>
        [UnityEngine.InspectorName("Exploration")] Study = 10,
        /// <summary>Conduire un émissaire allié jusqu'à des anneaux de transport, de l'autre côté de la zone (étape 154).</summary>
        [UnityEngine.InspectorName("Escorte")] Escort = 11
    }

    /// <summary>
    /// Ce qui distingue les types de missions (étape 40d), sans Unity : noms et textes, objet posé sur la carte,
    /// limite de tours, sites où l'objectif se trouve le plus souvent.
    /// </summary>
    public static class MissionTypeRules
    {
        /// <summary>Tours accordés en plus du trajet, pour une mission à limite de tours.</summary>
        public const int BaseTurns = 9;
        /// <summary>Cases parcourues par tour dans le calcul de la limite (un soldat prudent, qui garde son 2e point d'action).</summary>
        public const int CellsPerTurn = 6;
        /// <summary>Bornes de la limite de tours.</summary>
        public const int MinTurns = 11;
        public const int MaxTurns = 19;
        /// <summary>Tours de plus pour une escorte (étape 154) : toute l'équipe avance au pas de l'émissaire.</summary>
        public const int EscortExtraTurns = 3;

        /// <summary>
        /// Types proposés par les adresses ordinaires. La défense et l'évacuation n'en font pas partie : elles ne viennent que d'un appel à l'aide.
        /// La défense de la base et l'embuscade non plus : c'est l'ennemi qui vient.
        /// </summary>
        public static readonly MissionType[] All =
            { MissionType.Elimination, MissionType.Recovery, MissionType.Rescue, MissionType.Sabotage, MissionType.Capture, MissionType.Study, MissionType.Escort };

        /// <summary>Mission proposée par un appel à l'aide : le village d'un monde allié est attaqué (étapes 49 et 105).</summary>
        public static bool IsVillageCall(MissionType type) => type == MissionType.Defense || type == MissionType.Evacuation;

        /// <summary>
        /// L'ennemi a choisi le moment : il attaque un village, la base ou une expédition. Ni caches, ni canon, ni planeur, ni Ashrak, ni
        /// prêtre ; pas d'approche discrète non plus, sauf pour l'expédition, qui a vu le piège à temps, et pour la reconquête de la base (étape 123).
        /// </summary>
        public static bool IsEnemyAttack(MissionType type) => IsVillageCall(type) || type == MissionType.BaseDefense || type == MissionType.Ambush
            || type == MissionType.Recapture;

        /// <summary>L'escouade commence sans être vue (étape 79) : partout, sauf quand l'ennemi vient à elle.</summary>
        public static bool StartsConcealed(MissionType type) => !IsEnemyAttack(type) || type == MissionType.Ambush || type == MissionType.Recapture;

        /// <summary>Nom affiché : « Récupération ».</summary>
        public static string GetName(MissionType type)
        {
            switch (type)
            {
                case MissionType.Recovery: return "Récupération";
                case MissionType.Rescue: return "Sauvetage";
                case MissionType.Sabotage: return "Sabotage";
                case MissionType.Defense: return "Défense";
                case MissionType.BaseDefense: return "Défense de la base";
                case MissionType.Capture: return "Capture";
                case MissionType.Evacuation: return "Évacuation";
                case MissionType.Ambush: return "Embuscade";
                case MissionType.Recapture: return "Reconquête de la base";
                case MissionType.Study: return "Exploration";
                case MissionType.Escort: return "Escorte";
                default: return "Élimination";
            }
        }

        /// <summary>Consigne d'une phrase, affichée par la fenêtre de la porte.</summary>
        public static string GetBriefing(MissionType type)
        {
            switch (type)
            {
                case MissionType.Recovery:
                    return "Prendre l'artefact et le rapporter par la porte.";
                case MissionType.Rescue:
                    return "Libérer le prisonnier avant son transfert et le ramener par la porte.";
                case MissionType.Sabotage:
                    return "Faire sauter le générateur ennemi avant son évacuation.";
                case MissionType.Defense:
                    return "Protéger le générateur du village jusqu'à ce que son bouclier soit levé.";
                case MissionType.BaseDefense:
                    return "Repousser toutes les vagues qui passent la porte et protéger le générateur de la base.";
                case MissionType.Evacuation:
                    return $"Sauver au moins {Objectives.EvacuationRules.Needed} villageois avant que l'ennemi ne les emmène.";
                case MissionType.Ambush:
                    return "Rejoindre la porte des étoiles et rentrer à la base avant d'être submergés.";
                case MissionType.Recapture:
                    return "Reprendre la base : éliminer tous les ennemis qui l'occupent.";
                case MissionType.Study:
                    return $"Déchiffrer au moins {Objectives.StudyRules.Needed} des {Objectives.StudyRules.SlabCount} dalles des Anciens et rentrer par la porte. Un Archéologue va deux fois plus vite.";
                case MissionType.Escort:
                    return "Conduire un émissaire allié jusqu'à des anneaux de transport, de l'autre côté de la zone, avant qu'ils ne s'éteignent.";
                case MissionType.Capture:
                    return "Capturer un chef ennemi avant son départ (assommé ou à bout de forces), ou à défaut l'éliminer.";
                default:
                    return "Éliminer tous les ennemis de la zone.";
            }
        }

        /// <summary>Symbole de l'objectif dans le plan de la carte ('.' : pas d'objet, mission d'élimination).</summary>
        public static char GetObjectiveSymbol(MissionType type)
        {
            switch (type)
            {
                case MissionType.Recovery: return MapLayout.ArtifactSymbol;
                case MissionType.Rescue: return MapLayout.CaptiveSymbol;
                case MissionType.Sabotage: return MapLayout.DeviceSymbol;
                case MissionType.Defense: return MapLayout.DeviceSymbol;
                case MissionType.BaseDefense: return MapLayout.DeviceSymbol;
                case MissionType.Study: return MapLayout.SlabSymbol;
                default: return MapLayout.EmptySymbol;
            }
        }

        public static bool HasObjectiveObject(MissionType type) => GetObjectiveSymbol(type) != MapLayout.EmptySymbol;

        /// <summary>Vrai si l'objectif doit être atteint avant un certain tour (sauvetage, sabotage, capture et escorte, comme dans XCOM).</summary>
        public static bool HasTurnLimit(MissionType type)
        {
            return type == MissionType.Rescue || type == MissionType.Sabotage || type == MissionType.Capture || type == MissionType.Escort;
        }

        /// <summary>
        /// Dernier tour pour libérer le prisonnier ou poser la charge (0 : pas de limite) : d'après la distance de marche
        /// entre la zone d'arrivée et l'objectif, de 11 à 19 tours (trois de plus pour une escorte).
        /// </summary>
        public static int GetTurnLimit(MissionType type, int walkingDistance)
        {
            if (!HasTurnLimit(type))
            {
                return 0;
            }
            int travel = (Math.Max(0, walkingDistance) + CellsPerTurn - 1) / CellsPerTurn;
            int limit = Math.Max(MinTurns, Math.Min(MaxTurns, BaseTurns + travel));
            return type == MissionType.Escort ? limit + EscortExtraTurns : limit; // l'émissaire attend que la voie soit libre
        }

        /// <summary>
        /// Importance d'une sorte de site pour ce type de mission : un artefact est plutôt dans un temple, un prisonnier
        /// dans un camp ou un village, un générateur chez l'ennemi. 1 partout pour l'élimination (tirage inchangé).
        /// </summary>
        public static int GetSiteFactor(MissionType type, SiteKind site)
        {
            switch (type)
            {
                case MissionType.Recovery:
                case MissionType.Study:
                    return site == SiteKind.RuinedTemple || site == SiteKind.Temple ? 4 : 1;
                case MissionType.Rescue:
                    return site == SiteKind.JaffaCamp ? 4 : site == SiteKind.Village || site == SiteKind.Temple ? 2 : 1;
                case MissionType.Sabotage:
                    return site == SiteKind.JaffaCamp || site == SiteKind.Temple ? 3 : site == SiteKind.EarthOutpost ? 2 : 1;
                case MissionType.Capture:
                    return site == SiteKind.JaffaCamp || site == SiteKind.Temple ? 3 : site == SiteKind.Village ? 2 : 1; // un chef inspecte ses troupes
                case MissionType.Defense:
                case MissionType.Evacuation:
                    return site == SiteKind.Village ? 1 : 0; // toujours un village allié
                default:
                    return 1;
            }
        }

        /// <summary>Chances de chaque sorte de site pour ce type (ordre de MissionMapRules.SiteKinds) ; élimination : inchangées.</summary>
        public static int[] ApplySiteFactors(MissionType type, int[] weights)
        {
            if (type == MissionType.Elimination)
            {
                return weights;
            }
            var result = new int[MissionMapRules.SiteKinds.Length];
            int total = 0;
            for (int i = 0; i < result.Length; i++)
            {
                int weight = weights == null ? 1 : i < weights.Length ? Math.Max(0, weights[i]) : 0;
                result[i] = weight * GetSiteFactor(type, MissionMapRules.SiteKinds[i]);
                total += result[i];
            }
            return total > 0 ? result : weights;
        }
    }
}
