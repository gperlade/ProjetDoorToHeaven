using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Skills;

namespace DoorToHeaven.Campaign
{
    /// <summary>Textes de la recherche et de l'entraînement (étape 46), logique pure et testée.</summary>
    public static class ResearchText
    {
        private const string MissingColor = "#FF7F6E";
        private const string DoneColor = "#8CFF8C";

        /// <summary>Couleur d'une percée ou d'une inspiration.</summary>
        private const string IdeaColor = "#7FD8E8";

        public static string GetBranchName(ResearchBranch branch)
        {
            return branch == ResearchBranch.Training ? "Entraînement" : "Recherche";
        }

        public static string GetRoomName(ResearchBranch branch)
        {
            return branch == ResearchBranch.Training ? "centre d'entraînement" : "laboratoire";
        }

        /// <summary>« +1 soldat dans l'équipe », « soins 50 % plus rapides »…</summary>
        public static string FormatEffect(ResearchEffect effect)
        {
            switch (effect.type)
            {
                case ResearchEffectType.SquadSize: return $"+{effect.value} soldat{(effect.value > 1 ? "s" : string.Empty)} dans l'équipe";
                case ResearchEffectType.HealingSpeed: return $"soins {effect.value} % plus rapides";
                case ResearchEffectType.DiscoverySpeed: return $"adresses trouvées {effect.value} % plus vite";
                case ResearchEffectType.Experience: return $"+{effect.value} % d'expérience en mission";
                case ResearchEffectType.RecruitRank: return "les nouvelles recrues arrivent déjà promues";
                case ResearchEffectType.RecoveredMaterials: return $"+{effect.value} % de matériaux récupérés en mission";
                case ResearchEffectType.GeneratorEnergy: return $"+{effect.value} d'énergie par générateur";
                case ResearchEffectType.AncientGene: return "révèle les soldats qui portent le gène des Anciens, et leurs pouvoirs";
                default: return effect.type.ToString();
            }
        }

        /// <summary>
        /// Effets d'un projet, un par ligne, puis ce qu'il ouvre : « Tous les soldats : +1 dégât », « Ouvre : Munitions à pointe de trinium ».
        /// </summary>
        public static string FormatEffects(ResearchData project, TechnologyRules rules)
        {
            var lines = new List<string>();
            foreach (ResearchEffect effect in project.Effects)
            {
                string text = FormatEffect(effect);
                lines.Add(char.ToUpper(text[0]) + text.Substring(1));
            }
            if (project.SquadModifiers.Count > 0)
            {
                lines.Add("Tous les soldats : " + SkillTreeText.FormatSummary(project.SquadModifiers));
            }
            if (project.RequiredChapters > 0)
            {
                lines.Add("Fait avancer l'histoire"); // étape 48
            }
            string unlocks = FormatUnlocks(project, rules);
            if (unlocks.Length > 0)
            {
                lines.Add("Ouvre : " + unlocks);
            }
            string products = FormatProducts(project, rules);
            if (products.Length > 0)
            {
                lines.Add("Atelier : " + products);
            }
            return string.Join("\n", lines);
        }

        /// <summary>Fabrications de l'atelier qui demandent ce projet (étape 47).</summary>
        private static string FormatProducts(ResearchData project, TechnologyRules rules)
        {
            var names = new List<string>();
            if (rules != null)
            {
                foreach (WorkshopRecipe recipe in rules.Recipes)
                {
                    foreach (ResearchData required in recipe.RequiredResearch)
                    {
                        if (required == project)
                        {
                            names.Add(recipe.ProductName);
                        }
                    }
                }
            }
            return string.Join(", ", names);
        }

        /// <summary>Projets qui demandent celui-ci.</summary>
        private static string FormatUnlocks(ResearchData project, TechnologyRules rules)
        {
            var names = new List<string>();
            if (rules != null)
            {
                foreach (ResearchData other in rules.Projects)
                {
                    foreach (ResearchData required in other.Prerequisites)
                    {
                        if (required == project && !other.IsBreakthrough) // une percée est une surprise (étape 107)
                        {
                            names.Add(other.DisplayName);
                        }
                    }
                }
            }
            return string.Join(", ", names);
        }

        /// <summary>État affiché dans la liste : « terminé », « en cours — 3 j 4 h », « en attente », ou le prix.</summary>
        public static string FormatStatus(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            ResearchCheck check = CampaignResearch.Check(state, project, rules);
            switch (check)
            {
                case ResearchCheck.Completed:
                    return $"<color={DoneColor}>terminé</color>";
                case ResearchCheck.InProgress:
                    return "en cours — " + FormatRemaining(CampaignResearch.GetRemainingHours(state, project, rules));
                case ResearchCheck.MissingPrerequisite:
                    return "recherche précédente à terminer";
                case ResearchCheck.EnemyNotDefeated:
                    return $"ennemi à vaincre : {project.RequiredEnemy.DisplayName}";
                default:
                    string mark = CampaignInsights.FormatMark(state, project); // étape 107
                    return CampaignResearch.IsPaid(state, project)
                        ? "commencé, en attente"
                        : mark.Length > 0 ? $"<color={IdeaColor}>{mark}</color>"
                        : $"{CampaignMaterials.FormatPrice(project.Cost, project.Naquadah, project.Trinium)} — {project.Days} j";
            }
        }

        /// <summary>« 3 j 4 h », ou « arrêté » sans salle active.</summary>
        public static string FormatRemaining(int hours)
        {
            return hours < 0 ? "arrêté" : BaseConstruction.FormatDuration(Math.Max(1, hours));
        }

        /// <summary>Fiche complète d'un projet : description, effets, prix, durée et conditions (en rouge si elles manquent).</summary>
        public static string FormatDetails(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            var builder = new StringBuilder();
            string mark = CampaignInsights.FormatMark(state, project); // étape 107
            if (mark.Length > 0)
            {
                builder.Append($"<color={IdeaColor}><b>{mark}</b>{(project.IsBreakthrough ? string.Empty : " : la moitié du travail est déjà faite")}</color>\n");
            }
            builder.Append(project.Description);
            string effects = FormatEffects(project, rules);
            if (effects.Length > 0)
            {
                builder.Append("\n\n<b>Effets</b>\n").Append(effects);
            }
            if (CampaignResearch.IsCompleted(state, project))
            {
                return builder.ToString();
            }

            bool paid = CampaignResearch.IsPaid(state, project);
            builder.Append("\n\n<b>Prix</b>\n");
            if (paid)
            {
                builder.Append("Déjà payé");
            }
            else
            {
                builder.Append(Colored(CampaignRules.FormatBudget(project.Cost), state.budget >= project.Cost));
                if (project.Naquadah > 0)
                {
                    builder.Append(", ").Append(Colored($"{project.Naquadah} naquadah", state.naquadah >= project.Naquadah));
                }
                if (project.Trinium > 0)
                {
                    builder.Append(", ").Append(Colored($"{project.Trinium} trinium", state.trinium >= project.Trinium));
                }
            }

            builder.Append("\n\n<b>Durée</b>\n");
            int remaining = CampaignResearch.GetRemainingHours(state, project, rules);
            builder.Append(remaining < 0 ? $"{project.Days} jours" : BaseConstruction.FormatDuration(Math.Max(1, remaining)));
            int help = CampaignResearch.GetHelpPercent(state, project.Branch, rules);
            if (help > 0 && remaining >= 0)
            {
                string helpers = project.Branch == ResearchBranch.Laboratory ? "Scientifiques" : "Jaffas";
                builder.Append($" ({helpers} disponibles : +{help} % de vitesse)");
            }
            int advance = CampaignResearch.GetAdvanceHours(state, project, rules); // étape 125
            if (advance > 0)
            {
                builder.Append($"\n{BaseConstruction.FormatDuration(advance)} de moins grâce aux dalles des Anciens.");
            }

            string conditions = paid ? string.Empty : FormatConditions(state, project, rules);
            if (conditions.Length > 0)
            {
                builder.Append("\n\n<b>Conditions</b>\n").Append(conditions);
            }
            return builder.ToString();
        }

        private static string FormatConditions(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            var lines = new List<string>();
            foreach (ResearchData required in project.Prerequisites)
            {
                if (required != null)
                {
                    string text = required.Branch == ResearchBranch.Training ? $"Programme « {required.DisplayName} » terminé" : $"Recherche « {required.DisplayName} » terminée";
                    lines.Add(Colored(text, CampaignResearch.IsCompleted(state, required)));
                }
            }
            if (project.RequiredRank > 0)
            {
                lines.Add(Colored($"Un soldat au grade de {GetRankName(project.RequiredRank, rules)}", CampaignResearch.HasRank(state, project.RequiredRank)));
            }
            if (project.RequiredEnemy != null)
            {
                lines.Add(Colored($"Avoir vaincu un ennemi « {project.RequiredEnemy.DisplayName} », zone sécurisée", CampaignResearch.HasDefeated(state, project.RequiredEnemy)));
            }
            if (project.Sample != null)
            {
                bool inStock = CampaignArmory.GetStock(state, ArmoryCatalog.GetId(project.Sample)) > 0;
                lines.Add(Colored($"1 × {project.Sample.DisplayName} à démonter (stock de l'armurerie)", inStock));
            }
            return string.Join("\n", lines);
        }

        /// <summary>« Caporal (Garde du temple chez les Jaffa) ».</summary>
        public static string GetRankName(int rank, TechnologyRules rules)
        {
            IReadOnlyList<RankTitle> earth = rules?.Progression != null ? rules.Progression.EarthRanks : ProgressionSettings.DefaultEarthRanks;
            IReadOnlyList<RankTitle> jaffa = rules?.Progression != null ? rules.Progression.JaffaRanks : ProgressionSettings.DefaultJaffaRanks;
            string earthName = rank < earth.Count ? earth[rank].name : $"grade {rank + 1}";
            return rank < jaffa.Count ? $"{earthName} ({jaffa[rank].name} chez les Jaffa)" : earthName;
        }

        /// <summary>Texte normal, ou en rouge si la condition n'est pas remplie.</summary>
        internal static string Colored(string text, bool ok)
        {
            return ok ? text : $"<color={MissingColor}>{text}</color>";
        }

        /// <summary>Ligne de la liste des chantiers : « Recherche : Étude du naquadah — 3 j 4 h » (vide s'il n'y en a pas).</summary>
        public static string FormatProgressLines(CampaignState state, TechnologyRules rules)
        {
            if (state == null || rules == null)
            {
                return string.Empty;
            }
            var lines = new List<string>(2);
            foreach (ResearchBranch branch in new[] { ResearchBranch.Laboratory, ResearchBranch.Training })
            {
                ResearchData project = CampaignResearch.GetActive(state, branch, rules);
                if (project != null)
                {
                    lines.Add($"{GetBranchName(branch)} : {project.DisplayName} — {FormatRemaining(CampaignResearch.GetRemainingHours(state, project, rules))}");
                }
            }
            return string.Join("\n", lines);
        }

        public static string FormatCheck(ResearchCheck check, ResearchBranch branch)
        {
            switch (check)
            {
                case ResearchCheck.Ok: return string.Empty;
                case ResearchCheck.Completed: return "Déjà terminé.";
                case ResearchCheck.InProgress: return "En cours.";
                case ResearchCheck.NoRoom: return $"Aucun {GetRoomName(branch)} en service : construisez-en un, ou rétablissez l'énergie.";
                case ResearchCheck.MissingPrerequisite: return "Une autre recherche doit être terminée avant.";
                case ResearchCheck.RankTooLow: return "Aucun soldat n'a encore le grade demandé.";
                case ResearchCheck.EnemyNotDefeated: return "Cet ennemi n'a pas encore été vaincu.";
                case ResearchCheck.MissingSample: return "Il faut une arme ennemie en stock à l'armurerie.";
                case ResearchCheck.NotEnoughBudget: return "Budget insuffisant.";
                case ResearchCheck.NotEnoughMaterials: return "Matériaux insuffisants : ils se récupèrent sur les ennemis éliminés, zone sécurisée.";
                default: return "Projet inconnu.";
            }
        }
    }
}
