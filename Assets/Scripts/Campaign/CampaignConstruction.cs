using System;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Construction dans la campagne, sans Unity (testée automatiquement) : vérifie avec BaseConstruction,
    /// lance le chantier et retire son prix du budget (une démolition, elle, rapporte son remboursement quand elle se termine).
    /// Les fonctions Try* ne changent rien et rendent la raison du refus si la vérification échoue.
    /// </summary>
    public static class CampaignConstruction
    {
        public static ConstructionCheck CheckDig(CampaignState state, ConstructionPrices prices, int floor, int column, int row)
        {
            return state != null ? BaseConstruction.CheckDig(state.facility, floor, column, row, state.budget, prices) : ConstructionCheck.MissingData;
        }

        public static ConstructionCheck CheckCorridor(CampaignState state, ConstructionPrices prices, int floor, int column, int row)
        {
            return state != null ? BaseConstruction.CheckCorridor(state.facility, floor, column, row, state.budget, prices) : ConstructionCheck.MissingData;
        }

        public static ConstructionCheck CheckRoom(CampaignState state, RoomData data, Func<RoomType, RoomData> roomData, int floor, int column, int row)
        {
            return state != null ? BaseConstruction.CheckRoom(state.facility, data, floor, column, row, state.budget, roomData) : ConstructionCheck.MissingData;
        }

        public static ConstructionCheck TryDig(CampaignState state, ConstructionPrices prices, int floor, int column, int row)
        {
            ConstructionCheck check = CheckDig(state, prices, floor, column, row);
            if (check == ConstructionCheck.Ok)
            {
                state.budget -= BaseConstruction.StartDig(state.facility, floor, column, row, prices);
            }
            return check;
        }

        public static ConstructionCheck TryCorridor(CampaignState state, ConstructionPrices prices, int floor, int column, int row)
        {
            ConstructionCheck check = CheckCorridor(state, prices, floor, column, row);
            if (check == ConstructionCheck.Ok)
            {
                state.budget -= BaseConstruction.StartCorridor(state.facility, floor, column, row, prices);
            }
            return check;
        }

        public static ConstructionCheck TryRoom(CampaignState state, RoomData data, Func<RoomType, RoomData> roomData, int floor, int column, int row)
        {
            ConstructionCheck check = CheckRoom(state, data, roomData, floor, column, row);
            if (check == ConstructionCheck.Ok)
            {
                state.budget -= BaseConstruction.StartRoom(state.facility, data, floor, column, row);
            }
            return check;
        }

        public static ConstructionCheck TryDemolish(CampaignState state, BaseRoomRecord room, RoomData data, ConstructionPrices prices)
        {
            if (state == null)
            {
                return ConstructionCheck.MissingData;
            }
            ConstructionCheck check = BaseConstruction.CheckDemolish(state.facility, room, data);
            if (check == ConstructionCheck.Ok)
            {
                // Rien à payer : le remboursement est versé à la fin de la démolition (CampaignRules.AdvanceHours).
                BaseConstruction.StartDemolish(state.facility, room, data, prices);
            }
            return check;
        }
    }
}
