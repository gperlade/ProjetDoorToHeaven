using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Moment du parcours d'un soldat (étape 166). Numéros enregistrés dans les sauvegardes : ne jamais les changer.</summary>
    public enum SoldierEventType
    {
        Joined = 0,
        FirstMission = 1,
        Promotion = 2,
        Wounded = 3,
        Died = 4,
        Captured = 5,
        Freed = 6,
        /// <summary>Capturé et jamais revenu.</summary>
        Lost = 7,
        Medal = 8,
        Trauma = 9,
        Overcome = 10,
        AncientPower = 11,
        Host = 12,
        Paired = 13,
        PartnerLost = 14,
        Nickname = 15,
        Kills = 16
    }

    /// <summary>Une ligne du parcours : ce qui est arrivé, quel jour, et où.</summary>
    [Serializable]
    public sealed class SoldierEvent
    {
        public SoldierEventType type;
        public int day;
        /// <summary>« sur G5X-204 », « à la base » ; vide en dehors d'une mission.</summary>
        public string place = string.Empty;
        /// <summary>Grade, décoration, séquelle ou nombre d'ennemis, selon le type.</summary>
        public int value;
        /// <summary>Nom d'un coéquipier, d'un symbiote ou surnom, selon le type.</summary>
        public string detail = string.Empty;
    }

    /// <summary>
    /// Parcours d'un soldat (étape 166) : les lignes, et le dernier état connu. SoldierDiaries compare cet état à celui du soldat
    /// et écrit ce qui a changé : les autres systèmes n'ont rien à signaler.
    /// </summary>
    [Serializable]
    public sealed class SoldierDiary
    {
        public bool started;
        /// <summary>Nombre qui choisit la biographie : elle ne change pas si le soldat est renommé.</summary>
        public int seed;
        public List<SoldierEvent> events = new List<SoldierEvent>();
        public SoldierStatus status;
        public int missions;
        public int kills;
        public int rank;
        public int medals;
        public SoldierTrauma trauma;
        public bool hardened;
        public string power = string.Empty;
        public string symbiote = string.Empty;
        public string nickname = string.Empty;
        public int partnerId;
    }

    /// <summary>Tient à jour le parcours de tous les soldats, et l'écrit pour la fenêtre PARCOURS.</summary>
    public static class SoldierDiaries
    {
        private static readonly int[] KillMilestones = { 10, 25, 50, 100 };
        private const string DateColor = "#9FB4C7";
        private const string LossColor = "#FF8C7A";
        private const string PrideColor = "#FFD37A";

        /// <summary>Au-delà, le milieu du parcours est résumé : les débuts et la suite récente restent.</summary>
        internal const int MaxLines = 26;
        private const int FirstLines = 4;

        /// <summary>
        /// Écrit ce qui a changé depuis le dernier appel. report : la mission dont il est question ; sans elle, une blessure ou un repos
        /// à l'infirmerie n'est pas noté (éveil d'un pouvoir, cure).
        /// </summary>
        public static void Update(CampaignState state, MissionReport report = null)
        {
            if (state?.soldiers == null)
            {
                return;
            }
            string place = FormatPlace(report);
            foreach (SoldierRecord soldier in state.soldiers)
            {
                UpdateOne(state, soldier, report != null, place);
            }
        }

        private static void UpdateOne(CampaignState state, SoldierRecord soldier, bool onMission, string place)
        {
            SoldierDiary diary = soldier.diary ??= new SoldierDiary();
            diary.events ??= new List<SoldierEvent>();
            SoldierRecord partner = CampaignBonds.FindPartner(state, soldier.id);
            int partnerId = partner != null && partner.IsAlive ? partner.id : 0;
            if (!diary.started)
            {
                Start(state, soldier, diary);
            }
            else
            {
                AddMissionEvents(state, soldier, diary, onMission, place);
                AddCareerEvents(state, soldier, diary);
                AddPairEvents(state, diary, partner, partnerId, soldier.IsAlive);
            }
            Remember(soldier, diary, partnerId);
        }

        private static void Start(CampaignState state, SoldierRecord soldier, SoldierDiary diary)
        {
            diary.started = true;
            diary.seed = SoldierBiography.GetSeed(soldier);
            if (soldier.missions == 0 && soldier.IsInService)
            {
                Add(state, diary, SoldierEventType.Joined); // sinon la partie est plus ancienne que l'étape 166 : la date n'est pas connue
            }
        }

        private static void AddMissionEvents(CampaignState state, SoldierRecord soldier, SoldierDiary diary, bool onMission, string place)
        {
            if (diary.missions == 0 && soldier.missions > 0)
            {
                Add(state, diary, SoldierEventType.FirstMission, place);
            }
            foreach (int milestone in KillMilestones)
            {
                if (diary.kills < milestone && soldier.kills >= milestone)
                {
                    Add(state, diary, SoldierEventType.Kills, place, milestone);
                }
            }
            if (diary.status == soldier.status)
            {
                return;
            }
            if (diary.status == SoldierStatus.Captured)
            {
                Add(state, diary, soldier.IsAlive ? SoldierEventType.Freed : SoldierEventType.Lost, soldier.IsAlive ? place : string.Empty);
            }
            else if (soldier.status == SoldierStatus.Captured)
            {
                Add(state, diary, SoldierEventType.Captured, place);
            }
            else if (soldier.status == SoldierStatus.Dead)
            {
                Add(state, diary, SoldierEventType.Died, place, soldier.missions);
            }
            else if (soldier.status == SoldierStatus.Wounded && onMission)
            {
                Add(state, diary, SoldierEventType.Wounded, place);
            }
        }

        private static void AddCareerEvents(CampaignState state, SoldierRecord soldier, SoldierDiary diary)
        {
            if (soldier.rank > diary.rank)
            {
                Add(state, diary, SoldierEventType.Promotion, string.Empty, soldier.rank);
            }
            for (int i = diary.medals; soldier.medals != null && i < soldier.medals.Count; i++)
            {
                Add(state, diary, SoldierEventType.Medal, string.Empty, (int)soldier.medals[i].type);
            }
            if (soldier.trauma != diary.trauma && soldier.trauma != SoldierTrauma.None)
            {
                Add(state, diary, SoldierEventType.Trauma, string.Empty, (int)soldier.trauma);
            }
            if (soldier.hardened && !diary.hardened)
            {
                Add(state, diary, SoldierEventType.Overcome);
            }
            if (!string.IsNullOrEmpty(soldier.ancientPower) && string.IsNullOrEmpty(diary.power))
            {
                Add(state, diary, SoldierEventType.AncientPower);
            }
            if (!string.IsNullOrEmpty(soldier.symbiote) && string.IsNullOrEmpty(diary.symbiote))
            {
                Add(state, diary, SoldierEventType.Host, string.Empty, 0, soldier.symbiote);
            }
            if (!string.IsNullOrEmpty(soldier.nickname) && string.IsNullOrEmpty(diary.nickname))
            {
                Add(state, diary, SoldierEventType.Nickname, string.Empty, 0, soldier.nickname);
            }
        }

        private static void AddPairEvents(CampaignState state, SoldierDiary diary, SoldierRecord partner, int partnerId, bool isAlive)
        {
            if (!isAlive || partnerId == diary.partnerId)
            {
                return;
            }
            SoldierRecord former = diary.partnerId > 0 ? state.FindSoldier(diary.partnerId) : null;
            if (former != null && !former.IsAlive)
            {
                Add(state, diary, SoldierEventType.PartnerLost, string.Empty, 0, former.FullName);
            }
            if (partnerId > 0)
            {
                Add(state, diary, SoldierEventType.Paired, string.Empty, 0, partner.FullName);
            }
        }

        private static void Remember(SoldierRecord soldier, SoldierDiary diary, int partnerId)
        {
            diary.status = soldier.status;
            diary.missions = soldier.missions;
            diary.kills = soldier.kills;
            diary.rank = soldier.rank;
            diary.medals = soldier.medals != null ? soldier.medals.Count : 0;
            diary.trauma = soldier.trauma;
            diary.hardened = soldier.hardened;
            diary.power = soldier.ancientPower;
            diary.symbiote = soldier.symbiote;
            diary.nickname = soldier.nickname;
            diary.partnerId = partnerId;
        }

        private static void Add(CampaignState state, SoldierDiary diary, SoldierEventType type, string place = "", int value = 0, string detail = "")
        {
            diary.events.Add(new SoldierEvent { type = type, day = state.day, place = place, value = value, detail = detail });
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        private static string FormatPlace(MissionReport report)
        {
            if (report == null)
            {
                return string.Empty;
            }
            if (report.missionType == MissionType.BaseDefense || report.missionType == MissionType.Recapture)
            {
                return "à la base";
            }
            return string.IsNullOrEmpty(report.destination) ? string.Empty : "sur " + report.destination;
        }

        /// <summary>Tout le parcours, une ligne par moment : « 12 mars 2027 — Première mission, sur G5X-204 ».</summary>
        public static string Format(CampaignState state, SoldierRecord soldier, ProgressionRules rules)
        {
            List<SoldierEvent> events = soldier?.diary?.events;
            if (events == null || events.Count == 0)
            {
                return "Rien de noté pour l'instant : cette partie a commencé avant que les parcours soient écrits.";
            }
            var text = new StringBuilder();
            int hidden = events.Count > MaxLines ? events.Count - MaxLines + 1 : 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (hidden > 0 && i == FirstLines)
                {
                    text.Append($"<color={DateColor}>… {hidden} autres moments …</color>\n");
                    i += hidden;
                }
                text.Append($"<color={DateColor}>{FormatDay(state, events[i].day)}</color> — {FormatEvent(soldier, events[i], rules)}\n");
            }
            return text.ToString().TrimEnd('\n');
        }

        private static string FormatDay(CampaignState state, int day)
        {
            return CampaignRules.FormatDate(new DateTime(state.startYear, state.startMonth, state.startDay).AddDays(day));
        }

        /// <summary>Phrases sans accord : le jeu ne connaît pas le genre des soldats.</summary>
        internal static string FormatEvent(SoldierRecord soldier, SoldierEvent entry, ProgressionRules rules)
        {
            string place = string.IsNullOrEmpty(entry.place) ? string.Empty : ", " + entry.place;
            switch (entry.type)
            {
                case SoldierEventType.Joined: return "Arrivée à la base";
                case SoldierEventType.FirstMission: return "Première mission" + place;
                case SoldierEventType.Promotion:
                    return "Promotion : " + CampaignProgression.GetRankTitle(soldier, entry.value, rules).name;
                case SoldierEventType.Wounded: return "Blessure" + place;
                case SoldierEventType.Died:
                    return $"<color={LossColor}>Mort au combat{place}{(entry.value == 0 ? ", dès la première mission" : string.Empty)}</color>";
                case SoldierEventType.Captured: return $"<color={LossColor}>Capture par l'ennemi{place}</color>";
                case SoldierEventType.Freed: return "Retour de captivité" + (place.Length > 0 ? ", après le sauvetage " + entry.place : string.Empty);
                case SoldierEventType.Lost: return $"<color={LossColor}>Disparition aux mains de l'ennemi</color>";
                case SoldierEventType.Medal: return $"<color={PrideColor}>Décoration : {CampaignMedals.GetName((MedalType)entry.value)}</color>";
                case SoldierEventType.Trauma: return "Séquelle : " + TraumaEffects.GetLabel((SoldierTrauma)entry.value);
                case SoldierEventType.Overcome: return "Séquelle surmontée";
                case SoldierEventType.AncientPower: return $"<color={PrideColor}>Éveil d'un pouvoir des Anciens</color>";
                case SoldierEventType.Host: return $"Union avec {entry.detail}, symbiote de la Tok'ra";
                case SoldierEventType.Paired: return "Binôme avec " + entry.detail;
                case SoldierEventType.PartnerLost: return $"<color={LossColor}>Perte de son binôme, {entry.detail}</color>";
                case SoldierEventType.Nickname: return $"Surnom : « {entry.detail} »";
                case SoldierEventType.Kills: return $"{entry.value}e ennemi éliminé{place}";
                default: return string.Empty;
            }
        }
    }
}
