using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Spécialistes civils de la base (étape 108), tels qu'ils sont sauvegardés. Leur poste est noté dans chaque salle
    /// (BaseRoomRecord.specialist) : une salle démolie libère donc le sien.
    /// </summary>
    [Serializable]
    public sealed class StaffState
    {
        /// <summary>Un spécialiste est là dès le début (aussi dans les parties d'avant l'étape 108).</summary>
        public int count = 1;
        /// <summary>Mois du dernier engagement payé (CampaignFunding.GetMonthIndex) ; −1 : aucun.</summary>
        public int hiredMonth = -1;
    }

    /// <summary>Réglages des spécialistes (CampaignSettings).</summary>
    public sealed class StaffRules
    {
        /// <summary>Nombre de spécialistes au plus.</summary>
        public int MaxCount = 8;
        /// <summary>Prix d'un engagement ; un seul par mois.</summary>
        public int HireCost = 50000;
        /// <summary>Travail de la salle en plus, en %.</summary>
        public int SpeedPercent = 25;
        /// <summary>Énergie en plus d'un générateur.</summary>
        public int GeneratorEnergy = 3;
        /// <summary>Salles voisines (étape 141, RoomNeighbors) : travail en plus d'une salle bien placée, en %.</summary>
        public int NeighborPercent = 10;
        /// <summary>Énergie en plus d'un générateur à côté d'un autre (étape 141).</summary>
        public int NeighborEnergy = 2;
        /// <summary>E2PZ branché sur la base (étape 147, CampaignOutpost) : travail de chaque salle en plus, en %, et énergie en plus.</summary>
        public int OutpostPercent = 15;
        public int OutpostEnergy = 20;
        /// <summary>Traités avec nos alliés (étape 150 ; null : aucun) : guérisseurs à l'infirmerie, érudits au laboratoire.</summary>
        public TreatyRules Treaties;
        /// <summary>Confiance du gouvernement, au bilan du mois, à partir de laquelle il envoie un spécialiste.</summary>
        public int ReportConfidence = 70;
        /// <summary>Villageois sauvés d'une évacuation à partir desquels l'un d'eux nous rejoint.</summary>
        public int SavedVillagers = 8;
    }

    public enum StaffCheck
    {
        Ok,
        Unavailable,
        MaxReached,
        AlreadyThisMonth,
        NotEnoughMoney
    }

    /// <summary>
    /// Spécialistes civils (étape 108, comme les scientifiques et les ingénieurs de XCOM 2), logique pure et testable. Un spécialiste affecté
    /// à une salle la fait travailler plus vite ; il y en a moins que de salles, il faut donc choisir. Une salle désactivée n'en profite pas.
    /// </summary>
    public static class CampaignStaff
    {
        private static readonly List<BaseRoomRecord> DisabledBuffer = new List<BaseRoomRecord>();
        private static readonly StaffRules DefaultRules = new StaffRules();

        public static StaffState Ensure(CampaignState state) => state.staff ??= new StaffState();

        // ------------------------------------------------------------------
        // Postes
        // ------------------------------------------------------------------

        /// <summary>Vrai si un spécialiste est utile dans ce type de salle.</summary>
        public static bool CanWork(RoomType type)
        {
            switch (type)
            {
                case RoomType.Laboratory:
                case RoomType.TrainingCenter:
                case RoomType.Workshop:
                case RoomType.Supercomputer:
                case RoomType.Infirmary:
                case RoomType.SecurityPost:
                case RoomType.Generator:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Spécialistes sans poste.</summary>
        public static int CountFree(CampaignState state)
        {
            if (state?.facility?.rooms == null)
            {
                return 0;
            }
            int assigned = 0;
            foreach (BaseRoomRecord room in state.facility.rooms)
            {
                assigned += room != null && room.specialist ? 1 : 0;
            }
            return Math.Max(0, Ensure(state).count - assigned);
        }

        public static bool Assign(CampaignState state, BaseRoomRecord room, TechnologyRules rules)
        {
            if (room == null || room.specialist || !CanWork(room.type) || CountFree(state) <= 0)
            {
                return false;
            }
            room.specialist = true;
            CampaignResearch.RefreshGenerators(state, rules);
            return true;
        }

        public static bool Remove(CampaignState state, BaseRoomRecord room, TechnologyRules rules)
        {
            if (room == null || !room.specialist)
            {
                return false;
            }
            room.specialist = false;
            CampaignResearch.RefreshGenerators(state, rules);
            return true;
        }

        /// <summary>Salles de ce type qui fonctionnent avec un spécialiste.</summary>
        public static int CountActive(CampaignState state, RoomType type, Func<RoomType, RoomData> findRoom)
        {
            if (state?.facility?.rooms == null || findRoom == null)
            {
                return 0;
            }
            BaseRules.GetDisabledRooms(state.facility.rooms, findRoom, DisabledBuffer);
            int count = 0;
            foreach (BaseRoomRecord room in state.facility.rooms)
            {
                count += room != null && room.type == type && room.specialist && !DisabledBuffer.Contains(room) ? 1 : 0;
            }
            return count;
        }

        /// <summary>
        /// Vitesses en plus des salles actives de ce type, ajoutées, en % d'une salle : spécialiste (étape 108), bon voisinage (étape 141),
        /// E2PZ branché sur la base (étape 147) et savoir de nos alliés (étape 150).
        /// </summary>
        public static int GetExtraPercent(CampaignState state, RoomType type, StaffRules rules, Func<RoomType, RoomData> findRoom)
        {
            return rules == null ? 0 : CountActive(state, type, findRoom) * rules.SpeedPercent + RoomNeighbors.CountActive(state, type, findRoom) * rules.NeighborPercent
                + GetSharedPercent(state, type, rules, findRoom);
        }

        /// <summary>Effets qui valent pour chaque salle de ce type.</summary>
        private static int GetSharedPercent(CampaignState state, RoomType type, StaffRules rules, Func<RoomType, RoomData> findRoom)
        {
            int percent = CampaignOutpost.GetSpeedPercent(state, rules) + CampaignTreaties.GetSpeedPercent(state, type, rules.Treaties);
            if (percent <= 0 || state.facility?.rooms == null || findRoom == null)
            {
                return 0;
            }
            BaseRules.GetDisabledRooms(state.facility.rooms, findRoom, DisabledBuffer);
            return BaseRules.CountActiveRooms(state.facility.rooms, type, DisabledBuffer) * percent;
        }

        /// <summary>
        /// Heures de travail gagnées pendant les hours heures qui finissent à endHour (heures depuis le début de la campagne), à percent % de
        /// vitesse en plus. Compté depuis le début : avancer heure par heure ou d'un coup donne le même total.
        /// </summary>
        public static int GetExtraHours(int endHour, int hours, int percent)
        {
            return percent <= 0 || hours <= 0 ? 0 : endHour * percent / 100 - Math.Max(0, endHour - hours) * percent / 100;
        }

        /// <summary>Heures écoulées depuis le début de la campagne.</summary>
        public static int GetHour(CampaignState state) => state.day * BaseConstruction.HoursPerDay + state.hour;

        /// <summary>
        /// Salle à proposer pour un spécialiste libre : d'abord une salle au travail, sinon une salle qui peut en profiter (null : aucune).
        /// </summary>
        public static BaseRoomRecord SuggestRoom(CampaignState state, TechnologyRules rules)
        {
            if (state?.facility?.rooms == null || rules?.FindRoom == null)
            {
                return null;
            }
            BaseRules.GetDisabledRooms(state.facility.rooms, rules.FindRoom, DisabledBuffer);
            BaseRoomRecord best = null;
            int bestValue = 0;
            foreach (BaseRoomRecord room in state.facility.rooms)
            {
                if (room == null || room.specialist || !CanWork(room.type) || DisabledBuffer.Contains(room))
                {
                    continue;
                }
                int value = GetPriority(state, room.type, rules);
                if (value > bestValue)
                {
                    best = room;
                    bestValue = value;
                }
            }
            return best;
        }

        private static int GetPriority(CampaignState state, RoomType type, TechnologyRules rules)
        {
            switch (type)
            {
                case RoomType.Laboratory: return CampaignResearch.GetActive(state, ResearchBranch.Laboratory, rules) != null ? 9 : 4;
                case RoomType.Infirmary: return state.soldiers.Exists(soldier => soldier.status == SoldierStatus.Wounded) ? 8 : 2;
                case RoomType.Workshop: return state.production != null && state.production.Count > 0 ? 7 : 3;
                case RoomType.TrainingCenter: return CampaignResearch.GetActive(state, ResearchBranch.Training, rules) != null ? 6 : 2;
                case RoomType.Supercomputer: return 5;
                default: return 1;
            }
        }

        // ------------------------------------------------------------------
        // Arrivées
        // ------------------------------------------------------------------

        public static StaffCheck CheckHire(CampaignState state, StaffRules rules)
        {
            if (state == null || rules == null || state.IsCampaignOver)
            {
                return StaffCheck.Unavailable;
            }
            StaffState staff = Ensure(state);
            if (staff.count >= rules.MaxCount)
            {
                return StaffCheck.MaxReached;
            }
            if (staff.hiredMonth == CampaignFunding.GetMonthIndex(state.CurrentDate))
            {
                return StaffCheck.AlreadyThisMonth;
            }
            return state.budget < rules.HireCost ? StaffCheck.NotEnoughMoney : StaffCheck.Ok;
        }

        public static StaffCheck TryHire(CampaignState state, StaffRules rules)
        {
            StaffCheck check = CheckHire(state, rules);
            if (check == StaffCheck.Ok)
            {
                state.budget -= rules.HireCost;
                state.staff.count++;
                state.staff.hiredMonth = CampaignFunding.GetMonthIndex(state.CurrentDate);
            }
            return check;
        }

        /// <summary>Vrai si un spécialiste de plus peut rejoindre la base.</summary>
        internal static bool HasPlace(CampaignState state, StaffRules rules) => rules != null && Ensure(state).count < rules.MaxCount;

        /// <summary>Un spécialiste arrive sans être payé (faux : la base est au complet).</summary>
        internal static bool Join(CampaignState state, StaffRules rules)
        {
            if (!HasPlace(state, rules))
            {
                return false;
            }
            state.staff.count++;
            return true;
        }

        /// <summary>Après les bilans du mois : un gouvernement confiant nous envoie quelqu'un.</summary>
        public static void OnMonthlyReports(CampaignState state, int reports, StaffRules rules)
        {
            if (state == null || rules == null || reports <= 0 || state.IsCampaignOver || state.confidence < rules.ReportConfidence || !Join(state, rules))
            {
                return;
            }
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Specialist });
        }

        /// <summary>Village évacué : si beaucoup d'habitants sont sauvés, l'un d'eux travaille pour nous.</summary>
        public static void ApplyEvacuation(CampaignState state, MissionReport report, StaffRules rules)
        {
            report.specialistJoined = rules != null && report.villagersSaved >= rules.SavedVillagers && Join(state, rules);
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Specialist;

        public static string FormatNewsTitle() => "UN SPÉCIALISTE EN RENFORT";

        public static string FormatNewsBody(CampaignState state)
        {
            int free = CountFree(state);
            return "Le gouvernement est satisfait de nos résultats : il détache un spécialiste civil à la base.\n\n"
                + "Affectez-le à une salle pour qu'elle travaille plus vite : cliquez sur la salle, puis sur AFFECTER UN SPÉCIALISTE.\n\n"
                + $"Spécialistes : <b>{Ensure(state).count}</b>, dont {free} sans poste";
        }

        /// <summary>Ce qu'un spécialiste apporte à cette salle : « +25 % de vitesse ».</summary>
        public static string FormatEffect(RoomType type, StaffRules rules)
        {
            rules ??= DefaultRules;
            switch (type)
            {
                case RoomType.Generator: return $"+{rules.GeneratorEnergy} énergie";
                case RoomType.Infirmary: return $"+{rules.SpeedPercent} % de soins au lit";
                default: return $"+{rules.SpeedPercent} % de vitesse";
            }
        }

        /// <summary>Ligne de la fiche d'une salle (vide : un spécialiste n'y sert à rien).</summary>
        public static string FormatRoomStatus(BaseRoomRecord room, StaffRules rules)
        {
            if (room == null || !CanWork(room.type))
            {
                return string.Empty;
            }
            string effect = FormatEffect(room.type, rules);
            return room.specialist ? $"<color=#8FE08F>Spécialiste : {effect}</color>" : $"Aucun spécialiste ({effect})";
        }

        /// <summary>Texte du bouton de la fiche d'une salle, et s'il peut servir.</summary>
        public static string FormatButton(CampaignState state, BaseRoomRecord room, StaffRules rules, out bool usable)
        {
            usable = true;
            if (room != null && room.specialist)
            {
                return "RETIRER LE SPÉCIALISTE";
            }
            int free = CountFree(state);
            if (free > 0)
            {
                return free == 1 ? "AFFECTER UN SPÉCIALISTE" : $"AFFECTER UN SPÉCIALISTE ({free})";
            }
            StaffCheck check = CheckHire(state, rules);
            usable = check == StaffCheck.Ok;
            switch (check)
            {
                case StaffCheck.Ok: return $"ENGAGER UN SPÉCIALISTE ({CampaignRules.FormatBudget(rules.HireCost)})";
                case StaffCheck.NotEnoughMoney: return $"SPÉCIALISTE : {CampaignRules.FormatBudget(rules.HireCost)}";
                case StaffCheck.AlreadyThisMonth: return "SPÉCIALISTE : LE MOIS PROCHAIN";
                default: return "AUCUN SPÉCIALISTE LIBRE";
            }
        }
    }
}
