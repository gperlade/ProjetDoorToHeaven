using System;
using System.Collections.Generic;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Le Prométhée, premier vaisseau terrien (étape 164), sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class PrometheusState
    {
        /// <summary>Étapes de construction terminées : 0 (rien) à CampaignPrometheus.Stages (armé).</summary>
        public int stage;
        /// <summary>Une hyperpropulsion goa'uld a été rapportée d'un ha'tak abordé : sans elle, pas de moteurs.</summary>
        public bool engine;
        /// <summary>Flottes d'invasion repoussées.</summary>
        public int battles;
    }

    /// <summary>Réglages du Prométhée, créés par CampaignSettings (null : il n'existe pas).</summary>
    public sealed class PrometheusRules
    {
        /// <summary>Confiance gagnée à chaque étape terminée pour la première fois, puis en repoussant la flotte.</summary>
        public int StageConfidence = 5;
        public int BattleConfidence = 10;
        /// <summary>Part des préparatifs de l'invasion qui reste à l'ennemi après la bataille, en %.</summary>
        public int InvasionLeftPercent = 50;
        /// <summary>Moteurs : expéditions plus courtes (en %), et jours de plus pour aborder un ha'tak, suivi de loin.</summary>
        public int ExpeditionPercent = 25;
        public int ShipDays = 4;
    }

    /// <summary>
    /// Le Prométhée (étape 164), logique pure et testable : le grand projet de la fin de campagne. Trois étapes à l'atelier, l'une après l'autre.
    /// La coque rassure le gouvernement ; les moteurs, copiés sur ceux d'un ha'tak abordé, raccourcissent les expéditions ; armé, il coupe les renforts
    /// des vaisseaux que nous abordons, et il repousse la flotte d'invasion une fois. Il en revient sans son armement, qu'il faut refaire.
    /// </summary>
    public static class CampaignPrometheus
    {
        public const string Name = "Prométhée";
        public const int Hull = 1;
        public const int Engines = 2;
        public const int Weapons = 3;
        /// <summary>Nombre d'étapes.</summary>
        public const int Stages = Weapons;

        /// <summary>État du vaisseau, créé s'il manque (sauvegarde d'avant l'étape 164).</summary>
        public static PrometheusState Ensure(CampaignState state) => state.prometheus ??= new PrometheusState();

        public static int GetStage(CampaignState state) => state?.prometheus != null ? Math.Clamp(state.prometheus.stage, 0, Stages) : 0;

        /// <summary>Il vole.</summary>
        public static bool HasEngines(CampaignState state) => GetStage(state) >= Engines;

        /// <summary>Il peut se battre.</summary>
        public static bool IsArmed(CampaignState state) => GetStage(state) >= Weapons;

        // ------------------------------------------------------------------
        // Construction, à l'atelier
        // ------------------------------------------------------------------

        public static string GetStageId(int stage) => "Prometheus" + stage;

        public static string GetStageName(int stage)
        {
            return Name + (stage == Hull ? " : la coque" : stage == Engines ? " : les moteurs" : " : l'armement");
        }

        /// <summary>L'atelier ne montre que l'étape à faire (ou la dernière, quand tout est fini).</summary>
        public static bool IsListed(CampaignState state, int stage, TechnologyRules rules)
        {
            return rules?.Prometheus != null && stage == Math.Min(GetStage(state) + 1, Stages);
        }

        /// <summary>Les recherches de la première étape sont faites, et rien n'est commencé : le moment d'en parler au joueur.</summary>
        public static bool IsPossible(CampaignState state, TechnologyRules rules)
        {
            if (state == null || rules?.Prometheus == null || GetStage(state) > 0)
            {
                return false;
            }
            foreach (WorkshopRecipe recipe in rules.Recipes)
            {
                if (recipe.ShipStage == Hull)
                {
                    return CampaignWorkshop.IsUnlocked(state, recipe);
                }
            }
            return false;
        }

        /// <summary>Peut-on commander cette étape ? (Recherche, budget et matériaux sont vérifiés par l'atelier.)</summary>
        public static ProductionCheck Check(CampaignState state, int stage, TechnologyRules rules)
        {
            if (rules?.Prometheus == null)
            {
                return ProductionCheck.Unknown;
            }
            int done = GetStage(state);
            if (stage <= done || IsOrdered(state, rules))
            {
                return ProductionCheck.AlreadyOwned;
            }
            if (stage > done + 1)
            {
                return ProductionCheck.MissingStage;
            }
            return stage == Engines && !Ensure(state).engine ? ProductionCheck.MissingEngine : ProductionCheck.Ok;
        }

        private static bool IsOrdered(CampaignState state, TechnologyRules rules)
        {
            foreach (ProductionOrder order in state.production ?? new List<ProductionOrder>())
            {
                WorkshopRecipe recipe = rules.FindRecipe(order.recipeId);
                if (recipe != null && recipe.IsShipStage)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>L'atelier a terminé une étape : une nouvelle, et la confiance du gouvernement (pas pour un armement refait).</summary>
        public static void Build(CampaignState state, int stage, PrometheusRules rules)
        {
            PrometheusState ship = Ensure(state);
            if (stage <= ship.stage)
            {
                return;
            }
            ship.stage = Math.Min(stage, Stages);
            if (rules != null && ship.battles == 0)
            {
                state.confidence = Math.Clamp(state.confidence + rules.StageConfidence, 0, 100);
            }
            AddNews(state, StoryNewsType.Prometheus, ship.stage);
        }

        /// <summary>Un ha'tak est à nous : ses moteurs servent de modèle. Retourne vrai la première fois.</summary>
        public static bool TakeEngine(CampaignState state)
        {
            PrometheusState ship = Ensure(state);
            if (ship.engine)
            {
                return false;
            }
            ship.engine = true;
            return true;
        }

        // ------------------------------------------------------------------
        // Ce qu'il change
        // ------------------------------------------------------------------

        /// <summary>La flotte part vers la Terre : armé, il la repousse. Retourne faux si rien ne l'arrête.</summary>
        public static bool TryRepel(CampaignState state, StoryRules story)
        {
            if (story?.Prometheus == null || !IsArmed(state))
            {
                return false;
            }
            PrometheusRules rules = story.Prometheus;
            PrometheusState ship = Ensure(state);
            ship.battles++;
            ship.stage = Engines; // l'armement est à refaire
            state.invasionCountdown = 0;
            state.invasionPoints = story.HoursPerSegment * story.SegmentCount * Math.Clamp(rules.InvasionLeftPercent, 0, 90) / 100;
            state.confidence = Math.Clamp(state.confidence + rules.BattleConfidence, 0, 100);
            AddNews(state, StoryNewsType.PrometheusBattle, CampaignStory.GetSegments(state, story));
            return true;
        }

        /// <summary>Durée d'une expédition, en jours : plus courte quand il peut déposer l'équipe.</summary>
        public static int GetExpeditionDays(CampaignState state, int days, int percent)
        {
            return HasEngines(state) ? Math.Max(1, (days * (100 - Math.Clamp(percent, 0, 90)) + 99) / 100) : days;
        }

        /// <summary>Mission à bord d'un vaisseau ennemi : armé, il l'occupe, et aucun renfort n'arrive.</summary>
        public static void PreparePlan(CampaignState state, MissionPlan plan)
        {
            if (plan != null)
            {
                plan.shipCover = plan.IsInsideShip && IsArmed(state);
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Effet d'une étape, pour la fiche de l'atelier.</summary>
        public static string FormatEffect(int stage, PrometheusRules rules)
        {
            rules ??= new PrometheusRules();
            switch (stage)
            {
                case Hull: return $"confiance +{rules.StageConfidence}. Il ne vole pas encore : les moteurs, puis l'armement, viendront ensuite.";
                case Engines: return $"confiance +{rules.StageConfidence}. Il vole : expéditions {rules.ExpeditionPercent} % plus courtes, et {rules.ShipDays} jours de plus pour aborder un ha'tak.";
                default: return "aucun renfort n'arrive quand nous abordons un vaisseau. Si la flotte d'invasion part, il la repousse une fois ; son armement est ensuite à refaire.";
            }
        }

        /// <summary>« Le Prométhée tient ce vaisseau sous son feu : aucun renfort n'arrivera. » (vide ailleurs, ou s'il n'est pas armé).</summary>
        public static string FormatCover(CampaignState state, string destinationDescription)
        {
            return IsArmed(state) && EnvironmentResolver.Resolve(destinationDescription).EnvironmentId == EnvironmentChoice.Ship
                ? $"Le {Name} tient ce vaisseau sous son feu : aucun renfort n'arrivera." : string.Empty;
        }

        /// <summary>Ligne du bilan complet (vide si rien n'est construit).</summary>
        public static string FormatEpilogue(CampaignState state)
        {
            int stage = GetStage(state);
            int battles = state?.prometheus != null ? state.prometheus.battles : 0;
            if (battles > 0)
            {
                return $"Le {Name} : {(battles > 1 ? battles + " flottes d'invasion repoussées" : "une flotte d'invasion repoussée")}";
            }
            return stage == 0 ? string.Empty : $"Le {Name} : {(stage >= Weapons ? "armé, en orbite" : stage >= Engines ? "il vole, sans armes" : "une coque, sans moteurs")}";
        }

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Prometheus || news.type == StoryNewsType.PrometheusBattle;

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.PrometheusBattle ? "LA FLOTTE EST REPOUSSÉE"
                : news.chapter == Hull ? "LA COQUE DU PROMÉTHÉE" : news.chapter == Engines ? "LE PROMÉTHÉE VOLE" : "LE PROMÉTHÉE EST ARMÉ";
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            PrometheusRules rules = story?.Prometheus ?? new PrometheusRules();
            if (news.type == StoryNewsType.PrometheusBattle)
            {
                return "La flotte est sortie de l'hyperespace au-dessus de la Lune. Le Prométhée l'attendait, seul.\n\n"
                    + "Six heures de combat. Deux ha'taks détruits, un troisième en feu, et les autres ont fait demi-tour. Notre vaisseau rentre en remorque : "
                    + "la coque est percée et il ne reste rien de son armement, mais l'équipage est vivant.\n\n"
                    + $"<b>L'invasion est repoussée.</b> L'ennemi doit reconstruire : préparatifs ramenés à {news.chapter} crans sur {story?.SegmentCount ?? 12}, confiance +{rules.BattleConfidence}.\n\n"
                    + "Pour qu'il puisse recommencer, refaites son armement à l'atelier.";
            }
            switch (news.chapter)
            {
                case Hull:
                    return "Dans un hangar souterrain, la dernière plaque de trinium est posée. C'est la première coque terrienne faite pour les étoiles, "
                        + $"et le gouvernement a enfin quelque chose à montrer (confiance +{rules.StageConfidence}).\n\n"
                        + (state?.prometheus != null && state.prometheus.engine
                            ? "L'hyperpropulsion prise à bord du ha'tak attend au milieu du hangar : <b>l'atelier peut commencer les moteurs</b>."
                            : "Il lui manque des moteurs, et nous ne savons pas en faire. <b>Abordez un ha'tak en orbite</b> : son hyperpropulsion servira de modèle.");
                case Engines:
                    return "À trois heures du matin, le Prométhée a quitté le sol. À trois heures vingt, il passait derrière la Lune. Personne n'a dormi à la base.\n\n"
                        + $"Il déposera nos équipes au plus près : <b>expéditions {rules.ExpeditionPercent} % plus courtes</b>. Il suivra aussi les ha'taks de loin : "
                        + $"<b>{rules.ShipDays} jours de plus pour les aborder</b>.\n\nIl lui reste à recevoir son armement.";
                default:
                    return "Canons électromagnétiques, missiles au naquadah, boucliers. Le Prométhée peut maintenant se battre.\n\n"
                        + "Quand nous abordons un vaisseau, il l'occupe : <b>aucun renfort n'arrive à bord</b>. Et si la flotte d'invasion part vers la Terre, "
                        + "<b>il ira à sa rencontre et la repoussera, une fois</b>.";
            }
        }

        private static void AddNews(CampaignState state, StoryNewsType type, int number)
        {
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = type, chapter = number });
        }
    }
}
