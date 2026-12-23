using System.Collections.Generic;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Partie en cours, gardée en mémoire pendant les changements de scène (menu → base → mission → base).
    /// Classe statique : ses valeurs ne sont pas effacées quand Unity charge une autre scène.
    /// Hors campagne (scène de combat lancée directement dans l'éditeur), Current est null : rien ne change pour le combat.
    /// </summary>
    public static class CampaignSession
    {
        private static readonly List<int> pendingSquad = new List<int>();

        /// <summary>Partie en cours (null hors campagne).</summary>
        public static CampaignState Current { get; private set; }

        /// <summary>Emplacement de sauvegarde de la partie (0 : partie d'essai, jamais sauvegardée).</summary>
        public static int ActiveSlot { get; private set; }

        /// <summary>Vrai entre le départ en mission et le retour à la base.</summary>
        public static bool IsMissionInProgress { get; private set; }

        /// <summary>Soldats envoyés dans la mission en cours (identifiants, dans l'ordre des positions de départ).</summary>
        public static IReadOnlyList<int> PendingSquad => pendingSquad;

        /// <summary>Désignation de la destination de la mission en cours (vide si inconnue).</summary>
        public static string PendingDestination { get; private set; } = string.Empty;

        public static bool HasCampaign => Current != null;

        /// <summary>Démarre (nouvelle partie) ou reprend (chargement) une campagne.</summary>
        public static void Begin(CampaignState state, int slot)
        {
            CampaignRules.EnsureBaseLayout(state);
            Current = state;
            ActiveSlot = slot;
            IsMissionInProgress = false;
            pendingSquad.Clear();
            PendingDestination = string.Empty;
        }

        /// <summary>Sauvegarde la partie dans son emplacement (rien pour une partie d'essai). Retourne false si rien n'est écrit.</summary>
        public static bool Save(int slotCount)
        {
            if (Current == null || ActiveSlot <= 0)
            {
                return false;
            }
            return CampaignSaveSystem.CreateDefault(slotCount).Save(ActiveSlot, Current);
        }

        /// <summary>Quitte la campagne (retour au menu principal).</summary>
        public static void End()
        {
            Current = null;
            ActiveSlot = 0;
            IsMissionInProgress = false;
            pendingSquad.Clear();
            PendingDestination = string.Empty;
        }

        /// <summary>Départ en mission avec ces soldats.</summary>
        public static void BeginMission(IEnumerable<int> squad, string destination = "")
        {
            PendingDestination = destination ?? string.Empty;
            pendingSquad.Clear();
            pendingSquad.AddRange(squad);
            IsMissionInProgress = Current != null && pendingSquad.Count > 0;
        }

        /// <summary>Fin de mission : applique le bilan à la partie. Retourne false hors campagne ou si la mission est déjà terminée.</summary>
        public static bool CompleteMission(MissionReport report, int durationDays, FundingRules funding = null, MedicalRules medical = null,
            ProgressionRules progression = null, DiscoveryRules discovery = null)
        {
            if (!IsMissionInProgress || Current == null)
            {
                return false;
            }
            CampaignRules.ApplyMissionResult(Current, report, durationDays, funding, medical, progression, discovery);
            IsMissionInProgress = false;
            pendingSquad.Clear();
            PendingDestination = string.Empty;
            return true;
        }
    }
}
