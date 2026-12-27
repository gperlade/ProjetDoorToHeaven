using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Ce qu'un monde allié apporte à la base (étape 150). Sauvegardé : ne pas renuméroter.</summary>
    public enum TreatyGift
    {
        /// <summary>Des mineurs : du naquadah chaque mois.</summary>
        Naquadah = 0,
        /// <summary>Des forgerons : du trinium chaque mois.</summary>
        Trinium = 1,
        /// <summary>Des guérisseurs : soins plus rapides à l'infirmerie.</summary>
        Healing = 2,
        /// <summary>Des érudits : laboratoires plus rapides.</summary>
        Research = 3,
        /// <summary>Des guetteurs : l'invasion avance moins vite.</summary>
        Watch = 4
    }

    /// <summary>Ce qu'une mission a changé pour un traité.</summary>
    public enum TreatyChange
    {
        None = 0,
        Signed = 1,
        /// <summary>Monde allié défendu : ce qu'il apporte est doublé.</summary>
        Sealed = 2,
        Broken = 3
    }

    /// <summary>Traité avec un monde sauvé (étape 150), sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class Treaty
    {
        public string designation = string.Empty;
        public string description = string.Empty;
        /// <summary>6 symboles de destination : l'appel à l'aide de ce monde arrive de la même adresse.</summary>
        public int[] address = Array.Empty<int>();
        public TreatyGift gift;
        /// <summary>1 : signé ; 2 : scellé, après une attaque repoussée ensemble.</summary>
        public int level = 1;
        public int signedDay;
    }

    /// <summary>Réglages des traités (CampaignSettings, section « Traités »).</summary>
    public sealed class TreatyRules
    {
        public const int MaxLevel = 2;

        public int MaxWorlds = 6;
        public int Naquadah = 3;
        public int Trinium = 5;
        public int HealingPercent = 8;
        public int ResearchPercent = 5;
        public int WatchPercent = 5;

        /// <summary>Apport d'un traité signé ; doublé une fois scellé.</summary>
        public int GetAmount(TreatyGift gift)
        {
            switch (gift)
            {
                case TreatyGift.Naquadah: return Naquadah;
                case TreatyGift.Trinium: return Trinium;
                case TreatyGift.Healing: return HealingPercent;
                case TreatyGift.Research: return ResearchPercent;
                default: return WatchPercent;
            }
        }

        public int GetAmount(Treaty treaty) => GetAmount(treaty.gift) * Mathf.Clamp(treaty.level, 1, MaxLevel);
    }

    /// <summary>
    /// Traités avec les mondes sauvés (étape 150), logique pure testée. Un village ou une mine libérés sans tuer d'habitant, ou un appel à l'aide
    /// réussi, font signer un traité : ce monde apporte quelque chose à la base. L'ennemi s'en prend ensuite volontiers à nos alliés (appels à
    /// l'aide) : le défendre scelle l'alliance et double son apport, le perdre rompt le traité.
    /// </summary>
    public static class CampaignTreaties
    {
        public const int GiftCount = 5;

        public static int Count(CampaignState state) => state?.treaties != null ? state.treaties.Count : 0;

        public static Treaty Find(CampaignState state, string designation)
        {
            return string.IsNullOrEmpty(designation) ? null : state?.treaties?.Find(treaty => treaty.designation == designation);
        }

        /// <summary>
        /// Signe avec ce monde, ou scelle le traité qui existe déjà. Aucun changement si nos diplomates sont pris partout, ou si le traité est
        /// déjà scellé.
        /// </summary>
        public static TreatyChange Sign(CampaignState state, IGateDestination world, bool isMine, TreatyRules rules, bool defended = false)
        {
            if (state == null || rules == null || world == null || string.IsNullOrEmpty(world.Designation))
            {
                return TreatyChange.None;
            }
            state.treaties ??= new List<Treaty>();
            Treaty known = Find(state, world.Designation);
            if (known != null)
            {
                if (!defended || known.level >= TreatyRules.MaxLevel)
                {
                    return TreatyChange.None;
                }
                known.level++;
                return TreatyChange.Sealed;
            }
            if (state.treaties.Count >= rules.MaxWorlds)
            {
                return TreatyChange.None;
            }
            state.treaties.Add(new Treaty
            {
                designation = world.Designation, description = world.Description, address = world.Address != null ? (int[])world.Address.Clone() : Array.Empty<int>(),
                gift = isMine ? TreatyGift.Naquadah : ChooseGift(state, world.Designation), signedDay = state.day
            });
            return TreatyChange.Signed;
        }

        /// <summary>Vrai si ce monde n'a pas encore de traité avec nous, et s'il nous reste des diplomates (étape 154).</summary>
        internal static bool CanSign(CampaignState state, IGateDestination world, TreatyRules rules)
        {
            return state != null && rules != null && world != null && !string.IsNullOrEmpty(world.Designation) && Count(state) < rules.MaxWorlds
                && Find(state, world.Designation) == null;
        }

        /// <summary>
        /// Ce que ce monde sait faire : d'après sa désignation, en commençant par ce qu'aucun autre allié n'apporte encore. Recharger la partie ne
        /// change rien.
        /// </summary>
        internal static TreatyGift ChooseGift(CampaignState state, string designation)
        {
            int hash = 17;
            foreach (char letter in designation)
            {
                hash = unchecked(hash * 31 + letter);
            }
            int first = (hash & int.MaxValue) % GiftCount, best = first, fewest = int.MaxValue;
            for (int i = 0; i < GiftCount; i++)
            {
                int gift = (first + i) % GiftCount;
                int count = state.treaties != null ? state.treaties.FindAll(treaty => (int)treaty.gift == gift).Count : 0;
                if (count < fewest)
                {
                    fewest = count;
                    best = gift;
                }
            }
            return (TreatyGift)best;
        }

        /// <summary>Ce monde est tombé. Vrai si un traité est rompu.</summary>
        public static bool Break(CampaignState state, string designation)
        {
            Treaty treaty = Find(state, designation);
            return treaty != null && state.treaties.Remove(treaty);
        }

        /// <summary>Monde allié que l'ennemi attaque cette fois (null : un autre village).</summary>
        public static Treaty DrawAttacked(CampaignState state, int chance, Random random)
        {
            return Count(state) == 0 || chance <= 0 || random.Next(100) >= chance ? null : state.treaties[random.Next(state.treaties.Count)];
        }

        /// <summary>L'adresse d'un traité, pour un appel à l'aide.</summary>
        public static DiscoveredAddress CreateAddress(Treaty treaty, string detail, int day)
        {
            int end = treaty.description != null ? treaty.description.IndexOf('.') : -1;
            string environment = end > 0 ? treaty.description.Substring(0, end) : treaty.description;
            return new DiscoveredAddress
            {
                designation = treaty.designation, description = $"{environment}. {detail}", address = (int[])treaty.address.Clone(), discoveredDay = day
            };
        }

        /// <summary>
        /// Retour de mission, avant CampaignDistress.ApplyMission (qui termine l'appel) : un monde sauvé signe, un allié défendu scelle l'alliance.
        /// Un allié perdu est retiré par CampaignDistress, comme après un appel sans réponse.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, DiscoveryRules discovery)
        {
            TreatyRules rules = story?.Treaties;
            if (state == null || report == null || rules == null)
            {
                return;
            }
            IGateDestination world = null;
            bool isMine = false, isCall = CampaignDistress.IsDistress(state, report.destination);
            if (isCall)
            {
                if (!report.victory)
                {
                    report.treatyNews = FormatChange(Find(state, report.destination), TreatyChange.Broken, rules);
                    return;
                }
                world = state.distress.address;
            }
            else if (report.victory && report.inhabitants != null && report.inhabitants.freed && report.inhabitants.helped > 0)
            {
                world = FindWorld(state, report.destination, discovery);
                isMine = report.inhabitants.miners;
            }
            else if (report.victory && report.missionType == MissionType.Escort && report.envoy == Objectives.EnvoyKind.World)
            {
                world = FindWorld(state, report.destination, discovery); // étape 154
            }
            TreatyChange change = Sign(state, world, isMine, rules, isCall);
            report.treatyNews = FormatChange(Find(state, report.destination), change, rules);
        }

        /// <summary>Un monde où l'on peut retourner ; les adresses provisoires (vaisseau, épave, piste) n'en sont pas.</summary>
        private static IGateDestination FindWorld(CampaignState state, string designation, DiscoveryRules discovery)
        {
            IGateDestination found = state.discoveredAddresses?.Find(address => address != null && address.designation == designation);
            if (found != null || discovery == null)
            {
                return found;
            }
            foreach (IGateDestination destination in discovery.FixedDestinations)
            {
                if (destination != null && destination.Designation == designation)
                {
                    return destination;
                }
            }
            return null;
        }

        /// <summary>Bilan du mois : les matériaux de nos alliés.</summary>
        public static void ApplyMonth(CampaignState state, FundingReport report, TreatyRules rules)
        {
            if (state?.treaties == null || report == null || rules == null)
            {
                return;
            }
            report.treaties = state.treaties.Count;
            report.treatyNaquadah = GetTotal(state, TreatyGift.Naquadah, rules);
            report.treatyTrinium = GetTotal(state, TreatyGift.Trinium, rules);
            state.naquadah += report.treatyNaquadah;
            state.trinium += report.treatyTrinium;
        }

        /// <summary>Total de ce que nos alliés apportent pour ce don (matériaux par mois, ou %).</summary>
        public static int GetTotal(CampaignState state, TreatyGift gift, TreatyRules rules)
        {
            int total = 0;
            for (int i = 0; rules != null && state?.treaties != null && i < state.treaties.Count; i++)
            {
                total += state.treaties[i].gift == gift ? rules.GetAmount(state.treaties[i]) : 0;
            }
            return total;
        }

        /// <summary>Travail en plus de chaque salle de ce type qui fonctionne, en %.</summary>
        public static int GetSpeedPercent(CampaignState state, RoomType type, TreatyRules rules)
        {
            return type == RoomType.Infirmary ? GetTotal(state, TreatyGift.Healing, rules)
                : type == RoomType.Laboratory ? GetTotal(state, TreatyGift.Research, rules) : 0;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>« Forgerons : +5 trinium par mois ».</summary>
        public static string FormatGift(TreatyGift gift, int amount)
        {
            switch (gift)
            {
                case TreatyGift.Naquadah: return $"Mineurs : +{amount} naquadah par mois";
                case TreatyGift.Trinium: return $"Forgerons : +{amount} trinium par mois";
                case TreatyGift.Healing: return $"Guérisseurs : soins à l'infirmerie +{amount} %";
                case TreatyGift.Research: return $"Érudits : laboratoires +{amount} %";
                default: return $"Guetteurs : invasion ralentie de {amount} %";
            }
        }

        /// <summary>Ligne du rapport de mission (vide : aucun changement).</summary>
        internal static string FormatChange(Treaty treaty, TreatyChange change, TreatyRules rules)
        {
            if (treaty == null || change == TreatyChange.None || rules == null)
            {
                return string.Empty;
            }
            string gift = FormatGift(treaty.gift, rules.GetAmount(treaty));
            switch (change)
            {
                case TreatyChange.Signed: return $"Traité signé avec {treaty.designation}. {gift}.";
                case TreatyChange.Sealed: return $"Alliance scellée avec {treaty.designation} : son apport est doublé. {gift}.";
                default: return $"Notre allié {treaty.designation} est tombé, le traité est rompu. Nous perdons ses {char.ToLowerInvariant(gift[0])}{gift.Substring(1).Replace(" : ", " (")}).";
            }
        }

        /// <summary>Ligne du bilan mensuel (vide : aucun matériau).</summary>
        public static string FormatMonth(FundingReport report)
        {
            string materials = report != null ? CampaignMaterials.Format(report.treatyNaquadah, report.treatyTrinium) : string.Empty;
            return materials.Length == 0 ? string.Empty : $"Mondes alliés ({report.treaties}) : +{materials}";
        }

        /// <summary>Liste de la fenêtre ALLIANCES, un monde par paragraphe.</summary>
        public static string FormatList(CampaignState state, TreatyRules rules)
        {
            if (rules == null)
            {
                return string.Empty;
            }
            var text = new StringBuilder();
            if (Count(state) == 0)
            {
                text.Append("Aucun traité pour l'instant.\n");
            }
            for (int i = 0; i < Count(state); i++)
            {
                Treaty treaty = state.treaties[i];
                text.Append("<b>").Append(treaty.designation).Append("</b>   ").Append(FormatGift(treaty.gift, rules.GetAmount(treaty)));
                if (treaty.level >= TreatyRules.MaxLevel)
                {
                    text.Append("   <color=#FFD35A>alliance scellée</color>");
                }
                if (CampaignDistress.IsDistress(state, treaty.designation))
                {
                    text.Append($"   <color=#FF7F6E>ATTAQUÉ : {CampaignDistress.FormatTimeLeft(state)} pour répondre</color>");
                }
                text.Append("\n<size=18><color=#A8B4C0>Signé le ").Append(CampaignHistory.FormatDay(state, treaty.signedDay)).Append(". ").Append(treaty.description)
                    .Append("</color></size>\n\n");
            }
            return text.ToString().TrimEnd('\n');
        }

        /// <summary>Explication sous le titre.</summary>
        public static string FormatInfo(CampaignState state, TreatyRules rules)
        {
            return $"Mondes alliés : {Count(state)} sur {(rules != null ? rules.MaxWorlds : 0)}. Un monde signe quand vous répondez à son appel, "
                + "ou quand vous libérez son village ou sa mine sans tuer d'habitant.\n"
                + "L'ennemi s'en prend à nos alliés : le défendre double ce qu'il apporte, le perdre rompt le traité.";
        }
    }
}
