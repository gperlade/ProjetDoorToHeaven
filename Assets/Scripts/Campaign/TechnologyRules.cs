using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Réglages de la recherche et de l'entraînement (étape 46), créés par CampaignSettings.TechnologyRules :
    /// projets connus, fiches des salles, et aide des soldats de la base (Scientifiques au laboratoire, Jaffas à l'entraînement).
    /// </summary>
    public sealed class TechnologyRules
    {
        private readonly Dictionary<string, ResearchData> projectsById = new Dictionary<string, ResearchData>();
        private readonly Dictionary<string, WorkshopRecipe> recipesById = new Dictionary<string, WorkshopRecipe>();

        /// <summary>Projets dans l'ordre d'affichage.</summary>
        public IReadOnlyList<ResearchData> Projects { get; }
        /// <summary>Fabrications de l'atelier (étape 47), dans l'ordre d'affichage.</summary>
        public IReadOnlyList<WorkshopRecipe> Recipes { get; }
        /// <summary>Fiche d'une salle (énergie : une salle désactivée ne travaille plus).</summary>
        public Func<RoomType, RoomData> FindRoom { get; }
        /// <summary>Classe dont les soldats disponibles aident le laboratoire (vide : aucune).</summary>
        public string ResearcherClassId { get; }
        /// <summary>Vitesse du laboratoire en plus par Scientifique disponible, en %, et nombre de Scientifiques comptés au plus.</summary>
        public int ResearcherBonusPercent { get; }
        public int MaxResearchers { get; }
        /// <summary>Classe qui aide de la même façon le centre d'entraînement (étape 75 ; vide : aucune).</summary>
        public string TrainerClassId { get; }
        /// <summary>Règles des grades (recrues déjà instruites, noms des grades demandés).</summary>
        public ProgressionRules Progression { get; }
        /// <summary>Alliances (étape 83) : leurs bonus permanents s'ajoutent à ceux des projets (null : aucune).</summary>
        public AllianceRules Alliances { get; set; }
        /// <summary>Percées et inspirations (étape 107 ; null : aucune).</summary>
        public InsightRules Insights { get; set; }
        /// <summary>Spécialistes civils (étape 108 ; null : aucun effet).</summary>
        public StaffRules Staff { get; set; }
        /// <summary>Espace aérien (étape 138) : places du hangar et valeurs des F-302 (null : valeurs d'origine).</summary>
        public AirspaceRules Airspace { get; set; }
        /// <summary>Le Prométhée (étape 164 ; null : ses étapes n'apparaissent pas à l'atelier).</summary>
        public PrometheusRules Prometheus { get; set; }
        public int MaxFighters => Airspace != null ? Airspace.MaxFighters : new AirspaceRules().MaxFighters;

        public TechnologyRules(IReadOnlyList<ResearchData> projects, Func<RoomType, RoomData> findRoom, string researcherClassId = "",
            int researcherBonusPercent = 10, int maxResearchers = 5, ProgressionRules progression = null,
            IReadOnlyList<WorkshopRecipe> recipes = null, string trainerClassId = "")
        {
            TrainerClassId = trainerClassId ?? string.Empty;
            var known = new List<ResearchData>();
            if (projects != null)
            {
                foreach (ResearchData project in projects)
                {
                    if (project != null && !projectsById.ContainsKey(project.Id))
                    {
                        projectsById.Add(project.Id, project);
                        known.Add(project);
                    }
                }
            }
            Projects = known;
            var knownRecipes = new List<WorkshopRecipe>();
            if (recipes != null)
            {
                foreach (WorkshopRecipe recipe in recipes)
                {
                    if (recipe != null && !recipesById.ContainsKey(recipe.Id))
                    {
                        recipesById.Add(recipe.Id, recipe);
                        knownRecipes.Add(recipe);
                    }
                }
            }
            Recipes = knownRecipes;
            FindRoom = findRoom;
            ResearcherClassId = researcherClassId ?? string.Empty;
            ResearcherBonusPercent = Math.Max(0, researcherBonusPercent);
            MaxResearchers = Math.Max(0, maxResearchers);
            Progression = progression;
        }

        public ResearchData Find(string id)
        {
            return !string.IsNullOrEmpty(id) && projectsById.TryGetValue(id, out ResearchData project) ? project : null;
        }

        public WorkshopRecipe FindRecipe(string id)
        {
            return !string.IsNullOrEmpty(id) && recipesById.TryGetValue(id, out WorkshopRecipe recipe) ? recipe : null;
        }

        /// <summary>Plus grande équipe possible une fois tous les projets terminés (nombre d'emplacements à dessiner).</summary>
        public int GetMaxSquadSize(int baseSize)
        {
            int size = baseSize;
            foreach (ResearchData project in Projects)
            {
                foreach (ResearchEffect effect in project.Effects)
                {
                    size += effect.type == ResearchEffectType.SquadSize ? effect.value : 0;
                }
            }
            return Math.Clamp(size, 1, CampaignResearch.MaxSquadSize);
        }
    }

    /// <summary>Ce qui s'est terminé pendant que le temps passait (recherches, programmes, fabrications), pour les messages.</summary>
    public sealed class TechnologyResults
    {
        public List<ResearchData> Researched { get; } = new List<ResearchData>();

        /// <summary>Fabrications terminées (étape 47), déjà rangées à l'armurerie.</summary>
        public List<WorkshopRecipe> Produced { get; } = new List<WorkshopRecipe>();

        public bool IsEmpty => Researched.Count == 0 && Produced.Count == 0;

        public void Clear()
        {
            Researched.Clear();
            Produced.Clear();
        }
    }

    /// <summary>Avancement d'un projet de recherche ou d'entraînement, tel qu'il est sauvegardé.</summary>
    [Serializable]
    public sealed class ResearchProgress
    {
        public string id = string.Empty;
        /// <summary>Travail fait (CampaignResearch.PointsPerHour points par heure et par salle). Gardé si on change de projet.</summary>
        public int points;
        public bool completed;
        /// <summary>Jour de campagne de la fin (affichage).</summary>
        public int completedDay;
    }

    /// <summary>
    /// Bonus donnés par les projets terminés. Recalculés à chaque fin de projet et au chargement (CampaignResearch.RefreshBonuses) :
    /// les autres règles (soins, adresses, expérience, équipe) les lisent ici sans connaître la recherche.
    /// </summary>
    [Serializable]
    public sealed class CampaignBonuses
    {
        public int squadSize;
        public int healingSpeed;
        public int discoverySpeed;
        public int experience;
        public int recruitRank;
        public int recoveredMaterials;
        public int generatorEnergy;
        /// <summary>Au-dessus de 0 : les soldats sont testés (étape 91).</summary>
        public int ancientGene;
    }
}
