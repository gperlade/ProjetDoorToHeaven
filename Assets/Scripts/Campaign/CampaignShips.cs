using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Vaisseau goa'uld à aborder (étape 84), sauvegardé dans la partie : son adresse, son départ, et le délai avant le suivant.</summary>
    [Serializable]
    public sealed class ShipSighting
    {
        public DiscoveredAddress address = new DiscoveredAddress();
        /// <summary>Heures avant qu'il quitte l'orbite.</summary>
        public int hoursLeft;
        /// <summary>Heures avant le prochain vaisseau (0 : pas encore tiré).</summary>
        public int hoursToNext;

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool IsActive => hoursLeft > 0 && address != null && !string.IsNullOrEmpty(address.designation);
    }

    /// <summary>Réglages des vaisseaux à aborder (étape 84), créés par CampaignSettings.StoryRules.</summary>
    public sealed class ShipRules
    {
        /// <summary>Premier vaisseau, puis délai entre deux, en jours (tirés au hasard entre les deux).</summary>
        public int FirstMinDays = 30;
        public int FirstMaxDays = 38;
        public int MinDays = 28;
        public int MaxDays = 42;
        /// <summary>Jours pendant lesquels il reste en orbite.</summary>
        public int StayDays = 8;
        /// <summary>Jours de plus quand le Prométhée le suit de loin (étape 164).</summary>
        public int TrackedDays = 4;
        /// <summary>Abordage réussi : matériaux récupérés à bord (en plus du reste), crans retirés à l'invasion.</summary>
        public int Naquadah = 12;
        public int Trinium = 12;
        public int InvasionReduction = 1;
    }

    /// <summary>
    /// Abordage d'un ha'tak (étape 84), logique pure et testable. Comme les ovnis posés de XCOM : de temps en temps, un vaisseau de la flotte
    /// ennemie s'arrête quelques jours, avec sa propre porte des étoiles. L'aborder rapporte beaucoup de matériaux et retarde l'invasion.
    /// C'est une occasion : s'il repart, la base ne perd rien. La mission suit les règles ordinaires, seule la carte change (ShipPlanner).
    /// </summary>
    public static class CampaignShips
    {
        /// <summary>La première phrase choisit la carte (EnvironmentResolver).</summary>
        public const string Description = "Vaisseau goa'uld en orbite. Un ha'tak de la flotte de Montu, arrêté là pour quelques jours.";

        private static readonly Random SharedRandom = new Random();

        public static bool IsActive(CampaignState state) => state?.ship != null && state.ship.IsActive;

        /// <summary>Vrai si cette adresse mène à bord du vaisseau en orbite.</summary>
        public static bool IsShip(CampaignState state, string designation)
        {
            return IsActive(state) && !string.IsNullOrEmpty(designation) && state.ship.address.designation == designation;
        }

        public static void AddDestinations(CampaignState state, List<IGateDestination> result)
        {
            if (IsActive(state))
            {
                result.Insert(0, state.ship.address);
            }
        }

        /// <summary>Le temps passe : un vaisseau arrive, ou repart.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            ShipRules rules = story?.Ships;
            if (state == null || rules == null || discovery == null || hours <= 0 || !state.storyInitialized || state.IsCampaignOver)
            {
                return;
            }
            random ??= SharedRandom;
            state.ship ??= new ShipSighting();
            for (int i = 0; i < hours; i++)
            {
                if (state.ship.IsActive)
                {
                    if (--state.ship.hoursLeft <= 0)
                    {
                        Leave(state, rules, random);
                    }
                    continue;
                }
                if (state.ship.hoursToNext <= 0)
                {
                    // Première fois : compté depuis le début de la campagne (une partie plus ancienne attend au moins quelques jours).
                    int first = DrawHours(rules.FirstMinDays, rules.FirstMaxDays, random) - state.day * BaseConstruction.HoursPerDay;
                    state.ship.hoursToNext = Math.Max(5 * BaseConstruction.HoursPerDay, first);
                }
                if (--state.ship.hoursToNext == 0)
                {
                    Sight(state, rules, discovery, random);
                }
            }
        }

        /// <summary>Jours pendant lesquels un vaisseau peut être abordé.</summary>
        public static int GetStayDays(CampaignState state, ShipRules rules)
        {
            return Math.Max(1, rules.StayDays + (CampaignPrometheus.HasEngines(state) ? rules.TrackedDays : 0));
        }

        /// <summary>Un vaisseau s'arrête : son adresse, et une nouvelle à lire.</summary>
        public static void Sight(CampaignState state, ShipRules rules, DiscoveryRules discovery, Random random = null)
        {
            DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, discovery, random ?? SharedRandom);
            address.description = Description;
            state.ship = new ShipSighting { address = address, hoursLeft = GetStayDays(state, rules) * BaseConstruction.HoursPerDay };
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.ShipSighted, detail = address.designation });
        }

        /// <summary>
        /// Retour de mission : réussie, les soutes sont vidées ; dans tous les cas le vaisseau ne reste pas là. L'invasion recule dans
        /// CampaignStory.ApplyMission.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, Random random = null)
        {
            if (state == null || report == null || !IsShip(state, report.destination))
            {
                return;
            }
            ShipRules rules = story?.Ships ?? new ShipRules();
            if (report.victory)
            {
                report.shipTaken = true;
                report.engineTaken = story?.Prometheus != null && CampaignPrometheus.TakeEngine(state); // étape 164
                report.giftNaquadah = rules.Naquadah;
                report.giftTrinium = rules.Trinium;
                state.naquadah += rules.Naquadah;
                state.trinium += rules.Trinium;
            }
            Leave(state, rules, random ?? SharedRandom);
        }

        private static void Leave(CampaignState state, ShipRules rules, Random random)
        {
            state.ship = new ShipSighting { hoursToNext = DrawHours(rules.MinDays, rules.MaxDays, random) };
        }

        private static int DrawHours(int minDays, int maxDays, Random random)
        {
            int min = Math.Max(1, minDays) * BaseConstruction.HoursPerDay;
            return random.Next(min, Math.Max(min, maxDays * BaseConstruction.HoursPerDay) + 1);
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.ShipSighted;

        public static string FormatNewsTitle() => "HA'TAK À ABORDER";

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            ShipRules rules = story?.Ships ?? new ShipRules();
            string time = IsShip(state, news.detail) ? FormatTimeLeft(state) : $"{GetStayDays(state, rules)} j";
            string gift = CampaignMaterials.Format(rules.Naquadah, rules.Trinium);
            return $"Un vaisseau de la flotte de Montu s'est arrêté au-dessus de {news.detail} pour remplir ses soutes. Il transporte une porte des "
                + "étoiles, et nos ordinateurs viennent d'en trouver l'adresse.\n\n"
                + "Ce monde est bien trop loin de la Terre pour nos F-302, et ses boucliers arrêtent les missiles. Mais pas une équipe qui arrive par "
                + "la porte. À bord : des salles fermées, des coursives "
                + "étroites, et une garde autour de la salle du trône.\n\n"
                + $"<b>Temps avant son départ : {time}</b> (bouton COMPOSER LA PORTE).\n\n"
                + $"Mission réussie : {gift} pris à bord"
                + (rules.InvasionReduction > 0 ? ", et l'invasion retardée.\n" : ".\n")
                + (story?.Prometheus != null && !CampaignPrometheus.Ensure(state).engine
                    ? "Nos ingénieurs veulent aussi son hyperpropulsion : c'est le modèle qui manque au Prométhée.\n" : string.Empty)
                + "S'il repart avant, nous n'aurons rien perdu.";
        }

        public static string FormatTimeLeft(CampaignState state)
        {
            return IsActive(state) ? CampaignMedical.FormatDuration(state.ship.hoursLeft) : string.Empty;
        }

        /// <summary>« Ha'tak en orbite de G4K-731 — 7 j 3 h », ou vide.</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return IsActive(state) ? $"Ha'tak à aborder : {state.ship.address.designation} — {FormatTimeLeft(state)}" : string.Empty;
        }

        /// <summary>Ligne du rapport de mission (vide si la mission n'était pas un abordage réussi).</summary>
        public static string FormatReport(MissionReport report)
        {
            return report != null && report.shipTaken
                ? "Abordage réussi, pris dans les soutes du vaisseau : " + CampaignMaterials.Format(report.giftNaquadah, report.giftTrinium)
                    + (report.engineTaken ? "\nHyperpropulsion intacte : le modèle qu'il fallait pour les moteurs du Prométhée" : string.Empty)
                : string.Empty;
        }
    }
}
