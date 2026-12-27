using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Campaign
{
    /// <summary>Ce que les habitants d'un village ou d'une mine ont fait pour l'équipe (étape 149). total à 0 : aucun habitant dans cette mission.</summary>
    [Serializable]
    public sealed class InhabitantReport
    {
        public int total;
        /// <summary>Ils ont aidé l'équipe, pendant la mission ou une fois la zone sécurisée.</summary>
        public int helped;
        /// <summary>Tués par nos explosions.</summary>
        public int victims;
        public bool miners;
        /// <summary>Zone sécurisée, et personne tué par nous.</summary>
        public bool freed;
        /// <summary>L'un d'eux connaît une adresse ; sa désignation, une fois la mission appliquée à la campagne.</summary>
        public bool address;
        public string designation = string.Empty;
        public int naquadah;
        public int trinium;
        /// <summary>Confiance gagnée ou perdue.</summary>
        public int confidence;
    }

    /// <summary>Effets des habitants sur la campagne, au retour de la mission (étape 149) : logique pure, testée automatiquement.</summary>
    public static class CampaignInhabitants
    {
        public static void Apply(CampaignState state, MissionReport report, DiscoveryRules discovery, Random random = null)
        {
            InhabitantReport people = report?.inhabitants;
            if (state == null || people == null || people.total <= 0)
            {
                return;
            }
            state.naquadah += Math.Max(0, people.naquadah);
            state.trinium += Math.Max(0, people.trinium);
            people.confidence = InhabitantHelpRules.GetConfidence(people.freed && report.victory, people.victims);
            state.confidence = Math.Clamp(state.confidence + people.confidence, 0, 100);
            if (people.address && discovery != null)
            {
                DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, discovery, random);
                state.discoveredAddresses ??= new List<DiscoveredAddress>();
                state.discoveredAddresses.Add(address);
                people.designation = address.designation;
            }
        }

        /// <summary>Ligne du rapport de mission (vide : pas d'habitants, ou rien à en dire).</summary>
        public static string FormatReport(MissionReport report)
        {
            InhabitantReport people = report?.inhabitants;
            if (people == null || people.total <= 0 || (people.helped == 0 && people.victims == 0))
            {
                return string.Empty;
            }
            var text = new StringBuilder();
            if (people.helped > 0)
            {
                text.Append(people.freed ? (people.miners ? "Mine libérée : " : "Village libéré : ") : string.Empty)
                    .Append(InhabitantRules.FormatCount(people.helped, people.miners)).Append(people.helped > 1 ? " nous ont aidés" : " nous a aidés");
                var gifts = new List<string>();
                string materials = CampaignMaterials.Format(people.naquadah, people.trinium);
                if (materials.Length > 0)
                {
                    gifts.Add(materials);
                }
                if (people.designation.Length > 0)
                {
                    gifts.Add($"l'adresse {people.designation}");
                }
                text.Append(gifts.Count > 0 ? " (" + string.Join(", ", gifts) + ")" : string.Empty);
            }
            if (people.victims > 0)
            {
                text.Append(text.Length > 0 ? "\n" : string.Empty).Append(InhabitantRules.FormatCount(people.victims, people.miners))
                    .Append(people.victims > 1 ? " tués par nos explosions" : " tué par nos explosions");
            }
            if (people.confidence != 0)
            {
                text.Append(" : confiance ").Append(people.confidence > 0 ? "+" : "\u2212").Append(Math.Abs(people.confidence));
            }
            return text.Append('.').ToString();
        }
    }
}
