using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages du renfort du commandement (étape 50), créés par CampaignSettings.StoryRules.</summary>
    public sealed class SupportRules
    {
        public SupportRules(int soldiers, int delayDays, string armorId, RecruitmentRules recruitment, Func<CampaignState, int> volunteerRank = null,
            long emergencyBudget = 0)
        {
            EmergencyBudget = Math.Max(0, emergencyBudget);
            Soldiers = Math.Max(1, soldiers);
            DelayHours = Math.Max(1, delayDays) * BaseConstruction.HoursPerDay;
            ArmorId = armorId ?? string.Empty;
            Recruitment = recruitment;
            VolunteerRank = volunteerRank;
        }

        /// <summary>Le renfort arrive quand il reste moins de soldats que ce nombre, et ramène la base à ce nombre.</summary>
        public int Soldiers { get; }
        /// <summary>Délai avant de pouvoir recevoir un autre renfort.</summary>
        public int DelayHours { get; }
        /// <summary>Armure ajoutée au stock pour chaque volontaire (vide : aucune).</summary>
        public string ArmorId { get; }
        /// <summary>Fonds d'urgence (étape 88) : le budget est ramené à cette somme quand un renfort part (0 : jamais).</summary>
        public long EmergencyBudget { get; }
        public RecruitmentRules Recruitment { get; }
        /// <summary>Grade des volontaires dans cette partie (étape 57 ; null : débutants).</summary>
        public Func<CampaignState, int> VolunteerRank { get; }
    }

    /// <summary>
    /// Renfort du commandement (étape 50), logique pure et testable. Perdre une équipe entière reste un coup dur, mais ne doit pas
    /// condamner la campagne : s'il ne reste presque plus de soldats, des volontaires gratuits arrivent, au plus une fois par mois.
    /// </summary>
    public static class CampaignSupport
    {
        private static readonly Random SharedRandom = new Random();

        /// <summary>
        /// Grade des volontaires selon le niveau de menace (étape 57) : débutants aux niveaux 1 et 2, puis une promotion de plus tous les
        /// deux niveaux. Des débutants envoyés contre des gardes d'élite ne feraient que mourir à leur tour.
        /// </summary>
        public static int GetVolunteerRank(int threatLevel) => Math.Max(0, (threatLevel - 1) / 2);

        /// <summary>Le temps passe : le délai diminue, et des volontaires partent s'il manque des soldats. Retourne leur nombre.</summary>
        public static int Progress(CampaignState state, int hours, StoryRules story, Random random = null)
        {
            SupportRules rules = story?.Support;
            if (state == null || rules == null || hours <= 0 || state.IsCampaignOver)
            {
                return 0;
            }
            state.supportDelay = Math.Max(0, state.supportDelay - hours);
            int missing = rules.Soldiers - CampaignRecruitment.GetOccupiedBeds(state); // vivants et recrues en route
            if (missing <= 0 || state.supportDelay > 0)
            {
                return 0;
            }
            int rank = rules.VolunteerRank != null ? Math.Max(0, rules.VolunteerRank(state)) : 0;
            int sent = CampaignRecruitment.SendVolunteers(state, missing, rules.Recruitment, random ?? SharedRandom, rank);
            if (sent == 0)
            {
                return 0;
            }
            CampaignArmory.AddStock(state, rules.ArmorId, sent);
            state.supportDelay = rules.DelayHours;
            long grant = Math.Max(0, rules.EmergencyBudget - state.budget); // étape 88
            state.budget += grant;
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Support, chapter = sent, detail = grant > 0 ? $"{rank}|{grant}" : rank > 0 ? rank.ToString() : string.Empty });
            return sent;
        }

        public static string FormatNewsTitle() => "RENFORT DU COMMANDEMENT";

        public static string FormatNewsBody(StoryNews news, StoryRules story)
        {
            SupportRules rules = story?.Support;
            bool several = news.chapter > 1;
            string arrival = rules?.Recruitment != null && rules.Recruitment.ArrivalHours > 0
                ? $"dans {CampaignMedical.FormatDuration(rules.Recruitment.ArrivalHours)}"
                : "tout de suite";
            string armor = !string.IsNullOrEmpty(rules?.ArmorId)
                ? several ? " Une armure pour chacun est déjà à l'armurerie." : " Une armure est déjà à l'armurerie."
                : string.Empty;
            string[] details = (news.detail ?? string.Empty).Split('|'); // « grade », ou « grade|fonds d'urgence » (étape 88)
            string grant = details.Length > 1 && long.TryParse(details[1], out long money) && money > 0
                ? $"\n\n<b>Fonds d'urgence : +{CampaignRules.FormatBudget(money)}</b>, pour racheter de quoi vous battre."
                : string.Empty;
            string experience = int.TryParse(details[0], out int rank) && rank > 0
                ? (several ? " Ce sont des soldats expérimentés : ils arrivent avec " : " C'est un soldat expérimenté : il arrive avec ")
                    + (rank > 1 ? $"{rank} promotions déjà gagnées" : "une promotion déjà gagnée") + (several ? " chacun." : ".")
                : string.Empty;
            return "Il ne reste presque plus de soldats à la base. Le commandement ne laissera pas la porte des étoiles sans défense.\n\n"
                + $"<b>{news.chapter} volontaire{(several ? "s" : string.Empty)}</b> {(several ? "arriveront" : "arrivera")} {arrival}, sans frais.{experience}{armor}{grant}\n\n"
                + "Ce soutien reste exceptionnel : pas plus d'une fois par mois. Pensez à recruter et à replier l'équipe quand un combat tourne mal.";
        }
    }
}
