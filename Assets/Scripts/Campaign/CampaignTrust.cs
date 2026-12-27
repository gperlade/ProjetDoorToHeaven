using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Le Trust (étape 145), sauvegardé dans la partie : ses coups, l'enquête en cours, et l'adresse trouvée.</summary>
    [Serializable]
    public sealed class TrustState
    {
        /// <summary>Heures avant son prochain coup (0 : pas encore tiré).</summary>
        public int hoursToNext;
        /// <summary>Coups déjà portés, et cellules déjà détruites.</summary>
        public int strikes;
        public int cellsDestroyed;
        /// <summary>Heures d'enquête restantes (0 : aucune enquête).</summary>
        public int investigationHours;
        /// <summary>Base clandestine trouvée, et heures avant qu'elle soit vidée.</summary>
        public DiscoveredAddress address = new DiscoveredAddress();
        public int hoursLeft;
        /// <summary>Argent volé depuis la dernière cellule détruite : on le retrouve là-bas.</summary>
        public long stolenMoney;
        /// <summary>Vrai pour toujours une fois son quartier général pris.</summary>
        public bool defeated;

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool IsFound => hoursLeft > 0 && address != null && !string.IsNullOrEmpty(address.designation);
    }

    /// <summary>Ce que le Trust peut faire. Les valeurs sont dans les nouvelles sauvegardées : ne pas les renuméroter.</summary>
    public enum TrustStrikeKind
    {
        Money = 0,
        Materials = 1,
        Laboratory = 2,
        Press = 3
    }

    /// <summary>Réglages du Trust (étape 145), créés par CampaignSettings.StoryRules.</summary>
    public sealed class TrustRules
    {
        /// <summary>Faux : le Trust n'existe pas.</summary>
        public bool IsEnabled = true;
        /// <summary>Premier coup, puis délai entre deux, en jours (tirés au hasard entre les deux).</summary>
        public int FirstMinDays = 24;
        public int FirstMaxDays = 30;
        public int MinDays = 22;
        public int MaxDays = 30;
        /// <summary>Argent volé : cette part du budget, entre deux bornes.</summary>
        public int MoneyPercent = 8;
        public long MinMoney = 20000;
        public long MaxMoney = 120000;
        /// <summary>Part du naquadah et du trinium volée, en %.</summary>
        public int MaterialsPercent = 25;
        /// <summary>Jours de travail effacés sur le projet du laboratoire.</summary>
        public int LaboratoryDays = 3;
        /// <summary>Confiance perdue quand la presse reçoit un dossier.</summary>
        public int PressConfidence = 5;
        /// <summary>Enquête : son prix, sa durée, et sa durée avec un poste de sécurité actif.</summary>
        public long InvestigationCost = 30000;
        public int InvestigationDays = 5;
        public int SecurityPostDays = 3;
        /// <summary>Jours avant qu'une base trouvée soit vidée.</summary>
        public int StayDays = 10;
        /// <summary>Cellules à détruire avant de trouver le quartier général.</summary>
        public int CellsBeforeHeadquarters = 2;
        /// <summary>Cellule détruite : sa caisse (en plus de l'argent volé) et la confiance gagnée ; puis la même chose pour le quartier général.</summary>
        public long CellMoney = 40000;
        public int CellConfidence = 3;
        public long HeadquartersMoney = 150000;
        public int HeadquartersConfidence = 8;
    }

    /// <summary>
    /// Le Trust (étape 145), logique pure et testable. Dans la série, des hommes puissants volent en secret la technologie rapportée par la porte, avec
    /// une seconde porte et des bases que personne ne connaît. C'est l'équivalent d'EXALT dans XCOM : Enemy Within. Il frappe la base de temps en
    /// temps ; une enquête trouve une de ses cellules, qu'une équipe peut prendre. Après deux cellules, l'enquête mène à son quartier général, et
    /// le prendre arrête le Trust pour toujours. Ses hommes sont des humains, avec nos armes (EnemyForceData, groupes du Trust).
    /// </summary>
    public static class CampaignTrust
    {
        public const string AgentKey = "agent";
        public const string CommandoKey = "commando";
        public const string ChiefKey = "cellule";
        public const string DirectorKey = "directeur";
        public const string IgnoreLabel = "NE RIEN FAIRE";
        private const string CellText = " Des préfabriqués, une clôture, et aucun drapeau : une base du Trust.";
        private const string HeadquartersText = " Le quartier général du Trust, loin de la Terre et de ses juges.";

        private static readonly Random SharedRandom = new Random();

        /// <summary>État du Trust, créé s'il manque (sauvegarde d'avant l'étape 145).</summary>
        public static TrustState Ensure(CampaignState state) => state.trust ??= new TrustState();

        /// <summary>Vrai pour les hommes du Trust, par leur clé (EnemyTypeData.Key).</summary>
        public static bool IsTrustKey(string enemyKey) => enemyKey == AgentKey || enemyKey == CommandoKey || enemyKey == ChiefKey || enemyKey == DirectorKey;

        public static bool IsFound(CampaignState state) => state?.trust != null && state.trust.IsFound;

        public static bool IsInvestigating(CampaignState state) => state?.trust != null && state.trust.investigationHours > 0;

        /// <summary>Vrai si cette adresse est la base du Trust que l'enquête a trouvée.</summary>
        public static bool IsTarget(CampaignState state, string designation)
        {
            return IsFound(state) && !string.IsNullOrEmpty(designation) && state.trust.address.designation == designation;
        }

        /// <summary>Vrai si la prochaine base est le quartier général.</summary>
        public static bool IsHeadquarters(CampaignState state, TrustRules rules)
        {
            return state?.trust != null && state.trust.cellsDestroyed >= Math.Max(0, (rules ?? new TrustRules()).CellsBeforeHeadquarters);
        }

        // ------------------------------------------------------------------
        // Le temps passe
        // ------------------------------------------------------------------

        public static void Progress(CampaignState state, int hours, StoryRules story, DiscoveryRules discovery, TechnologyRules technology, Random random = null)
        {
            TrustRules rules = story?.Trust;
            if (state == null || rules == null || !rules.IsEnabled || discovery == null || hours <= 0 || !state.storyInitialized || state.IsCampaignOver
                || Ensure(state).defeated)
            {
                return;
            }
            random ??= SharedRandom;
            TrustState trust = state.trust;
            if (trust.hoursToNext <= 0)
            {
                // Première fois : compté depuis le début de la campagne (une partie plus ancienne attend au moins quelques jours).
                int first = DrawHours(rules.FirstMinDays, rules.FirstMaxDays, random) - state.day * BaseConstruction.HoursPerDay;
                trust.hoursToNext = Math.Max(5 * BaseConstruction.HoursPerDay, first);
            }
            for (int i = 0; i < hours; i++)
            {
                if (trust.investigationHours > 0 && --trust.investigationHours == 0)
                {
                    Find(state, rules, discovery, random);
                }
                else if (trust.IsFound && --trust.hoursLeft == 0)
                {
                    trust.address = new DiscoveredAddress(); // la base est vidée ; il y aura un autre coup, donc une autre enquête
                }
                if (--trust.hoursToNext <= 0)
                {
                    Strike(state, rules, technology, random);
                }
            }
        }

        /// <summary>Le Trust frappe : ce qu'il prend, et une nouvelle à lire.</summary>
        public static void Strike(CampaignState state, TrustRules rules, TechnologyRules technology, Random random = null)
        {
            random ??= SharedRandom;
            TrustState trust = Ensure(state);
            var kinds = new List<TrustStrikeKind> { TrustStrikeKind.Money, TrustStrikeKind.Press };
            ResearchProgress research = FindResearch(state, technology);
            if (state.naquadah + state.trinium >= 8)
            {
                kinds.Add(TrustStrikeKind.Materials);
            }
            if (research != null)
            {
                kinds.Add(TrustStrikeKind.Laboratory);
            }
            trust.strikes++;
            trust.hoursToNext = DrawHours(rules.MinDays, rules.MaxDays, random);
            // Le premier coup prend toujours de l'argent : c'est lui qui fait connaître le Trust.
            Apply(state, trust.strikes == 1 ? TrustStrikeKind.Money : kinds[random.Next(kinds.Count)], rules, research);
        }

        private static ResearchProgress FindResearch(CampaignState state, TechnologyRules technology)
        {
            ResearchData project = technology != null ? CampaignResearch.GetActive(state, ResearchBranch.Laboratory, technology) : null;
            ResearchProgress progress = project != null ? state.research?.Find(known => known.id == project.name) : null;
            return progress != null && progress.points > 0 ? progress : null;
        }

        internal static void Apply(CampaignState state, TrustStrikeKind kind, TrustRules rules, ResearchProgress research)
        {
            if (kind == TrustStrikeKind.Money && state.budget < 1000)
            {
                kind = TrustStrikeKind.Press; // les caisses sont vides : il reste notre réputation à prendre
            }
            string loss;
            switch (kind)
            {
                case TrustStrikeKind.Materials:
                    int naquadah = state.naquadah * rules.MaterialsPercent / 100, trinium = state.trinium * rules.MaterialsPercent / 100;
                    state.naquadah -= naquadah;
                    state.trinium -= trinium;
                    loss = $"Volé : {CampaignMaterials.Format(naquadah, trinium)}";
                    break;
                case TrustStrikeKind.Laboratory when research != null:
                    research.points = Math.Max(0, research.points - rules.LaboratoryDays * BaseConstruction.HoursPerDay * CampaignResearch.PointsPerHour);
                    loss = $"Laboratoire : {rules.LaboratoryDays} jours de travail effacés";
                    break;
                case TrustStrikeKind.Press:
                    int before = state.confidence;
                    state.confidence = Math.Clamp(state.confidence - rules.PressConfidence, 0, 100);
                    loss = $"Confiance −{before - state.confidence}";
                    break;
                default:
                    kind = TrustStrikeKind.Money;
                    long amount = Math.Min(Math.Max(0, state.budget), Math.Clamp(state.budget * rules.MoneyPercent / 100, rules.MinMoney, rules.MaxMoney));
                    amount -= amount % 1000;
                    state.budget -= amount;
                    state.trust.stolenMoney += amount;
                    loss = $"Volé : {CampaignRules.FormatBudget(amount)}";
                    break;
            }
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.TrustStrike, chapter = (int)kind, detail = loss });
        }

        private static int DrawHours(int minDays, int maxDays, Random random)
        {
            int min = Math.Max(1, minDays) * BaseConstruction.HoursPerDay;
            return random.Next(min, Math.Max(min, maxDays * BaseConstruction.HoursPerDay) + 1);
        }

        // ------------------------------------------------------------------
        // Enquête
        // ------------------------------------------------------------------

        public static string GetInvestigateLabel(TrustRules rules) => $"ENQUÊTER ({CampaignRules.FormatBudget((rules ?? new TrustRules()).InvestigationCost)})";

        /// <summary>Vrai si la première nouvelle à lire est un coup du Trust, et qu'une enquête peut commencer.</summary>
        public static bool IsDecision(CampaignState state)
        {
            return state?.storyNews != null && state.storyNews.Count > 0 && state.storyNews[0].type == StoryNewsType.TrustStrike
                && !Ensure(state).defeated && !IsInvestigating(state) && !IsFound(state);
        }

        public static bool CanInvestigate(CampaignState state, TrustRules rules) => IsDecision(state) && rules != null && state.budget >= rules.InvestigationCost;

        /// <summary>Répond au coup du Trust : enquêter (0) ou non (1). Retire la nouvelle.</summary>
        public static bool Decide(CampaignState state, int index, StoryRules story, TechnologyRules technology)
        {
            TrustRules rules = story?.Trust;
            if (!IsDecision(state) || rules == null || (index == 0 && !CanInvestigate(state, rules)))
            {
                return false;
            }
            if (index == 0)
            {
                state.budget -= rules.InvestigationCost;
                state.trust.investigationHours = GetInvestigationDays(state, rules, technology) * BaseConstruction.HoursPerDay;
            }
            state.storyNews.RemoveAt(0);
            return true;
        }

        public static int GetInvestigationDays(CampaignState state, TrustRules rules, TechnologyRules technology)
        {
            bool hasPost = technology != null && CampaignResearch.CountActiveRooms(state, RoomType.SecurityPost, technology) > 0;
            return Math.Max(1, hasPost ? Math.Min(rules.SecurityPostDays, rules.InvestigationDays) : rules.InvestigationDays);
        }

        /// <summary>Un homme du Trust a parlé (interrogatoire) : la prochaine base sera trouvée demain, sans rien payer. Retourne la phrase à ajouter.</summary>
        public static string AddLead(CampaignState state)
        {
            if (state == null || Ensure(state).defeated || IsFound(state))
            {
                return string.Empty;
            }
            state.trust.investigationHours = BaseConstruction.HoursPerDay;
            return "Il a aussi parlé d'une autre base du Trust. Nos enquêteurs vérifient : réponse demain.";
        }

        /// <summary>L'enquête aboutit : une adresse, pour quelques jours.</summary>
        public static void Find(CampaignState state, TrustRules rules, DiscoveryRules discovery, Random random = null)
        {
            TrustState trust = Ensure(state);
            DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, discovery, random ?? SharedRandom);
            address.description = CreateDescription(address.description, IsHeadquarters(state, rules));
            trust.address = address;
            trust.hoursLeft = Math.Max(1, rules.StayDays) * BaseConstruction.HoursPerDay;
            trust.investigationHours = 0;
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.TrustFound, chapter = IsHeadquarters(state, rules) ? 1 : 0, detail = address.designation });
        }

        /// <summary>Le décor de l'adresse tirée (première phrase), puis la base clandestine.</summary>
        public static string CreateDescription(string description, bool isHeadquarters)
        {
            string land = string.IsNullOrWhiteSpace(description) ? "Forêt tempérée" : description;
            int end = land.IndexOfAny(new[] { '.', ';', '\n' });
            return (end >= 0 ? land.Substring(0, end) : land).Trim() + "." + (isHeadquarters ? HeadquartersText : CellText);
        }

        // ------------------------------------------------------------------
        // Mission
        // ------------------------------------------------------------------

        public static void AddDestinations(CampaignState state, List<IGateDestination> result)
        {
            if (IsFound(state))
            {
                result.Insert(0, state.trust.address);
            }
        }

        /// <summary>Première cellule : reprendre ce qu'elle a volé. Deuxième : son chef, vivant, sait où est le quartier général. Puis tout le monde.</summary>
        public static MissionType GetMission(CampaignState state)
        {
            switch (Ensure(state).cellsDestroyed)
            {
                case 0: return MissionType.Recovery;
                case 1: return MissionType.Capture;
                default: return MissionType.Elimination;
            }
        }

        /// <summary>Au départ : les hommes du Trust à la place des Goa'uld, dans une base d'humains ; le directeur garde le quartier général.</summary>
        public static void PreparePlan(CampaignState state, IGateDestination destination, StoryRules story, MissionPlan plan)
        {
            if (plan != null && destination != null && IsTarget(state, destination.Designation))
            {
                TrustForceRules.Prepare(plan, IsHeadquarters(state, story?.Trust));
            }
        }

        /// <summary>
        /// Retour de mission : cellule détruite, l'argent volé est retrouvé ; quartier général pris, le Trust n'existe plus. Perdue ou abandonnée, la
        /// base est vidée dans la nuit.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, Random random = null)
        {
            if (state == null || report == null || !IsTarget(state, report.destination))
            {
                return;
            }
            TrustRules rules = story?.Trust ?? new TrustRules();
            TrustState trust = state.trust;
            bool isHeadquarters = IsHeadquarters(state, rules);
            report.trust = true;
            if (report.victory)
            {
                report.trustHeadquarters = isHeadquarters;
                report.trustMoney = trust.stolenMoney + (isHeadquarters ? rules.HeadquartersMoney : rules.CellMoney);
                state.budget += report.trustMoney;
                state.confidence = Math.Clamp(state.confidence + (isHeadquarters ? rules.HeadquartersConfidence : rules.CellConfidence), 0, 100);
                trust.stolenMoney = 0;
                trust.cellsDestroyed++;
                trust.hoursToNext = DrawHours(rules.MinDays, rules.MaxDays, random ?? SharedRandom); // il lui faut du temps pour se remettre
                if (isHeadquarters)
                {
                    trust.defeated = true;
                    state.storyNews ??= new List<StoryNews>();
                    state.storyNews.Add(new StoryNews { type = StoryNewsType.TrustFallen });
                }
            }
            trust.address = new DiscoveredAddress();
            trust.hoursLeft = 0;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news)
        {
            return news.type == StoryNewsType.TrustStrike || news.type == StoryNewsType.TrustFound || news.type == StoryNewsType.TrustFallen;
        }

        public static string FormatNewsTitle(StoryNews news)
        {
            switch (news.type)
            {
                case StoryNewsType.TrustFound: return news.chapter > 0 ? "LE QUARTIER GÉNÉRAL DU TRUST" : "UNE CELLULE DU TRUST";
                case StoryNewsType.TrustFallen: return "LE TRUST EST TOMBÉ";
                default: return "LE TRUST A FRAPPÉ";
            }
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            TrustRules rules = story?.Trust ?? new TrustRules();
            switch (news.type)
            {
                case StoryNewsType.TrustFound:
                    return FormatFound(news, state, rules);
                case StoryNewsType.TrustFallen:
                    return "Pendant des mois, des hommes que personne n'avait élus ont vendu ce que nos soldats rapportaient. Leur base est vide, leurs comptes "
                        + "sont saisis, et leurs noms sont sur le bureau du président.\n\nReste une question sans réponse. Leur directeur avait un symbiote "
                        + "dans la nuque. Depuis quand donnait-il des ordres pour quelqu'un d'autre ?\n\n<b>Le Trust ne nous volera plus rien.</b>";
                default:
                    return FormatStrike(news, state, rules);
            }
        }

        private static string FormatStrike(StoryNews news, CampaignState state, TrustRules rules)
        {
            TrustState trust = Ensure(state);
            string text = trust.strikes <= 1
                ? "Des virements signés par des officiers qui n'existent pas ont vidé un de nos comptes. Les services secrets ont un nom pour ceux qui font "
                    + "cela : <b>le Trust</b>. Des hommes puissants, sur Terre, qui volent ce que rapporte la porte et le revendent.\n\n"
                : GetStrikeText((TrustStrikeKind)news.chapter) + "\n\n";
            text += $"<b>{news.detail}.</b>\n\n";
            if (IsFound(state))
            {
                return text + $"Nous savons déjà où trouver une de leurs bases : {trust.address.designation}.";
            }
            if (IsInvestigating(state))
            {
                return text + "Notre enquête avance : ce vol a laissé des traces de plus.";
            }
            return text + "Ils ont leur propre porte des étoiles, et des bases hors de la Terre. Une enquête peut en trouver une.\n\n"
                + $"<b>Enquêter</b> : {CampaignRules.FormatBudget(rules.InvestigationCost)}, réponse dans {rules.InvestigationDays} jours "
                + $"({rules.SecurityPostDays} avec un poste de sécurité).\n<b>Ne rien faire</b> : ils recommenceront.";
        }

        private static string GetStrikeText(TrustStrikeKind kind)
        {
            switch (kind)
            {
                case TrustStrikeKind.Materials: return "Un camion est entré dans la base avec de vrais papiers, et il en est reparti avec nos caisses de minerai. Le Trust, encore.";
                case TrustStrikeKind.Laboratory: return "Les disques du laboratoire ont été copiés, puis effacés. Le Trust étudie maintenant nos travaux, et nous les recommençons.";
                case TrustStrikeKind.Press: return "Un dossier sur nos pertes est arrivé dans trois rédactions le même matin. Le Trust veut nous voir fermer, pour prendre notre place.";
                default: return "Un compte de plus a été vidé dans la nuit, par quelqu'un qui connaissait nos codes. Le Trust ne s'est pas arrêté.";
            }
        }

        private static string FormatFound(StoryNews news, CampaignState state, TrustRules rules)
        {
            string time = IsTarget(state, news.detail) ? FormatTimeLeft(state) : $"{rules.StayDays} j";
            string stolen = Ensure(state).stolenMoney > 0 ? $" et {CampaignRules.FormatBudget(state.trust.stolenMoney)} qui sont à nous" : string.Empty;
            string text = news.chapter > 0
                ? $"Les deux cellules tombées ont parlé. Toutes recevaient leurs ordres du même endroit : <b>{news.detail}</b>, la base du directeur. Personne "
                    + "ne l'a jamais vu en plein jour.\n\nPrendre cette base, c'est en finir avec le Trust."
                : $"L'enquête a suivi l'argent jusqu'à une seconde porte des étoiles, puis jusqu'à <b>{news.detail}</b>. Une base sans drapeau, tenue par des "
                    + "hommes entraînés, avec nos armes : grenades, tirs de couverture, et personne qui charge en criant.";
            return text + $"\n\n<b>Ils partiront dans {time}</b> (bouton COMPOSER LA PORTE).\n\nMission réussie : "
                + $"{CampaignRules.FormatBudget(news.chapter > 0 ? rules.HeadquartersMoney : rules.CellMoney)} dans leur caisse{stolen}.";
        }

        public static string FormatTimeLeft(CampaignState state) => IsFound(state) ? CampaignMedical.FormatDuration(state.trust.hoursLeft) : string.Empty;

        /// <summary>Ligne de la liste des chantiers : l'enquête, ou la base trouvée ; vide sinon.</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return IsFound(state) ? $"Base du Trust : {state.trust.address.designation} — {FormatTimeLeft(state)}"
                : IsInvestigating(state) ? $"Enquête sur le Trust — {CampaignMedical.FormatDuration(state.trust.investigationHours)}" : string.Empty;
        }

        /// <summary>Fenêtre de la porte, au-dessus de la description.</summary>
        public static string FormatDestination(CampaignState state, StoryRules story)
        {
            return $"<b>{(IsHeadquarters(state, story?.Trust) ? "QUARTIER GÉNÉRAL DU TRUST" : "CELLULE DU TRUST")}</b> — ils partent dans {FormatTimeLeft(state)}";
        }

        /// <summary>Ligne du rapport de mission (vide si la mission n'était pas contre le Trust, ou perdue).</summary>
        public static string FormatReport(MissionReport report)
        {
            return report == null || !report.trust || !report.victory ? string.Empty
                : (report.trustHeadquarters ? "Quartier général du Trust pris" : "Cellule du Trust détruite") + $", argent saisi : {CampaignRules.FormatBudget(report.trustMoney)}";
        }
    }
}
