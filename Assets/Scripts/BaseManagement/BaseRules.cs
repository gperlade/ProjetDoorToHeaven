using System;
using System.Collections.Generic;
using System.Text;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Totaux de la base (énergie, lits) et textes des fiches de salles, sans Unity (testés automatiquement).
    /// roomData retrouve la fiche d'un type de salle (CampaignSettings.FindRoom).
    /// </summary>
    public static class BaseRules
    {
        /// <summary>Énergie produite (générateurs) et consommée (autres salles).</summary>
        public static void GetEnergy(IReadOnlyList<BaseRoomRecord> rooms, Func<RoomType, RoomData> roomData, out int produced, out int consumed)
        {
            produced = 0;
            consumed = 0;
            if (rooms == null || roomData == null)
            {
                return;
            }
            foreach (BaseRoomRecord room in rooms)
            {
                RoomData data = room != null ? roomData(room.type) : null;
                if (data == null)
                {
                    continue;
                }
                if (data.Energy >= 0)
                {
                    produced += data.Energy;
                }
                else
                {
                    consumed -= data.Energy;
                }
            }
        }

        /// <summary>Capacité totale des salles d'un type (ex. lits de toutes les casernes).</summary>
        public static int GetCapacity(IReadOnlyList<BaseRoomRecord> rooms, RoomType type, Func<RoomType, RoomData> roomData)
        {
            int total = 0;
            if (rooms == null || roomData == null)
            {
                return total;
            }
            foreach (BaseRoomRecord room in rooms)
            {
                if (room != null && room.type == type)
                {
                    RoomData data = roomData(type);
                    total += data != null ? data.Capacity : 0;
                }
            }
            return total;
        }

        /// <summary>« Énergie : 11 / 12 » (consommée / produite).</summary>
        public static string FormatEnergy(int produced, int consumed)
        {
            return $"Énergie : {consumed} / {produced}";
        }

        /// <summary>« Lits : 6 / 8 » (soldats / lits de la caserne).</summary>
        public static string FormatBeds(int soldiers, int beds)
        {
            return $"Lits : {soldiers} / {beds}";
        }

        /// <summary>Fiche d'une salle : rôle, taille, étage, capacité, énergie.</summary>
        public static string FormatRoomDetails(RoomData data, BaseRoomRecord room)
        {
            if (data == null || room == null)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            builder.Append(data.Description);
            builder.Append($"\n\nTaille : {data.Size.x} × {data.Size.y}");
            builder.Append($"\nÉtage : {room.floor + 1}");
            if (data.Capacity > 0)
            {
                builder.Append($"\nCapacité : {data.Capacity} {data.CapacityLabel}");
            }
            if (data.Energy > 0)
            {
                builder.Append($"\nÉnergie produite : {data.Energy}");
            }
            else if (data.Energy < 0)
            {
                builder.Append($"\nÉnergie consommée : {-data.Energy}");
            }
            return builder.ToString();
        }
    }
}
