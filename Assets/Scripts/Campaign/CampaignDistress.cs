using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Campaign
{
    /// <summary>Appel à l'aide d'un monde allié (étape 49), sauvegardé dans la partie : son adresse et le temps pour y répondre.</summary>
    [Serializable]
    public sealed class DistressCall
    {
        public DiscoveredAddress address = new DiscoveredAddress();
        public int hoursLeft;
        /// <summary>Rafle (étape 105) : évacuer les habitants, au lieu de défendre le générateur du bouclier.</summary>
        public bool raid;
        /// <summary>Ce monde a signé un traité avec nous (étape 150).</summary>
        public bool allied;

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool IsActive => hoursLeft > 0 && address != null && !string.IsNullOrEmpty(address.designation);
    }

    /// <summary>Réglages des appels à l'aide (étape 49), créés par CampaignSettings.StoryRules.</summary>
    public sealed class DistressRules
    {
        /// <summary>Délai avant le premier appel, puis entre la fin d'un appel et le suivant, en jours (tirés au hasard entre les deux).</summary>
        public int FirstMinDays = 14;
        public int FirstMaxDays = 20;
        public int MinDays = 25;
        public int MaxDays = 40;
        /// <summary>Temps pour répondre, en jours.</summary>
        public int AnswerDays = 5;
        /// <summary>Chances sur 100 que l'appel soit une rafle, à la place d'une défense (étape 105).</summary>
        public int EvacuationChance;
        /// <summary>Chances sur 100 que l'appel vienne d'un monde allié, s'il y en a (étape 150).</summary>
        public int AlliedChance;
        /// <summary>Monde sauvé : confiance en plus de celle d'une victoire, matériaux offerts, crans retirés à l'invasion.</summary>
        public int SavedConfidence = 3;
        public int GiftNaquadah = 8;
        public int GiftTrinium = 4;
        public int InvasionReduction = 1;
        /// <summary>Monde perdu (mission échouée ou appel sans réponse) : confiance perdue, crans gagnés par l'invasion.</summary>
        public int LostConfidence = 5;
        public int InvasionAdvance = 1;
    }

    /// <summary>
    /// Appels à l'aide (étape 49), logique pure et testable. Comme les missions d'urgence de XCOM : de temps en temps, un village allié
    /// est attaqué et la porte propose une mission de défense pendant quelques jours. Répondre et gagner rapporte de la confiance et des
    /// matériaux, et retarde l'invasion ; perdre ou ne pas répondre coûte de la confiance et l'accélère.
    /// </summary>
    public static class CampaignDistress
    {
        public const string Detail = "Village attaqué par les troupes de Montu.";

        /// <summary>Hasard par défaut (les tests passent le leur).</summary>
        private static readonly Random SharedRandom = new Random();

        /// <summary>Adresse de l'appel en cours (null : aucun).</summary>
        public static IGateDestination GetDestination(CampaignState state)
        {
            return IsActive(state) ? state.distress.address : null;
        }

        public static bool IsActive(CampaignState state) => state?.distress != null && state.distress.IsActive;

        /// <summary>Vrai si cette adresse est celle de l'appel en cours : la mission y est une défense.</summary>
        public static bool IsDistress(CampaignState state, string designation)
        {
            return IsActive(state) && !string.IsNullOrEmpty(designation) && state.distress.address.designation == designation;
        }

        /// <summary>Le temps passe : un nouvel appel arrive, ou l'appel en cours reste sans réponse.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            DistressRules rules = story?.Distress;
            if (state == null || rules == null || discovery == null || hours <= 0 || !state.storyInitialized || state.IsCampaignOver)
            {
                return;
            }
            random ??= SharedRandom;
            for (int i = 0; i < hours; i++)
            {
                if (IsActive(state))
                {
                    state.distress.hoursLeft--;
                    if (state.distress.hoursLeft <= 0)
                    {
                        AddNews(state, StoryNewsType.DistressLost, state.distress.address.designation, CampaignTreaties.Find(state, state.distress.address.designation) != null ? 1 : 0);
                        Lose(state, story);
                    }
                    continue;
                }
                if (state.distressDelay <= 0)
                {
                    // Première fois (nouvelle partie, ou sauvegarde d'avant l'étape 49).
                    state.distressDelay = DrawDelay(rules.FirstMinDays, rules.FirstMaxDays, random);
                }
                state.distressDelay--;
                if (state.distressDelay == 0)
                {
                    StartCall(state, rules, discovery, random);
                }
            }
        }

        /// <summary>Un appel arrive : d'un de nos alliés (étape 150), ou d'une adresse au hasard, dans un des environnements des adresses découvertes.</summary>
        public static void StartCall(CampaignState state, DistressRules rules, DiscoveryRules discovery, Random random = null)
        {
            random ??= SharedRandom;
            Treaty ally = CampaignTreaties.DrawAttacked(state, rules.AlliedChance, random);
            DiscoveredAddress address = ally != null ? CampaignTreaties.CreateAddress(ally, Detail, state.day) : CampaignDiscovery.CreateAddress(state, discovery, random);
            if (ally == null)
            {
                address.description = $"{discovery.Environments[random.Next(discovery.Environments.Count)]}. {Detail}";
            }
            state.distress = new DistressCall
            {
                address = address, hoursLeft = Math.Max(1, rules.AnswerDays) * BaseConstruction.HoursPerDay,
                allied = ally != null, raid = rules.EvacuationChance > 0 && random.Next(100) < rules.EvacuationChance
            };
            AddNews(state, StoryNewsType.DistressCall, address.designation);
        }

        /// <summary>
        /// Retour d'une mission de défense : l'appel est terminé, le monde est sauvé ou perdu. L'invasion recule dans
        /// CampaignStory.ApplyMission, comme après un sabotage.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, Random random = null)
        {
            if (state == null || report == null || !IsDistress(state, report.destination))
            {
                return;
            }
            DistressRules rules = story?.Distress ?? new DistressRules();
            if (!report.victory)
            {
                report.distressLost = true;
                Lose(state, story, random);
                return;
            }
            bool raid = report.missionType == MissionType.Evacuation; // étape 105 : chaque habitant de plus compte
            int confidence = rules.SavedConfidence + (raid ? EvacuationRules.GetExtraConfidence(report.villagersSaved) : 0);
            state.confidence = Math.Clamp(state.confidence + confidence, 0, 100);
            report.giftNaquadah = rules.GiftNaquadah + (raid ? EvacuationRules.GetExtraGift(report.villagersSaved) : 0);
            report.giftTrinium = rules.GiftTrinium;
            state.naquadah += report.giftNaquadah;
            state.trinium += rules.GiftTrinium;
            if (raid)
            {
                CampaignStaff.ApplyEvacuation(state, report, story?.Staff); // étape 108
            }
            EndCall(state, rules, random);
        }

        private static void Lose(CampaignState state, StoryRules story, Random random = null)
        {
            DistressRules rules = story?.Distress ?? new DistressRules();
            state.confidence = Math.Clamp(state.confidence - rules.LostConfidence, 0, 100);
            CampaignStory.AdvanceInvasion(state, story, rules.InvasionAdvance);
            CampaignTreaties.Break(state, state.distress?.address?.designation); // étape 150
            EndCall(state, rules, random);
        }

        private static void EndCall(CampaignState state, DistressRules rules, Random random)
        {
            state.distress = new DistressCall();
            state.distressDelay = DrawDelay(rules.MinDays, rules.MaxDays, random ?? SharedRandom);
        }

        private static int DrawDelay(int minDays, int maxDays, Random random)
        {
            int min = Math.Max(1, minDays) * BaseConstruction.HoursPerDay;
            return random.Next(min, Math.Max(min, maxDays * BaseConstruction.HoursPerDay) + 1);
        }

        private static void AddNews(CampaignState state, StoryNewsType type, string designation, int brokenTreaty = 0)
        {
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = type, detail = designation, chapter = brokenTreaty });
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>« Appel à l'aide de G4K-731 — 4 j 6 h », ou vide.</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return IsActive(state) ? $"Appel à l'aide de {state.distress.address.designation} — {FormatTimeLeft(state)}" : string.Empty;
        }

        public static string FormatTimeLeft(CampaignState state)
        {
            return IsActive(state) ? CampaignMedical.FormatDuration(state.distress.hoursLeft) : string.Empty;
        }

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.DistressLost ? $"{news.detail} EST TOMBÉE" : "APPEL À L'AIDE";
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            DistressRules rules = story?.Distress ?? new DistressRules();
            if (news.type == StoryNewsType.DistressLost)
            {
                return $"Personne n'a répondu à l'appel de {news.detail}. La porte de la planète ne répond plus : les Jaffas de Montu y sont maîtres, "
                    + $"et ses habitants travaillent pour sa flotte.\n\nConfiance du gouvernement : −{rules.LostConfidence}\n"
                    + $"Préparatifs de l'invasion : +{rules.InvasionAdvance}" + (news.chapter > 0 ? "\nNotre traité avec ce monde est rompu." : string.Empty);
            }
            string time = IsDistress(state, news.detail) ? FormatTimeLeft(state) : $"{rules.AnswerDays} j";
            // Étape 150 : un monde qui a signé avec nous a plus à perdre, et plus à donner.
            bool isAlly = IsDistress(state, news.detail) && state.distress.allied;
            string village = isAlly ? "village allié" : "village";
            Treaty treaty = isAlly ? CampaignTreaties.Find(state, news.detail) : null;
            string gain = treaty != null && treaty.level < TreatyRules.MaxLevel ? "sauvé, il double ce qu'il nous apporte ; " : string.Empty; // déjà scellé : rien de plus à gagner
            string ally = isAlly ? $"\n\n<color=#FFD35A>Ce monde est notre allié : {gain}perdu, le traité est rompu.</color>" : string.Empty;
            if (IsDistress(state, news.detail) && state.distress.raid)
            {
                return $"Les Jaffas de Montu encerclent un {village} de {news.detail}. Ils emmènent ses habitants par les anneaux, un par un, pour en "
                    + "faire des esclaves ou des hôtes.\n\n"
                    + $"Envoyez une équipe : un soldat qui passe à côté d'un villageois l'envoie vers la porte. Il faut en sauver au moins {EvacuationRules.Needed} "
                    + $"sur {EvacuationRules.VillagerCount}. L'ennemi vous attend : pas d'approche discrète.\n\n"
                    + $"<b>Temps pour répondre : {time}</b> (bouton COMPOSER LA PORTE).\n\n"
                    + $"Village évacué : confiance, {rules.GiftNaquadah} naquadah (plus pour chaque habitant de plus) et {rules.GiftTrinium} trinium, invasion retardée.\n"
                    + "Village perdu ou appel sans réponse : confiance en baisse, invasion avancée." + ally;
            }
            return $"Un {village} de {news.detail} nous appelle. Les troupes de Montu se posent autour de lui, et le générateur de son bouclier "
                + "n'est pas encore prêt.\n\n"
                + "Envoyez une équipe pour protéger ce générateur jusqu'à ce que le bouclier se lève. Les ennemis arriveront en vagues, par des "
                + $"anneaux de transport.\n\n<b>Temps pour répondre : {time}</b> (bouton COMPOSER LA PORTE).\n\n"
                + $"Village sauvé : confiance, {rules.GiftNaquadah} naquadah et {rules.GiftTrinium} trinium, invasion retardée.\n"
                + "Village perdu ou appel sans réponse : confiance en baisse, invasion avancée." + ally;
        }

        /// <summary>Ligne du rapport de mission : « Village sauvé : 8 naquadah et 4 trinium offerts » (vide hors défense).</summary>
        public static string FormatReport(MissionReport report)
        {
            if (report == null || !MissionTypeRules.IsVillageCall(report.missionType))
            {
                return string.Empty;
            }
            string villagers = report.villagersTotal > 0 ? $"Villageois sauvés : {report.villagersSaved} sur {report.villagersTotal}. " : string.Empty;
            if (report.distressLost)
            {
                return villagers + "Village perdu : la confiance baisse et les préparatifs de l'invasion avancent.";
            }
            string gift = CampaignMaterials.Format(report.giftNaquadah, report.giftTrinium);
            string text = gift.Length > 0 ? villagers + "Village sauvé, offert par ses habitants : " + gift : villagers.TrimEnd();
            return report.specialistJoined ? text + "\nUn villageois rejoint la base comme spécialiste civil." : text;
        }
    }
}
