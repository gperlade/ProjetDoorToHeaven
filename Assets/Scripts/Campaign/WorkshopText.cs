using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Textes de l'atelier (étape 47), logique pure et testée.</summary>
    public static class WorkshopText
    {
        /// <summary>État affiché dans la liste : la recherche qui manque, ou « 45 000 $, 8 trinium — 4 j ».</summary>
        public static string FormatStatus(CampaignState state, WorkshopRecipe recipe)
        {
            if (!CampaignWorkshop.IsUnlocked(state, recipe))
            {
                return "à rechercher : " + FormatMissingResearch(state, recipe);
            }
            if (recipe.IsShipStage && CampaignPrometheus.GetStage(state) >= recipe.ShipStage)
            {
                return "terminé"; // étape 164
            }
            if (recipe.ShipStage == CampaignPrometheus.Engines && !CampaignPrometheus.Ensure(state).engine)
            {
                return "il manque une hyperpropulsion : abordez un ha'tak";
            }
            return $"{CampaignMaterials.FormatPrice(recipe.Cost, recipe.Naquadah, recipe.Trinium)} — {recipe.Days} j";
        }

        /// <summary>Nom affiché dans la liste, avec le stock quand il y en a : « Gilet au trinium (stock : 1) ».</summary>
        public static string FormatName(CampaignState state, WorkshopRecipe recipe)
        {
            if (recipe.IsVehicle)
            {
                return CampaignVehicles.GetStatus(state) != VehicleStatus.None ? recipe.DisplayName + " (construit)" : recipe.DisplayName; // étape 106
            }
            if (recipe.IsFighter)
            {
                int hangar = CampaignAirspace.CountFighters(state); // étape 138
                return hangar > 0 ? $"{recipe.DisplayName} (hangar : {hangar})" : recipe.DisplayName;
            }
            int stock = CampaignArmory.GetStock(state, recipe.ProductId);
            return stock > 0 ? $"{recipe.DisplayName} (stock : {stock})" : recipe.DisplayName;
        }

        private static string FormatMissingResearch(CampaignState state, WorkshopRecipe recipe)
        {
            var names = new List<string>();
            foreach (ResearchData research in recipe.RequiredResearch)
            {
                if (research != null && !CampaignResearch.IsCompleted(state, research))
                {
                    names.Add(research.DisplayName);
                }
            }
            return string.Join(", ", names);
        }

        /// <summary>Fiche complète : description, caractéristiques, classes qui peuvent l'utiliser, prix, durée et recherches (une ligne chacune).</summary>
        public static string FormatDetails(CampaignState state, WorkshopRecipe recipe, TechnologyRules rules, ArmoryRules armory, string users = "")
        {
            var builder = new StringBuilder(recipe.Description);
            ArmoryOffer product = armory?.Find(recipe.ProductId);
            if (product != null && product.Stats.Length > 0)
            {
                builder.Append("\n\n<b>Caractéristiques :</b> ").Append(product.Stats);
            }
            if (recipe.IsVehicle)
            {
                builder.Append("\n\n<b>Caractéristiques :</b> ").Append(CampaignVehicles.FormatStats(recipe.Vehicle));
            }
            if (recipe.IsFighter)
            {
                builder.Append("\n\n<b>Caractéristiques :</b> ").Append(CampaignAirspace.FormatStats(state, rules?.Airspace));
            }
            if (recipe.IsShipStage)
            {
                builder.Append("\n\n<b>Une fois terminé :</b> ").Append(CampaignPrometheus.FormatEffect(recipe.ShipStage, rules?.Prometheus)); // étape 164
            }
            if (!string.IsNullOrEmpty(users))
            {
                builder.Append("\n<b>Pour :</b> ").Append(users);
            }

            builder.Append("\n\n<b>Prix :</b> ").Append(ResearchText.Colored(CampaignRules.FormatBudget(recipe.Cost), state.budget >= recipe.Cost));
            if (recipe.Naquadah > 0)
            {
                builder.Append(", ").Append(ResearchText.Colored($"{recipe.Naquadah} naquadah", state.naquadah >= recipe.Naquadah));
            }
            if (recipe.Trinium > 0)
            {
                builder.Append(", ").Append(ResearchText.Colored($"{recipe.Trinium} trinium", state.trinium >= recipe.Trinium));
            }
            if (recipe.UsedWeapon != null)
            {
                bool inStock = CampaignArmory.GetStock(state, ArmoryCatalog.GetId(recipe.UsedWeapon)) > 0;
                builder.Append(", ").Append(ResearchText.Colored($"1 × {recipe.UsedWeapon.DisplayName} du stock", inStock));
            }

            if (recipe.ShipStage == CampaignPrometheus.Engines)
            {
                builder.Append(", ").Append(ResearchText.Colored("une hyperpropulsion de ha'tak", CampaignPrometheus.Ensure(state).engine));
            }

            builder.Append("\n<b>Durée :</b> ").Append(recipe.Days).Append(recipe.Days > 1 ? " jours" : " jour").Append(" avec un atelier");
            string separator = "\n<b>Recherche :</b> ";
            foreach (ResearchData research in recipe.RequiredResearch)
            {
                if (research != null)
                {
                    builder.Append(separator).Append(ResearchText.Colored(research.DisplayName, CampaignResearch.IsCompleted(state, research)));
                    separator = ", ";
                }
            }
            return builder.ToString();
        }

        /// <summary>Ligne de la file : « 1. Gilet au trinium — 3 j 4 h ».</summary>
        public static string FormatOrder(CampaignState state, int index, TechnologyRules rules)
        {
            WorkshopRecipe recipe = rules.FindRecipe(state.production[index].recipeId);
            return $"{index + 1}. {(recipe != null ? recipe.DisplayName : "?")} — {ResearchText.FormatRemaining(CampaignWorkshop.GetRemainingHours(state, index, rules))}";
        }

        /// <summary>Ligne de la liste des chantiers : « Atelier : Gilet au trinium — 3 j 4 h (+2 en attente) » (vide sans commande).</summary>
        public static string FormatProgressLine(CampaignState state, TechnologyRules rules)
        {
            if (state?.production == null || state.production.Count == 0 || rules == null)
            {
                return string.Empty;
            }
            WorkshopRecipe recipe = rules.FindRecipe(state.production[0].recipeId);
            string waiting = state.production.Count > 1 ? $" (+{state.production.Count - 1} en attente)" : string.Empty;
            return $"Atelier : {(recipe != null ? recipe.DisplayName : "?")} — {ResearchText.FormatRemaining(CampaignWorkshop.GetRemainingHours(state, 0, rules))}{waiting}";
        }

        public static string FormatCheck(ProductionCheck check)
        {
            switch (check)
            {
                case ProductionCheck.Ok: return string.Empty;
                case ProductionCheck.MissingResearch: return "Une recherche doit être terminée avant.";
                case ProductionCheck.NoRoom: return "Aucun atelier en service : construisez-en un, ou rétablissez l'énergie.";
                case ProductionCheck.QueueFull: return $"File pleine : {CampaignWorkshop.MaxOrders} commandes au plus.";
                case ProductionCheck.MissingWeapon: return "L'arme à démonter manque au stock de l'armurerie.";
                case ProductionCheck.NotEnoughBudget: return "Budget insuffisant.";
                case ProductionCheck.NotEnoughMaterials: return "Matériaux insuffisants : ils se récupèrent sur les ennemis éliminés, zone sécurisée.";
                case ProductionCheck.AlreadyOwned: return "Un seul à la fois : il est déjà construit, ou commandé.";
                case ProductionCheck.HangarFull: return "Hangar plein : tous ses F-302 sont construits, ou commandés.";
                case ProductionCheck.MissingStage: return "L'étape précédente du Prométhée doit être terminée avant.";
                case ProductionCheck.MissingEngine: return "Il manque une hyperpropulsion à copier : abordez un ha'tak en orbite.";
                default: return "Fabrication inconnue.";
            }
        }
    }
}
