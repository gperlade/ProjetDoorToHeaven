using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>Situations de la base qui déclenchent un conseil (étape 60). Textes : TipCatalog.</summary>
    [DisallowMultipleComponent]
    public sealed class BaseTips : TipWatcher
    {
        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseConstructionController construction;
        [Tooltip("Liste des constructions, ouverte par le bouton CONSTRUIRE.")]
        [SerializeField] private GameObject buildList;

        private FundingReportHud news;
        private MissionReportHud missionReport;
        private GateScreenHud gate;
        private SquadPreparationHud squad;
        private PersonnelHud personnel;
        private SoldierSheetHud sheet;
        private TechnologyHud technology;
        private WorkshopHud workshop;
        private TradeHud trade;
        private ExpeditionHud expedition;
        private StoryHud story;
        private AllianceHud alliances; // créée au lancement : cherchée la première fois qu'elle sert

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void ConfigureBase(CampaignSettings campaignSettings, BaseConstructionController constructionController, GameObject buildListPanel)
        {
            settings = campaignSettings;
            construction = constructionController;
            buildList = buildListPanel;
        }

        /// <summary>Soldats vivants à partir desquels deux équipes peuvent se relayer (conseil des équipes SG, étape 126).</summary>
        private const int SoldiersForTwoTeams = 7;

        private static CampaignState State => CampaignSession.Current;

        private AgendaHud agenda; // créée au lancement par BaseScreenView (étape 95)
        private DirectiveHud directive; // idem (étape 98)

        /// <summary>Vrai si aucune fenêtre n'est ouverte : les conseils généraux attendent ce moment.</summary>
        private bool IsAtRest => !gate.IsOpen && !squad.IsOpen && !personnel.IsOpen && !sheet.IsOpen && !technology.IsOpen && !workshop.IsOpen
            && !trade.IsOpen && !expedition.IsOpen && !story.IsOpen && !IsAllianceOpen && !IsDirectiveOpen && !IsBuilding;

        private bool IsAllianceOpen => (alliances != null || TryGetComponent(out alliances)) && alliances.IsOpen;

        private bool IsDirectiveOpen => (directive != null || TryGetComponent(out directive)) && directive.IsOpen;

        private bool IsBuilding => (buildList != null && buildList.activeSelf)
            || (construction != null && construction.Mode != BaseConstructionController.PlacementMode.None);

        private void Start()
        {
            news = GetComponent<FundingReportHud>();
            missionReport = GetComponent<MissionReportHud>();
            gate = GetComponent<GateScreenHud>();
            squad = GetComponent<SquadPreparationHud>();
            personnel = GetComponent<PersonnelHud>();
            sheet = GetComponent<SoldierSheetHud>();
            technology = GetComponent<TechnologyHud>();
            workshop = GetComponent<WorkshopHud>();
            trade = GetComponent<TradeHud>();
            expedition = GetComponent<ExpeditionHud>();
            story = GetComponent<StoryHud>();
            if (settings == null || news == null || gate == null || squad == null || personnel == null || sheet == null || technology == null
                || workshop == null || trade == null || expedition == null || story == null)
            {
                Debug.LogWarning("[BaseTips] Scène incomplète : pas de conseils à la base.", this);
                enabled = false;
                return;
            }

            // Une fenêtre ouverte par le joueur : le conseil qui parle d'elle.
            Watch("base.squad", () => squad.IsOpen);
            Watch("base.teams", () => squad.IsOpen && State.LivingSoldierCount >= SoldiersForTwoTeams); // étape 126
            Watch("base.gate", () => gate.IsOpen && !squad.IsOpen);
            Watch("base.personnel", () => personnel.IsOpen);
            Watch("base.technology", () => technology.IsOpen);
            Watch("base.workshop", () => workshop.IsOpen);
            Watch("base.trade", () => trade.IsOpen);
            Watch("base.expedition", () => expedition.IsOpen);
            Watch("base.alliances", () => IsAllianceOpen);
            Watch("base.directive", () => IsDirectiveOpen);
            Watch("base.build", () => IsBuilding);
            Watch("base.neighbors", () => construction != null && construction.Mode == BaseConstructionController.PlacementMode.Room); // étape 141
            // Sinon, l'état de la campagne.
            Watch("base.welcome", () => IsAtRest);
            Watch("base.debt", () => IsAtRest && State.budget < 0);
            Watch("base.wounded", () => IsAtRest && HasSoldier(soldier => soldier.status == SoldierStatus.Wounded));
            Watch("base.fatigue", () => IsAtRest && HasSoldier(soldier =>
                CampaignFatigue.GetLevel(soldier, settings.MedicalRules.Fatigue) != Units.FatigueLevel.Rested));
            Watch("base.trauma", () => IsAtRest && HasSoldier(soldier => soldier.trauma != Units.SoldierTrauma.None));
            Watch("base.trust", () => IsAtRest && (CampaignTrust.IsInvestigating(State) || CampaignTrust.IsFound(State))); // étape 145
            Watch("base.outpost", () => IsAtRest && settings.StoryRules.Outpost != null && State.outpost != null && State.outpost.slabs > 0); // étape 147
            Watch("base.treaty", () => IsAtRest && CampaignTreaties.Count(State) > 0); // étape 150
            Watch("base.medal", () => IsAtRest && HasSoldier(soldier => soldier.IsAlive && soldier.medals != null && soldier.medals.Count > 0)); // étape 144
            Watch("base.tactics", () => IsAtRest && State.tacticsPoints >= CampaignTactics.BaseCost);
            Watch("base.module", () => IsAtRest && HasSpareModule());
            Watch("base.captured", () => IsAtRest && HasSoldier(soldier => soldier.status == SoldierStatus.Captured));
            Watch("base.operation", () => IsAtRest && State.operation != null && State.operation.IsPrepared);
            Watch("base.bond", () => IsAtRest && CampaignBonds.HasPairs(State));
            Watch("base.promotion", () => IsAtRest && HasSoldier(soldier => soldier.IsInService && CampaignProgression.GetPendingChoices(soldier) > 0));
            Watch("base.invasion", () => IsAtRest && settings.StoryRules != null
                && CampaignStory.GetSegments(State, settings.StoryRules) * 2 >= settings.StoryRules.SegmentCount);
            Watch("base.agenda", () => IsAtRest && State.missionsWon + State.missionsLost > 0 && (agenda != null || TryGetComponent(out agenda)) && agenda.IsShown
                && agenda.Items.Count > 0);
            Watch("base.staff", () => IsAtRest && State.missionsWon + State.missionsLost > 0 && CampaignStaff.CountFree(State) > 0);
            Watch("base.hangar", () => IsAtRest && CampaignAirspace.CountFighters(State) > 0); // étape 138
            Watch("base.prometheus", () => IsAtRest && CampaignPrometheus.IsPossible(State, settings.TechnologyRules)); // étape 164
            Watch("base.weapons", () => IsAtRest && State.missionsWon + State.missionsLost > 1);
            Watch("base.save", () => IsAtRest && !State.ironman && State.missionsWon + State.missionsLost > 0);
        }

        protected override bool IsReady()
        {
            // Une nouvelle, un rapport ou une attaque de la base passent avant.
            return State != null && Time.timeScale > 0f && !BaseClock.IsBlocked(State) && !news.IsOpen && !CampaignBaseAttack.IsUnderAttack(State);
        }

        /// <summary>Une pièce d'arme attend-elle en stock (étape 100) ?</summary>
        private bool HasSpareModule()
        {
            foreach (string id in settings.ModuleRules.Ids)
            {
                if (CampaignArmory.GetStock(State, id) > 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasSoldier(System.Predicate<SoldierRecord> match)
        {
            return State.soldiers != null && State.soldiers.Exists(match);
        }
    }
}
