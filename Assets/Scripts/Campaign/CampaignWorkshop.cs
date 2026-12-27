using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Peut-on commander cette fabrication ?</summary>
    public enum ProductionCheck
    {
        Ok = 0,
        Unknown = 1,
        MissingResearch = 2,
        NoRoom = 3,
        QueueFull = 4,
        MissingWeapon = 5,
        NotEnoughBudget = 6,
        NotEnoughMaterials = 7,
        AlreadyOwned = 8,
        /// <summary>Tous les F-302 que le hangar peut accueillir sont construits ou commandés (étape 138).</summary>
        HangarFull = 9,
        /// <summary>Prométhée (étape 164) : l'étape d'avant n'est pas finie, ou il manque une hyperpropulsion à copier.</summary>
        MissingStage = 10,
        MissingEngine = 11
    }

    /// <summary>Une fabrication commandée (payée), telle qu'elle est sauvegardée.</summary>
    [Serializable]
    public sealed class ProductionOrder
    {
        public string recipeId = string.Empty;
        /// <summary>Travail déjà fait (CampaignResearch.PointsPerHour points par heure et par atelier).</summary>
        public int points;
    }

    /// <summary>
    /// Atelier (étape 47), logique pure et testable : fabrications commandées et payées tout de suite, faites l'une après l'autre.
    /// Tous les ateliers actifs travaillent sur la première de la file. Le produit va au stock de l'armurerie (un véhicule, au garage).
    /// Une commande annulée est entièrement remboursée.
    /// </summary>
    public static class CampaignWorkshop
    {
        /// <summary>Nombre de commandes au plus dans la file.</summary>
        public const int MaxOrders = 6;

        public static int GetRequiredPoints(WorkshopRecipe recipe)
        {
            return recipe.Days * BaseConstruction.HoursPerDay * CampaignResearch.PointsPerHour;
        }

        /// <summary>Vrai si toutes les recherches demandées sont terminées.</summary>
        public static bool IsUnlocked(CampaignState state, WorkshopRecipe recipe)
        {
            foreach (ResearchData research in recipe.RequiredResearch)
            {
                if (research != null && !CampaignResearch.IsCompleted(state, research))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Faux pour une fabrication que l'atelier ne montre pas encore, ou plus : les étapes du Prométhée viennent l'une après l'autre.</summary>
        public static bool IsListed(CampaignState state, WorkshopRecipe recipe, TechnologyRules rules)
        {
            return recipe != null && (!recipe.IsShipStage || CampaignPrometheus.IsListed(state, recipe.ShipStage, rules));
        }

        public static ProductionCheck Check(CampaignState state, WorkshopRecipe recipe, TechnologyRules rules)
        {
            if (state == null || recipe == null || rules == null || rules.FindRecipe(recipe.Id) == null || recipe.ProductId.Length == 0)
            {
                return ProductionCheck.Unknown;
            }
            if (!IsUnlocked(state, recipe))
            {
                return ProductionCheck.MissingResearch;
            }
            if (recipe.IsVehicle && CampaignVehicles.IsOwnedOrOrdered(state, rules))
            {
                return ProductionCheck.AlreadyOwned; // étape 106
            }
            if (recipe.IsFighter && CampaignAirspace.CountOwnedOrOrdered(state, rules) >= rules.MaxFighters)
            {
                return ProductionCheck.HangarFull; // étape 138
            }
            if (recipe.IsShipStage)
            {
                ProductionCheck ship = CampaignPrometheus.Check(state, recipe.ShipStage, rules); // étape 164
                if (ship != ProductionCheck.Ok)
                {
                    return ship;
                }
            }
            if (GetRate(state, rules) <= 0)
            {
                return ProductionCheck.NoRoom;
            }
            if (state.production != null && state.production.Count >= MaxOrders)
            {
                return ProductionCheck.QueueFull;
            }
            if (recipe.UsedWeapon != null && CampaignArmory.GetStock(state, ArmoryCatalog.GetId(recipe.UsedWeapon)) <= 0)
            {
                return ProductionCheck.MissingWeapon;
            }
            if (state.budget < recipe.Cost)
            {
                return ProductionCheck.NotEnoughBudget;
            }
            return CampaignMaterials.CanPay(state, recipe.Naquadah, recipe.Trinium) ? ProductionCheck.Ok : ProductionCheck.NotEnoughMaterials;
        }

        /// <summary>Commande une fabrication : prix, matériaux et arme démontée pris tout de suite, ajoutée à la fin de la file.</summary>
        public static ProductionCheck TryOrder(CampaignState state, WorkshopRecipe recipe, TechnologyRules rules)
        {
            ProductionCheck check = Check(state, recipe, rules);
            if (check != ProductionCheck.Ok)
            {
                return check;
            }
            state.budget -= recipe.Cost;
            CampaignMaterials.Pay(state, recipe.Naquadah, recipe.Trinium);
            if (recipe.UsedWeapon != null)
            {
                CampaignArmory.AddStock(state, ArmoryCatalog.GetId(recipe.UsedWeapon), -1);
            }
            state.production ??= new List<ProductionOrder>();
            state.production.Add(new ProductionOrder { recipeId = recipe.Id });
            return ProductionCheck.Ok;
        }

        /// <summary>Annule une commande de la file : tout est rendu (argent, matériaux, arme). Retourne false si elle n'existe pas.</summary>
        public static bool Cancel(CampaignState state, int index, TechnologyRules rules)
        {
            if (state?.production == null || index < 0 || index >= state.production.Count)
            {
                return false;
            }
            WorkshopRecipe recipe = rules?.FindRecipe(state.production[index].recipeId);
            state.production.RemoveAt(index);
            if (recipe != null)
            {
                state.budget += recipe.Cost;
                state.naquadah += recipe.Naquadah;
                state.trinium += recipe.Trinium;
                if (recipe.UsedWeapon != null)
                {
                    CampaignArmory.AddStock(state, ArmoryCatalog.GetId(recipe.UsedWeapon), 1);
                }
            }
            return true;
        }

        /// <summary>Points de travail par heure (0 : aucun atelier actif, la file attend).</summary>
        public static int GetRate(CampaignState state, TechnologyRules rules)
        {
            return CampaignResearch.CountActiveRooms(state, RoomType.Workshop, rules) * CampaignResearch.PointsPerHour
                * (100 + CampaignDirectives.GetValue(state, DirectiveType.Workshop)) / 100 // étape 98
                + CampaignResearch.GetStaffRate(state, RoomType.Workshop, rules); // étape 108
        }

        /// <summary>Heures avant la fin de la commande n° index, celles d'avant comprises (−1 : arrêté, aucun atelier actif).</summary>
        public static int GetRemainingHours(CampaignState state, int index, TechnologyRules rules)
        {
            int rate = GetRate(state, rules);
            if (rate <= 0 || state.production == null || index < 0 || index >= state.production.Count)
            {
                return -1;
            }
            int left = 0;
            for (int i = 0; i <= index; i++)
            {
                WorkshopRecipe recipe = rules.FindRecipe(state.production[i].recipeId);
                left += recipe != null ? Math.Max(0, GetRequiredPoints(recipe) - state.production[i].points) : 0;
            }
            return (left + rate - 1) / rate;
        }

        /// <summary>Fait avancer la file ; ce qui est fabriqué va au stock de l'armurerie et dans finished (facultatif).</summary>
        public static void Progress(CampaignState state, int hours, TechnologyRules rules, TechnologyResults finished = null)
        {
            if (state?.production == null || state.production.Count == 0 || rules == null || hours <= 0)
            {
                return;
            }
            int work = GetRate(state, rules) * hours;
            while (work > 0 && state.production.Count > 0)
            {
                ProductionOrder order = state.production[0];
                WorkshopRecipe recipe = rules.FindRecipe(order.recipeId);
                if (recipe == null)
                {
                    state.production.RemoveAt(0); // fabrication retirée du projet : la commande disparaît
                    continue;
                }
                int left = GetRequiredPoints(recipe) - order.points;
                if (work < left)
                {
                    order.points += work;
                    return;
                }
                work -= left;
                state.production.RemoveAt(0);
                if (recipe.IsVehicle)
                {
                    CampaignVehicles.Build(state); // étape 106
                }
                else if (recipe.IsFighter)
                {
                    CampaignAirspace.AddFighter(state); // étape 138
                }
                else if (recipe.IsShipStage)
                {
                    CampaignPrometheus.Build(state, recipe.ShipStage, rules.Prometheus); // étape 164
                }
                else
                {
                    CampaignArmory.AddStock(state, recipe.ProductId, recipe.Quantity);
                }
                finished?.Produced.Add(recipe);
            }
        }
    }
}
