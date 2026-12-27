using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Fenêtre de la base où se règle une ligne de la liste « À FAIRE ».</summary>
    public enum AgendaTarget
    {
        Gate,
        Personnel,
        Laboratory,
        Training,
        Workshop,
        Expedition,
        Directive,
        Staff,
        /// <summary>L'al'kesh au-dessus de la Terre (étape 174) : la fenêtre INTERCEPTION.</summary>
        Interception
    }

    /// <summary>Une ligne de la liste « À FAIRE ».</summary>
    public readonly struct AgendaItem
    {
        public AgendaTarget Target { get; }
        public string Text { get; }
        /// <summary>Une occasion va passer : la ligne est en rouge.</summary>
        public bool IsUrgent { get; }
        /// <summary>Adresse à choisir dans la fenêtre de la porte (vide : aucune en particulier).</summary>
        public string Designation { get; }

        public AgendaItem(AgendaTarget target, string text, bool urgent = false, string designation = "")
        {
            Target = target;
            Text = text;
            IsUrgent = urgent;
            Designation = designation ?? string.Empty;
        }
    }

    /// <summary>
    /// Liste « À FAIRE » de la base (étape 95), logique pure testée : ce qui attend une décision du joueur et peut être fait tout de suite. Une
    /// salle à l'arrêt n'y figure que si elle a vraiment quelque chose à faire ; une adresse, que si elle va bientôt disparaître.
    /// </summary>
    public static class CampaignAgenda
    {
        /// <summary>Une adresse provisoire devient urgente quand il lui reste ce temps ou moins.</summary>
        public const int UrgentHours = 3 * BaseConstruction.HoursPerDay;

        /// <summary>Soldats en état de partir en dessous desquels il faut recruter ou attendre.</summary>
        public const int MinReadySoldiers = 4;

        /// <summary>Remplit result (vidée d'abord), le plus pressé en premier.</summary>
        public static void Collect(CampaignState state, CampaignSettings settings, List<AgendaItem> result)
        {
            result.Clear();
            if (state?.facility == null || settings == null || state.IsCampaignOver || CampaignBaseAttack.IsUnderAttack(state))
            {
                return; // base attaquée : il n'y a qu'une chose à faire, et l'écran le dit déjà
            }
            AddScout(state, settings, result);
            AddDeadlines(state, result);
            if (CampaignDirectives.IsPending(state))
            {
                result.Add(new AgendaItem(AgendaTarget.Directive, "Directive du mois à choisir")); // étape 98
            }
            AddSoldiers(state, settings, result);
            AddRooms(state, settings, result);
            int free = CampaignStaff.CountFree(state); // étape 108
            if (free > 0 && CampaignStaff.SuggestRoom(state, settings.TechnologyRules) != null)
            {
                result.Add(new AgendaItem(AgendaTarget.Staff, free == 1 ? "1 spécialiste sans poste" : $"{free} spécialistes sans poste"));
            }
        }

        /// <summary>
        /// Al'kesh au-dessus de la Terre (étape 174) : l'intercepter si un F-302 est prêt, sinon en construire un s'il peut être fini à temps.
        /// </summary>
        private static void AddScout(CampaignState state, CampaignSettings settings, List<AgendaItem> result)
        {
            AirspaceRules rules = settings.StoryRules?.Airspace;
            int hours = rules != null ? CampaignAirspace.GetScoutHours(state, rules) : 0;
            if (hours <= 0)
            {
                return;
            }
            if (CampaignAirspace.CanIntercept(state))
            {
                result.Add(new AgendaItem(AgendaTarget.Interception, $"Al'kesh à intercepter : encore {CampaignMedical.FormatDuration(hours)}", true));
                return;
            }
            TechnologyRules technology = settings.TechnologyRules;
            if (technology == null || CampaignAirspace.CountOwnedOrOrdered(state, technology) > 0)
            {
                return; // en réparation ou déjà commandé : il n'y a qu'à attendre
            }
            foreach (WorkshopRecipe recipe in technology.Recipes)
            {
                if (recipe.IsFighter && recipe.Days * BaseConstruction.HoursPerDay <= hours && CampaignWorkshop.Check(state, recipe, technology) == ProductionCheck.Ok)
                {
                    result.Add(new AgendaItem(AgendaTarget.Workshop, $"Al'kesh : construire un F-302 ({recipe.Days} j)", true));
                    return;
                }
            }
        }

        /// <summary>Adresses provisoires qui vont disparaître : prisonnier, appel à l'aide, opération ennemie, vaisseau, Réplicateurs.</summary>
        private static void AddDeadlines(CampaignState state, List<AgendaItem> result)
        {
            if (state.captives != null)
            {
                foreach (CapturedSoldier captive in state.captives)
                {
                    AddDeadline("Soldat prisonnier", captive.address, captive.hoursLeft, result);
                }
            }
            if (CampaignDistress.IsActive(state))
            {
                AddDeadline("Appel à l'aide", state.distress.address, state.distress.hoursLeft, result);
            }
            if (state.operation != null && state.operation.IsPrepared)
            {
                AddDeadline("Opération ennemie", state.operation.address, state.operation.hoursLeft, result);
            }
            if (CampaignShips.IsActive(state))
            {
                AddDeadline("Ha'tak à aborder", state.ship.address, state.ship.hoursLeft, result);
            }
            if (CampaignAirspace.HasWreck(state))
            {
                AddDeadline("Épave d'al'kesh", state.airspace.wreck, state.airspace.wreckHours, result); // étape 138
            }
            if (CampaignTrust.IsFound(state))
            {
                AddDeadline("Base du Trust", state.trust.address, state.trust.hoursLeft, result); // étape 145
            }
            if (CampaignOutpost.IsFound(state))
            {
                AddDeadline("Avant-poste des Anciens", state.outpost.address, state.outpost.hoursLeft, result); // étape 147
            }
            if (CampaignReplicators.IsActive(state))
            {
                AddDeadline("Réplicateurs", state.replicators.address, state.replicators.hoursLeft, result);
            }
        }

        private static void AddDeadline(string title, DiscoveredAddress address, int hoursLeft, List<AgendaItem> result)
        {
            if (address != null && !string.IsNullOrEmpty(address.designation) && hoursLeft > 0 && hoursLeft <= UrgentHours)
            {
                result.Add(new AgendaItem(AgendaTarget.Gate, $"{title} : encore {CampaignMedical.FormatDuration(hoursLeft)}", true, address.designation));
            }
        }

        private static void AddSoldiers(CampaignState state, CampaignSettings settings, List<AgendaItem> result)
        {
            int promotions = 0, ready = 0, carriers = 0, traumas = 0;
            StoryRules story = settings.StoryRules;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (!soldier.IsInService)
                {
                    continue;
                }
                promotions += CampaignProgression.GetPendingChoices(soldier) > 0 ? 1 : 0;
                ready += soldier.status == SoldierStatus.Active ? 1 : 0;
                traumas += CampaignTrauma.Check(state, soldier, settings.MedicalRules.Trauma) == TreatmentCheck.Ok ? 1 : 0;
                carriers += CanAwaken(state, soldier, story?.Ancients) ? 1 : 0;
            }
            if (promotions > 0)
            {
                result.Add(new AgendaItem(AgendaTarget.Personnel, promotions == 1 ? "1 promotion à choisir" : $"{promotions} promotions à choisir"));
            }
            if (CampaignTactics.ShouldRemind(state, settings.ProgressionRules, settings.TechnologyRules))
            {
                result.Add(new AgendaItem(AgendaTarget.Personnel, CampaignTactics.FormatPoints(state.tacticsPoints) + " à dépenser")); // étape 114
            }
            if (ready < MinReadySoldiers && CanRecruit(state, settings))
            {
                result.Add(new AgendaItem(AgendaTarget.Personnel, ready == 0 ? "Aucun soldat prêt : recruter"
                    : ready == 1 ? "1 seul soldat prêt : recruter" : $"{ready} soldats prêts : recruter"));
            }
            if (CountSarcophagusPatients(state, settings.MedicalRules) is int patients && patients > 0)
            {
                result.Add(new AgendaItem(AgendaTarget.Personnel, patients == 1 ? "Sarcophage prêt : 1 blessé" : $"Sarcophage prêt : {patients} blessés")); // étape 115
            }
            if (traumas > 0)
            {
                result.Add(new AgendaItem(AgendaTarget.Personnel, traumas == 1 ? "1 séquelle à soigner" : $"{traumas} séquelles à soigner"));
            }
            if (carriers > 0)
            {
                result.Add(new AgendaItem(AgendaTarget.Personnel, carriers == 1 ? "1 porteur du gène à éveiller" : $"{carriers} porteurs du gène à éveiller"));
            }
        }

        /// <summary>Blessés pour plusieurs jours que le sarcophage peut guérir sans risque.</summary>
        private static int CountSarcophagusPatients(CampaignState state, MedicalRules medical)
        {
            int count = 0;
            int beds = CampaignMedical.GetBeds(state, medical);
            foreach (SoldierRecord soldier in state.soldiers)
            {
                count += CampaignSarcophagus.Check(state, soldier, medical) == SarcophagusCheck.Ok && CampaignSarcophagus.GetRisk(soldier, medical.Sarcophagus) == 0
                    && CampaignMedical.GetRemainingHours(soldier, CampaignMedical.HasBed(state, soldier, beds), medical) > UrgentHours ? 1 : 0;
            }
            return count;
        }

        /// <summary>Vrai si un candidat peut être engagé tout de suite : un lit libre et de quoi le payer.</summary>
        private static bool CanRecruit(CampaignState state, CampaignSettings settings)
        {
            var disabled = new List<BaseRoomRecord>();
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabled);
            int beds = BaseRules.GetActiveCapacity(state.facility.rooms, RoomType.Barracks, settings.FindRoom, disabled);
            for (int i = 0; i < state.candidates.Count; i++)
            {
                if (CampaignRecruitment.CheckRecruit(state, i, settings.RecruitmentRules, beds) == RecruitCheck.Ok)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool CanAwaken(CampaignState state, SoldierRecord soldier, AncientRules rules)
        {
            if (rules == null || rules.Powers.Count == 0)
            {
                return false;
            }
            return CampaignAncients.Check(state, soldier, rules.Powers[0].name, rules) == AwakeningCheck.Ok;
        }

        private static void AddRooms(CampaignState state, CampaignSettings settings, List<AgendaItem> result)
        {
            TechnologyRules technology = settings.TechnologyRules;
            ResearchData breakthrough = CampaignInsights.GetBreakthrough(state, technology); // étape 107
            if (breakthrough != null)
            {
                int left = state.insights.breakthroughHours;
                result.Add(new AgendaItem(AgendaTarget.Laboratory, $"Percée : encore {CampaignMedical.FormatDuration(left)}", left <= UrgentHours));
            }
            else if (IsIdle(state, ResearchBranch.Laboratory, technology))
            {
                result.Add(new AgendaItem(AgendaTarget.Laboratory, "Laboratoire sans recherche"));
            }
            if (IsIdle(state, ResearchBranch.Training, technology))
            {
                result.Add(new AgendaItem(AgendaTarget.Training, "Aucun programme d'entraînement"));
            }
            if ((state.production == null || state.production.Count == 0) && CanProduce(state, technology))
            {
                result.Add(new AgendaItem(AgendaTarget.Workshop, "Atelier à l'arrêt"));
            }
            if (CampaignExpedition.IsOpen(state) && !CampaignExpedition.IsActive(state) && state.expedition.offers != null && state.expedition.offers.Count > 0)
            {
                result.Add(new AgendaItem(AgendaTarget.Expedition, "Aucune expédition en cours"));
            }
        }

        /// <summary>Vrai si aucun projet n'avance dans cette branche, alors qu'on pourrait en lancer un tout de suite.</summary>
        private static bool IsIdle(CampaignState state, ResearchBranch branch, TechnologyRules rules)
        {
            if (rules == null || CampaignResearch.GetActive(state, branch, rules) != null)
            {
                return false;
            }
            foreach (ResearchData project in rules.Projects)
            {
                if (project != null && project.Branch == branch && CampaignResearch.Check(state, project, rules) == ResearchCheck.Ok)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool CanProduce(CampaignState state, TechnologyRules rules)
        {
            if (rules == null)
            {
                return false;
            }
            foreach (WorkshopRecipe recipe in rules.Recipes)
            {
                if (recipe != null && CampaignWorkshop.Check(state, recipe, rules) == ProductionCheck.Ok)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
