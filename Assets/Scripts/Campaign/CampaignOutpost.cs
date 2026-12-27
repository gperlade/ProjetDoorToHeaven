using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Ce que le commandant a fait de l'E2PZ (étape 147). Les valeurs sont sauvegardées : ne pas les renuméroter.</summary>
    public enum OutpostUse
    {
        None = 0,
        /// <summary>Branché sur la base : de l'énergie, et des salles plus rapides.</summary>
        Base = 1,
        /// <summary>Branché sur le fauteuil de contrôle : les drones protègent la Terre.</summary>
        Chair = 2
    }

    /// <summary>L'avant-poste des Anciens (étape 147), sauvegardé dans la partie : les dalles lues, l'adresse trouvée, et l'E2PZ.</summary>
    [Serializable]
    public sealed class OutpostState
    {
        /// <summary>Dalles déchiffrées depuis le début, et combien il en faut (0 : le nombre des réglages).</summary>
        public int slabs;
        public int needed;
        public DiscoveredAddress address = new DiscoveredAddress();
        /// <summary>Heures avant que l'ennemi ait vidé l'avant-poste.</summary>
        public int hoursLeft;
        /// <summary>L'E2PZ est à la base ; ce qu'on en a fait (None : le choix attend).</summary>
        public bool recovered;
        public OutpostUse use;

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool IsFound => hoursLeft > 0 && address != null && !string.IsNullOrEmpty(address.designation);
    }

    /// <summary>Réglages de l'avant-poste (étape 147), créés par CampaignSettings.StoryRules.</summary>
    public sealed class OutpostRules
    {
        /// <summary>Dalles à lire avant de comprendre où il est, puis dalles de plus après un échec.</summary>
        public int SlabsNeeded = 4;
        public int SlabsAfterFailure = 2;
        public int StayDays = 14;
        /// <summary>Niveau de menace à partir duquel la garde du Goa'uld est d'élite.</summary>
        public int EliteLevel = 5;
        public int Confidence = 10;
        /// <summary>Premier choix, la base : énergie du premier générateur, et vitesse de chaque salle en plus (en %).</summary>
        public int Energy = 20;
        public int SpeedPercent = 15;
        /// <summary>Second choix, le fauteuil : crans d'invasion retirés, puis ralentissement des préparatifs (en %).</summary>
        public int InvasionDrop = 3;
        public int InvasionPercent = 25;
    }

    /// <summary>
    /// L'avant-poste des Anciens (étape 147), logique pure et testable. Les dalles des missions d'exploration (étape 125) finissent par se répondre :
    /// elles donnent l'adresse d'un avant-poste où un E2PZ marche encore. Un Goa'uld l'a trouvé aussi. Rapporté à la base, l'E2PZ ne sert qu'à une
    /// chose, choisie pour toujours : alimenter la base, ou le fauteuil de contrôle et ses drones, qui protègent la Terre.
    /// </summary>
    public static class CampaignOutpost
    {
        public const string BaseLabel = "ALIMENTER LA BASE";
        public const string ChairLabel = "ALIMENTER LE FAUTEUIL";
        private const string Land = "Toundra glacée. Sous la glace, un avant-poste des Anciens, et une lumière qui ne devrait plus briller.";

        private static readonly Random SharedRandom = new Random();

        /// <summary>État de la recherche, créé s'il manque (sauvegarde d'avant l'étape 147).</summary>
        public static OutpostState Ensure(CampaignState state) => state.outpost ??= new OutpostState();

        public static bool IsFound(CampaignState state) => state?.outpost != null && state.outpost.IsFound;

        public static bool IsTarget(CampaignState state, string designation)
        {
            return IsFound(state) && !string.IsNullOrEmpty(designation) && state.outpost.address.designation == designation;
        }

        public static bool PowersBase(CampaignState state) => state?.outpost != null && state.outpost.recovered && state.outpost.use == OutpostUse.Base;

        public static bool HasChair(CampaignState state) => state?.outpost != null && state.outpost.recovered && state.outpost.use == OutpostUse.Chair;

        public static int GetSlabsNeeded(CampaignState state, OutpostRules rules)
        {
            return state?.outpost != null && state.outpost.needed > 0 ? state.outpost.needed : rules?.SlabsNeeded ?? 0;
        }

        // ------------------------------------------------------------------
        // Chercher
        // ------------------------------------------------------------------

        /// <summary>Le temps passe : l'ennemi vide l'avant-poste, ou les drones abattent un éclaireur.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            OutpostRules rules = story?.Outpost;
            if (state == null || rules == null || hours <= 0 || state.IsCampaignOver)
            {
                return;
            }
            OutpostState outpost = Ensure(state);
            if (outpost.IsFound)
            {
                outpost.hoursLeft = Math.Max(0, outpost.hoursLeft - hours);
                if (outpost.hoursLeft == 0)
                {
                    Lose(outpost, rules);
                }
            }
            FireDrones(state, story, discovery, random);
        }

        /// <summary>Avec le fauteuil, un al'kesh qui vient d'arriver est abattu aussitôt : une nouvelle, et plus de question à poser.</summary>
        public static bool FireDrones(CampaignState state, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            if (!HasChair(state) || story?.Airspace == null || discovery == null || !CampaignAirspace.Ensure(state).scoutPending)
            {
                return false;
            }
            DiscoveredAddress wreck = CampaignAirspace.ShootDown(state, story.Airspace, discovery, random ?? SharedRandom);
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.DronesFired, detail = wreck.designation });
            return true;
        }

        /// <summary>L'adresse ne vaut plus rien : d'autres dalles en donneront une autre.</summary>
        private static void Lose(OutpostState outpost, OutpostRules rules)
        {
            outpost.address = new DiscoveredAddress();
            outpost.hoursLeft = 0;
            outpost.needed = outpost.slabs + Math.Max(1, rules.SlabsAfterFailure);
        }

        /// <summary>Assez de dalles : leur texte est une adresse.</summary>
        public static void Find(CampaignState state, OutpostRules rules, DiscoveryRules discovery, Random random = null)
        {
            OutpostState outpost = Ensure(state);
            DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, discovery, random ?? SharedRandom);
            address.description = Land;
            outpost.address = address;
            outpost.hoursLeft = Math.Max(1, rules.StayDays) * BaseConstruction.HoursPerDay;
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.OutpostFound, detail = address.designation });
        }

        // ------------------------------------------------------------------
        // Mission
        // ------------------------------------------------------------------

        public static void AddDestinations(CampaignState state, List<IGateDestination> result)
        {
            if (IsFound(state))
            {
                result.Insert(0, state.outpost.address);
            }
        }

        /// <summary>Au départ : des ruines, et un Goa'uld avec sa garde, venu chercher la même chose que nous.</summary>
        public static void PreparePlan(CampaignState state, IGateDestination destination, StoryRules story, MissionPlan plan)
        {
            if (plan == null || destination == null || !IsTarget(state, destination.Designation))
            {
                return;
            }
            string guard = plan.threatLevel >= (story?.Outpost ?? new OutpostRules()).EliteLevel ? "elite" : "jaffa";
            plan.site = SiteKind.RuinedTemple;
            plan.siteGuards = new[] { "goauld", "officier", guard, guard };
        }

        /// <summary>
        /// Retour de mission : des dalles de plus, et peut-être l'adresse ; ou l'E2PZ, s'il s'agissait de l'avant-poste. Perdu ou abandonné, il
        /// faudra d'autres dalles.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            OutpostRules rules = story?.Outpost;
            if (state == null || report == null || rules == null)
            {
                return;
            }
            OutpostState outpost = Ensure(state);
            if (IsTarget(state, report.destination))
            {
                report.outpost = true;
                if (!report.victory)
                {
                    Lose(outpost, rules);
                    return;
                }
                Recover(state, rules);
                return;
            }
            if (report.slabsRead > 0 && report.endReason != MissionEndReason.SquadLost && !outpost.recovered)
            {
                outpost.slabs += report.slabsRead;
                report.outpostSlabs = outpost.slabs;
                report.outpostNeeded = GetSlabsNeeded(state, rules);
                if (!outpost.IsFound && outpost.slabs >= report.outpostNeeded && discovery != null)
                {
                    Find(state, rules, discovery, random);
                }
            }
        }

        /// <summary>L'E2PZ est à la base : une nouvelle demande quoi en faire.</summary>
        public static void Recover(CampaignState state, OutpostRules rules)
        {
            OutpostState outpost = Ensure(state);
            outpost.address = new DiscoveredAddress();
            outpost.hoursLeft = 0;
            outpost.recovered = true;
            outpost.use = OutpostUse.None;
            state.confidence = Math.Clamp(state.confidence + Math.Max(0, rules.Confidence), 0, 100);
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.OutpostTaken });
        }

        // ------------------------------------------------------------------
        // Le choix
        // ------------------------------------------------------------------

        /// <summary>Vrai si la première nouvelle à lire demande quoi faire de l'E2PZ.</summary>
        public static bool IsDecision(CampaignState state)
        {
            return state?.storyNews != null && state.storyNews.Count > 0 && state.storyNews[0].type == StoryNewsType.OutpostTaken
                && Ensure(state).recovered && state.outpost.use == OutpostUse.None;
        }

        /// <summary>Alimenter la base (0) ou le fauteuil (1), pour toujours. Retire la nouvelle.</summary>
        public static bool Decide(CampaignState state, int index, StoryRules story, TechnologyRules technology = null)
        {
            if (!IsDecision(state) || story == null || index < 0 || index > 1)
            {
                return false;
            }
            state.outpost.use = index == 0 ? OutpostUse.Base : OutpostUse.Chair;
            if (index == 1)
            {
                CampaignStory.ReduceInvasion(state, story, (story.Outpost ?? new OutpostRules()).InvasionDrop);
            }
            CampaignResearch.RefreshGenerators(state, technology); // l'énergie est là tout de suite
            state.storyNews.RemoveAt(0);
            return true;
        }

        /// <summary>Énergie en plus du premier générateur de la base (CampaignResearch.RefreshGenerators).</summary>
        public static int GetEnergy(CampaignState state, StaffRules rules) => rules != null && PowersBase(state) ? Math.Max(0, rules.OutpostEnergy) : 0;

        /// <summary>Vitesse en plus de chaque salle active, en % (CampaignStaff.GetExtraPercent).</summary>
        public static int GetSpeedPercent(CampaignState state, StaffRules rules) => rules != null && PowersBase(state) ? Math.Max(0, rules.OutpostPercent) : 0;

        /// <summary>Ralentissement des préparatifs de l'invasion, en %.</summary>
        public static int GetInvasionPercent(CampaignState state, OutpostRules rules) => rules != null && HasChair(state) ? Math.Max(0, rules.InvasionPercent) : 0;

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news)
        {
            return news.type == StoryNewsType.OutpostFound || news.type == StoryNewsType.OutpostTaken || news.type == StoryNewsType.DronesFired;
        }

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.OutpostFound ? "L'AVANT-POSTE DES ANCIENS" : news.type == StoryNewsType.OutpostTaken ? "UN E2PZ" : "LES DRONES";
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            OutpostRules rules = story?.Outpost ?? new OutpostRules();
            switch (news.type)
            {
                case StoryNewsType.OutpostFound:
                    string time = IsTarget(state, news.detail) ? FormatTimeLeft(state) : $"{rules.StayDays} j";
                    return "Mises bout à bout, les dalles ne racontent pas une histoire. Elles donnent une adresse : <b>" + news.detail + "</b>, un avant-poste "
                        + "des Anciens sous la glace.\n\nD'après le texte, un E2PZ y fonctionne encore. C'est une source d'énergie grosse comme un vase, et "
                        + "assez puissante pour une ville. Un Goa'uld a lu les mêmes dalles : il y est déjà, avec sa garde.\n\n"
                        + $"<b>Il aura tout emporté dans {time}</b> (bouton COMPOSER LA PORTE). Mission : récupération.";
                case StoryNewsType.OutpostTaken:
                    return "Il est posé sur une table du laboratoire, orange, tiède, et personne n'ose parler fort à côté. L'équipe a aussi rapporté un "
                        + "fauteuil de contrôle : les Anciens s'en servaient pour diriger leurs drones.\n\nIl n'y a qu'un E2PZ. <b>Ce choix est définitif.</b>\n\n"
                        + $"<b>La base</b> : +{rules.Energy} énergie, et {rules.SpeedPercent} % de vitesse en plus au laboratoire, à l'atelier, à l'entraînement, aux super-ordinateurs et à l'infirmerie.\n"
                        + $"<b>Le fauteuil</b> : l'invasion recule de {rules.InvasionDrop} crans et se prépare {rules.InvasionPercent} % moins vite. Chaque al'kesh "
                        + "qui survole la Terre est abattu.";
                default:
                    return "Un al'kesh est sorti de l'hyperespace au-dessus de nous. Quelqu'un s'est assis dans le fauteuil des Anciens. Une seconde plus tard, "
                        + $"des centaines de drones quittaient la montagne.\n\n<b>Al'kesh abattu.</b> Son épave est sur {news.detail}, à fouiller avant que "
                        + "les Jaffas la vident (bouton COMPOSER LA PORTE).";
            }
        }

        public static string FormatTimeLeft(CampaignState state) => IsFound(state) ? CampaignMedical.FormatDuration(state.outpost.hoursLeft) : string.Empty;

        /// <summary>Ligne de la liste des chantiers : l'adresse, ou les dalles déjà lues ; vide sinon.</summary>
        public static string FormatProgressLine(CampaignState state, OutpostRules rules)
        {
            if (rules == null || state?.outpost == null)
            {
                return string.Empty;
            }
            return IsFound(state) ? $"Avant-poste des Anciens : {state.outpost.address.designation} — {FormatTimeLeft(state)}"
                : !state.outpost.recovered && state.outpost.slabs > 0 ? $"Dalles des Anciens : {state.outpost.slabs} sur {GetSlabsNeeded(state, rules)}"
                : HasChair(state) ? "Fauteuil des Anciens : drones prêts" : string.Empty;
        }

        /// <summary>Fenêtre de la porte, au-dessus de la description.</summary>
        public static string FormatDestination(CampaignState state)
        {
            return $"<b>AVANT-POSTE DES ANCIENS</b> — l'E2PZ sera parti dans {FormatTimeLeft(state)}";
        }

        /// <summary>Ligne du rapport de mission : l'E2PZ, ou le compte des dalles (vide sinon).</summary>
        public static string FormatReport(MissionReport report)
        {
            if (report == null)
            {
                return string.Empty;
            }
            return report.outpost ? (report.victory ? "E2PZ rapporté à la base" : "Le Goa'uld garde l'E2PZ : il faudra d'autres dalles")
                : report.outpostSlabs > 0 ? (report.outpostSlabs >= report.outpostNeeded ? "Les dalles des Anciens donnent une adresse"
                    : $"Dalles des Anciens déjà lues : {report.outpostSlabs} sur {report.outpostNeeded}") : string.Empty;
        }
    }
}
