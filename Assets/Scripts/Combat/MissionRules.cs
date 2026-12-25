using DoorToHeaven.Maps;

namespace DoorToHeaven.Combat
{
    /// <summary>Issue d'une mission.</summary>
    public enum MissionOutcome
    {
        InProgress,
        Victory,
        Defeat
    }

    /// <summary>Pourquoi la mission s'est terminée (étape 40d) : texte de l'écran de fin et du rapport. Sauvegardé : ne pas renuméroter.</summary>
    public enum MissionEndReason
    {
        None = 0,
        /// <summary>Plus aucun soldat debout, et personne n'est rentré.</summary>
        SquadLost = 1,
        /// <summary>Tous les ennemis sont éliminés : la zone est à nous, l'objectif aussi.</summary>
        ZoneSecured = 2,
        /// <summary>Objectif atteint et retour par la porte.</summary>
        ObjectiveDone = 3,
        /// <summary>Repli par la porte sans avoir atteint l'objectif.</summary>
        Withdrawn = 4,
        /// <summary>Objectif perdu (trop tard, ou prisonnier mort).</summary>
        ObjectiveFailed = 5
    }

    /// <summary>Où en est la mission, pour décider si elle est terminée (étape 40d).</summary>
    public struct MissionStatus
    {
        public MissionType Type;
        /// <summary>Soldats debout sur la carte (prisonnier libéré compris ; ni à terre, ni partis par la porte).</summary>
        public int SoldiersInField;
        /// <summary>Personnages rentrés par la porte.</summary>
        public int Evacuated;
        public int EnemiesAlive;
        /// <summary>Objectif atteint : artefact ou prisonnier rentré par la porte, générateur détruit.</summary>
        public bool ObjectiveDone;
        /// <summary>Objectif perdu : limite de tours dépassée, prisonnier mort.</summary>
        public bool ObjectiveFailed;
    }

    /// <summary>
    /// Règles de fin de mission (logique pure, testée).
    /// - Plus aucun ennemi : victoire (la zone est sécurisée, l'objectif est acquis), sauf si l'objectif est perdu.
    /// - Plus aucun soldat debout sur la carte : si personne n'est rentré par la porte, défaite ; sinon victoire
    ///   si l'objectif est atteint, défaite (repli) s'il ne l'est pas.
    /// - Une mission dont l'objectif est perdu continue : il reste à rentrer par la porte.
    /// - Défense (étape 49) : l'objectif atteint (bouclier levé) termine la mission aussitôt, l'escouade est à l'abri dessous.
    /// - Défense de la base (étape 56) : victoire quand toutes les vagues sont battues, même si le générateur a été détruit.
    /// </summary>
    public static class MissionRules
    {
        public static MissionOutcome Evaluate(MissionStatus status, out MissionEndReason reason)
        {
            reason = MissionEndReason.None;
            if (status.SoldiersInField <= 0)
            {
                if (status.Evacuated <= 0)
                {
                    reason = MissionEndReason.SquadLost; // la défaite l'emporte si les deux camps tombent en même temps
                    return MissionOutcome.Defeat;
                }
                if (status.ObjectiveDone)
                {
                    reason = MissionEndReason.ObjectiveDone;
                    return MissionOutcome.Victory;
                }
                reason = status.ObjectiveFailed ? MissionEndReason.ObjectiveFailed : MissionEndReason.Withdrawn;
                return MissionOutcome.Defeat;
            }
            if (IsSafeUnderShield(status))
            {
                reason = MissionEndReason.ObjectiveDone;
                return MissionOutcome.Victory;
            }
            if (status.EnemiesAlive > 0)
            {
                return MissionOutcome.InProgress;
            }
            if (status.ObjectiveFailed && !status.ObjectiveDone && status.Type != MissionType.BaseDefense)
            {
                reason = MissionEndReason.ObjectiveFailed;
                return MissionOutcome.Defeat;
            }
            reason = MissionEndReason.ZoneSecured;
            return MissionOutcome.Victory;
        }

        /// <summary>Défense réussie : le bouclier du village est levé, les ennemis restent dehors.</summary>
        private static bool IsSafeUnderShield(MissionStatus status) => status.Type == MissionType.Defense && status.ObjectiveDone;

        /// <summary>Mission d'élimination, sans retour par la porte.</summary>
        public static MissionOutcome Evaluate(int playersAlive, int enemiesAlive)
        {
            return Evaluate(new MissionStatus { SoldiersInField = playersAlive, EnemiesAlive = enemiesAlive }, out _);
        }

        /// <summary>
        /// Soldat encore à terre quand la mission se termine : ramené à la base si la zone est sécurisée ; si l'escouade est rentrée
        /// par la porte, seulement s'il est tombé dans la zone d'arrivée (ses camarades le tirent à travers le vortex) ; sinon perdu.
        /// </summary>
        public static bool IsDownedSoldierSaved(MissionStatus status, bool inArrivalZone)
        {
            return status.SoldiersInField > 0 ? status.EnemiesAlive <= 0 || IsSafeUnderShield(status) : status.Evacuated > 0 && inArrivalZone;
        }
    }
}
