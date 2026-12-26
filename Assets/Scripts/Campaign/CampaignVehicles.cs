using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Où en est le M.A.L.P. armé de la base.</summary>
    public enum VehicleStatus
    {
        /// <summary>Pas encore construit, ou détruit.</summary>
        None = 0,

        /// <summary>Il part avec l'équipe.</summary>
        Ready = 1,

        /// <summary>Le joueur le laisse à la base.</summary>
        Garage = 2,

        /// <summary>L'équipe est complète : il prend la place d'un soldat.</summary>
        NoRoom = 3,

        /// <summary>L'atelier répare ses dégâts.</summary>
        Repairing = 4
    }

    /// <summary>Le M.A.L.P. armé, tel qu'il est sauvegardé.</summary>
    [Serializable]
    public sealed class VehicleState
    {
        public bool built;
        /// <summary>Le joueur préfère le laisser à la base.</summary>
        public bool stays;
        /// <summary>Heures de réparation restantes.</summary>
        public int repairHours;
    }

    /// <summary>Réglages du véhicule (CampaignSettings).</summary>
    public sealed class VehicleRules
    {
        /// <summary>Sa fiche (points de vie, arme, blindage) ; null : pas de véhicule dans ce projet.</summary>
        public SoldierClassData Data;
        /// <summary>Jours de réparation par point de vie perdu.</summary>
        public int RepairDaysPerPoint = 1;
        /// <summary>Trinium repris sur son épave si la zone est sécurisée.</summary>
        public int WreckTrinium = 4;

        public string Name => Data != null ? Data.DisplayName : "M.A.L.P.";
    }

    /// <summary>
    /// M.A.L.P. armé (étape 106), logique pure et testable : fabriqué à l'atelier, un seul à la fois. Il part en mission à la place d'un
    /// soldat (une place doit être libre), revient à réparer, et il est perdu s'il est détruit ou laissé sur place.
    /// </summary>
    public static class CampaignVehicles
    {
        private static readonly List<int> squad = new List<int>();

        /// <summary>État du véhicule, créé s'il manque (sauvegarde d'avant l'étape 106).</summary>
        public static VehicleState Ensure(CampaignState state) => state.vehicle ??= new VehicleState();

        /// <summary>Construit, ou commandé à l'atelier : on ne peut pas en commander un autre.</summary>
        public static bool IsOwnedOrOrdered(CampaignState state, TechnologyRules rules)
        {
            if (state == null)
            {
                return false;
            }
            if (Ensure(state).built)
            {
                return true;
            }
            foreach (ProductionOrder order in state.production ?? new List<ProductionOrder>())
            {
                WorkshopRecipe recipe = rules?.FindRecipe(order.recipeId);
                if (recipe != null && recipe.IsVehicle)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>L'atelier vient de le terminer : il est prêt à partir.</summary>
        public static void Build(CampaignState state) => state.vehicle = new VehicleState { built = true };

        public static VehicleStatus GetStatus(CampaignState state)
        {
            if (state == null || !Ensure(state).built)
            {
                return VehicleStatus.None;
            }
            if (state.vehicle.repairHours > 0)
            {
                return VehicleStatus.Repairing;
            }
            if (state.vehicle.stays)
            {
                return VehicleStatus.Garage;
            }
            CampaignArmory.GetSquad(state, squad);
            return state.squadSlots != null && squad.Count < state.squadSlots.Count ? VehicleStatus.Ready : VehicleStatus.NoRoom;
        }

        /// <summary>Emmener ou laisser à la base (sans effet pendant une réparation).</summary>
        public static bool Toggle(CampaignState state)
        {
            VehicleStatus status = GetStatus(state);
            if (status == VehicleStatus.None || status == VehicleStatus.Repairing)
            {
                return false;
            }
            state.vehicle.stays = !state.vehicle.stays;
            return true;
        }

        /// <summary>Décidé au départ : le véhicule accompagne l'équipe. Peut être rappelé avant le départ.</summary>
        public static void PreparePlan(CampaignState state, MissionPlan plan)
        {
            if (plan != null)
            {
                plan.vehicle = !plan.testMap && plan.type != MissionType.Ambush && GetStatus(state) == VehicleStatus.Ready;
            }
        }

        public static void Progress(CampaignState state, int hours)
        {
            if (state != null && hours > 0)
            {
                Ensure(state).repairHours = Math.Max(0, state.vehicle.repairHours - hours);
            }
        }

        /// <summary>Retour de mission : réparation, ou perte. À appeler après le temps passé en mission : les réparations commencent au retour.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, VehicleRules rules)
        {
            if (state == null || report == null || !report.vehicleSent || !Ensure(state).built)
            {
                return;
            }
            rules ??= new VehicleRules();
            if (report.vehicleLost)
            {
                state.vehicle = new VehicleState();
                int trinium = report.vehicleWreck ? rules.WreckTrinium : 0;
                state.trinium += trinium;
                report.vehicleNews = $"{rules.Name} : perdu." + (trinium > 0 ? $" Son épave rend {trinium} trinium." : string.Empty);
                return;
            }
            if (report.vehicleDamage > 0)
            {
                state.vehicle.repairHours = report.vehicleDamage * Math.Max(0, rules.RepairDaysPerPoint) * BaseConstruction.HoursPerDay;
                report.vehicleNews = state.vehicle.repairHours > 0
                    ? $"{rules.Name} : {CampaignMedical.FormatDuration(state.vehicle.repairHours)} de réparation à l'atelier."
                    : string.Empty;
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Texte du bouton de la préparation d'équipe.</summary>
        public static string FormatButton(CampaignState state)
        {
            switch (GetStatus(state))
            {
                case VehicleStatus.Ready: return "M.A.L.P. : EMMENÉ";
                case VehicleStatus.Garage: return "M.A.L.P. : À LA BASE";
                case VehicleStatus.NoRoom: return "M.A.L.P. : PAS DE PLACE";
                case VehicleStatus.Repairing: return "M.A.L.P. : RÉPARATION";
                default: return string.Empty;
            }
        }

        /// <summary>Ligne de la liste des chantiers pendant une réparation (vide sinon).</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return GetStatus(state) == VehicleStatus.Repairing
                ? $"M.A.L.P. armé : réparé dans {CampaignMedical.FormatDuration(state.vehicle.repairHours)}" : string.Empty;
        }

        /// <summary>Fiche de l'atelier : « 8 points de vie, blindage 2, Mitrailleuses jumelées (3 à 4 dégâts, portée 18) ».</summary>
        public static string FormatStats(SoldierClassData data)
        {
            if (data == null)
            {
                return string.Empty;
            }
            string armor = data.Armor != null ? $", blindage {data.Armor.ArmorPoints}" : string.Empty;
            string weapon = data.Weapon != null
                ? $", {data.Weapon.DisplayName} ({data.Weapon.MinDamage} à {data.Weapon.MaxDamage} dégâts, portée {data.Weapon.Range:0})" : string.Empty;
            return $"{data.MaxHealth} points de vie{armor}{weapon}";
        }
    }
}
