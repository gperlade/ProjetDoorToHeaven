using System;
using System.Collections.Generic;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Campaign
{
    /// <summary>Nombre de missions faites sur une planète (étape 40d), sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class AddressVisit
    {
        public string designation = string.Empty;
        public int visits;
    }

    /// <summary>
    /// Mission proposée par une adresse de la porte (étape 40d, logique pure testée). Elle ne dépend que de la désignation et du
    /// nombre de missions déjà faites là-bas : elle est donc connue avant le départ, ne change pas si l'on recharge la partie,
    /// et une nouvelle est proposée après chaque mission. La première mission d'une destination fixe est écrite dans son fichier.
    /// Répartition : 2 éliminations sur 10, 2 récupérations, 2 sauvetages, 2 sabotages, 1 capture (étape 81), 1 exploration (étape 125).
    /// Une escorte (étape 154) prend ensuite la place d'une mission sur huit parmi les quatre premières sortes, soit une sur dix en tout.
    /// </summary>
    public static class MissionAssignment
    {
        private static readonly MissionType[] Draw =
        {
            MissionType.Elimination, MissionType.Recovery, MissionType.Rescue, MissionType.Sabotage, MissionType.Study,
            MissionType.Recovery, MissionType.Rescue, MissionType.Sabotage, MissionType.Elimination, MissionType.Capture
        };

        public static MissionType GetType(CampaignState state, IGateDestination destination)
        {
            if (destination == null || MissionPlanner.UsesTestMap(destination))
            {
                return MissionType.Elimination; // la carte de test n'a ni porte ni objectif
            }
            if (destination is BaseDefenseDestination)
            {
                return MissionType.BaseDefense; // étape 56 : l'ennemi arrive par notre porte
            }
            if (destination is BaseRecaptureDestination)
            {
                return MissionType.Recapture; // étape 123 : l'ennemi tient la base, l'équipe revient du Site Alpha
            }
            if (destination is AmbushDestination)
            {
                return MissionType.Ambush; // étape 122 : une expédition doit se battre pour rentrer
            }
            if (CampaignDistress.IsDistress(state, destination.Designation))
            {
                return state.distress.raid ? MissionType.Evacuation : MissionType.Defense; // étapes 49 et 105 : village allié attaqué
            }
            if (CampaignOperations.IsTarget(state, destination.Designation))
            {
                return MissionType.Sabotage; // étape 67 : relais qui coordonne une opération ennemie
            }
            if (CampaignCaptivity.Find(state, destination.Designation) != null)
            {
                return MissionType.Rescue; // étape 63 : un de nos soldats y est retenu
            }
            if (CampaignTrails.IsTarget(state, destination.Designation))
            {
                return state.trail.mission; // étape 74 : étape d'une piste
            }
            if (CampaignReplicators.IsTarget(state, destination.Designation))
            {
                return state.replicators.mission; // étape 85
            }
            if (CampaignAirspace.IsWreck(state, destination.Designation))
            {
                return MissionType.Recovery; // étape 138 : l'ordinateur de vol de l'épave
            }
            if (CampaignOutpost.IsTarget(state, destination.Designation))
            {
                return MissionType.Recovery; // étape 147 : l'E2PZ
            }
            if (CampaignTrust.IsTarget(state, destination.Designation))
            {
                return CampaignTrust.GetMission(state); // étape 145
            }
            int visits = GetVisits(state, destination.Designation);
            if (destination is GateDestination fixedDestination && (visits == 0 || fixedDestination.IsStoryMission))
            {
                return fixedDestination.FirstMission;
            }
            MissionType drawn = Draw[Hash(destination.Designation, visits) % (uint)Draw.Length];
            // Étape 154 : une adresse ordinaire sur dix demande plutôt une escorte. Tirage à part : les autres gardent leur mission.
            if (drawn != MissionType.Study && drawn != MissionType.Capture && Hash(destination.Designation, visits + 977) % EscortRules.OneAddressIn == 0
                && !CampaignShips.IsShip(state, destination.Designation))
            {
                return MissionType.Escort;
            }
            // Étape 125 : pas de dalles des Anciens à bord d'un vaisseau goa'uld, mais un artefact volé.
            return drawn == MissionType.Study && CampaignShips.IsShip(state, destination.Designation) ? MissionType.Recovery : drawn;
        }

        public static int GetVisits(CampaignState state, string designation)
        {
            AddressVisit visit = Find(state?.addressVisits, designation);
            return visit != null ? visit.visits : 0;
        }

        /// <summary>Une mission de plus sur cette planète (au retour, quel que soit le résultat).</summary>
        public static void RecordVisit(CampaignState state, string designation)
        {
            if (state == null || string.IsNullOrEmpty(designation))
            {
                return;
            }
            state.addressVisits ??= new List<AddressVisit>();
            AddressVisit visit = Find(state.addressVisits, designation);
            if (visit == null)
            {
                visit = new AddressVisit { designation = designation };
                state.addressVisits.Add(visit);
            }
            visit.visits++;
        }

        /// <summary>« Mission : RÉCUPÉRATION — Prendre l'artefact… » et « Environnement : Désert », pour la fenêtre de la porte.</summary>
        public static string FormatBriefing(CampaignState state, IGateDestination destination)
        {
            if (destination == null)
            {
                return string.Empty;
            }
            MissionType type = GetType(state, destination);
            return $"<b>Mission : {MissionTypeRules.GetName(type).ToUpperInvariant()}</b> — {MissionTypeRules.GetBriefing(type)}\n"
                + $"Environnement : {EnvironmentResolver.Describe(destination.Description)}";
        }

        private static AddressVisit Find(List<AddressVisit> visits, string designation)
        {
            if (visits != null)
            {
                foreach (AddressVisit visit in visits)
                {
                    if (visit != null && visit.designation == designation)
                    {
                        return visit;
                    }
                }
            }
            return null;
        }

        /// <summary>Nombre stable tiré d'un texte (FNV-1a) : string.GetHashCode change d'un lancement à l'autre.</summary>
        private static uint Hash(string text, int salt)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char character in text ?? string.Empty)
                {
                    hash = (hash ^ character) * 16777619;
                }
                hash = (hash ^ (uint)(salt + 1)) * 16777619;
                hash ^= hash >> 15;
                hash *= 2246822519;
                return hash ^ (hash >> 13);
            }
        }
    }
}
