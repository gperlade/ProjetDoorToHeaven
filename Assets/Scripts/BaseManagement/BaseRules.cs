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
                    produced += data.Energy + (room.type == RoomType.Generator ? room.extraEnergy : 0);
                }
                else
                {
                    consumed -= data.Energy;
                }
            }
        }

        /// <summary>
        /// Ordre d'arrêt des salles quand l'énergie manque (validé le 2026-12-22) : centre d'entraînement, atelier et laboratoire (étapes 46 et 47),
        /// infirmerie, armurerie, caserne, super-ordinateur (étape 35), salle de commandement, et enfin salle de la porte.
        /// Le générateur ne s'arrête jamais. Un type de salle absent de cette liste (salles à venir) s'arrête en premier.
        /// </summary>
        public static readonly RoomType[] ShutdownOrder =
        {
            RoomType.TrainingCenter, RoomType.Workshop, RoomType.Laboratory, RoomType.SecurityPost, RoomType.Infirmary, RoomType.Armory, RoomType.Barracks, RoomType.Supercomputer,
            RoomType.CommandCenter, RoomType.GateRoom
        };

        /// <summary>
        /// Salles désactivées faute d'énergie : tant que la consommation dépasse la production, on arrête la salle suivante
        /// dans l'ordre d'arrêt (ShutdownOrder ; pour un même type, la dernière construite d'abord). Une salle arrêtée ne consomme plus.
        /// La liste result est vidée puis remplie (aucune allocation dans les appels répétés).
        /// </summary>
        public static void GetDisabledRooms(IReadOnlyList<BaseRoomRecord> rooms, Func<RoomType, RoomData> roomData, List<BaseRoomRecord> result)
        {
            result.Clear();
            GetEnergy(rooms, roomData, out int produced, out int consumed);
            if (consumed <= produced)
            {
                return;
            }

            // D'abord les types inconnus de la liste (rang -1), puis l'ordre validé.
            for (int rank = -1; rank < ShutdownOrder.Length && consumed > produced; rank++)
            {
                for (int i = rooms.Count - 1; i >= 0 && consumed > produced; i--)
                {
                    BaseRoomRecord room = rooms[i];
                    RoomData data = room != null ? roomData(room.type) : null;
                    if (data == null || data.Energy >= 0 || GetShutdownRank(room.type) != rank)
                    {
                        continue;
                    }
                    result.Add(room);
                    consumed += data.Energy; // l'énergie est négative pour une salle qui consomme
                }
            }
        }

        /// <summary>Rang dans l'ordre d'arrêt (−1 : type absent de la liste, arrêté en premier).</summary>
        private static int GetShutdownRank(RoomType type)
        {
            return Array.IndexOf(ShutdownOrder, type);
        }

        /// <summary>Capacité des salles d'un type qui fonctionnent (les salles désactivées ne comptent pas).</summary>
        public static int GetActiveCapacity(IReadOnlyList<BaseRoomRecord> rooms, RoomType type, Func<RoomType, RoomData> roomData,
            ICollection<BaseRoomRecord> disabled)
        {
            int total = 0;
            if (rooms == null || roomData == null)
            {
                return total;
            }
            foreach (BaseRoomRecord room in rooms)
            {
                if (room != null && room.type == type && (disabled == null || !disabled.Contains(room)))
                {
                    RoomData data = roomData(type);
                    total += data != null ? data.Capacity : 0;
                }
            }
            return total;
        }

        /// <summary>Vrai si au moins une salle de ce type fonctionne (ex. la salle de la porte, pour partir en mission).</summary>
        public static bool HasActiveRoom(IReadOnlyList<BaseRoomRecord> rooms, RoomType type, ICollection<BaseRoomRecord> disabled)
        {
            if (rooms == null)
            {
                return false;
            }
            foreach (BaseRoomRecord room in rooms)
            {
                if (room != null && room.type == type && (disabled == null || !disabled.Contains(room)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Nombre de salles de ce type qui fonctionnent.</summary>
        public static int CountActiveRooms(IReadOnlyList<BaseRoomRecord> rooms, RoomType type, ICollection<BaseRoomRecord> disabled)
        {
            int count = 0;
            if (rooms == null)
            {
                return count;
            }
            foreach (BaseRoomRecord room in rooms)
            {
                count += room != null && room.type == type && (disabled == null || !disabled.Contains(room)) ? 1 : 0;
            }
            return count;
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

        /// <summary>Plus de lettres que ça sur une salle d'une seule case : le nom déborderait sur les salles voisines.</summary>
        public const int MaxSingleSlotLabelLength = 12;

        /// <summary>
        /// Nom affiché au-dessus d'une salle, en majuscules. Sur une salle d'une seule case, un nom trop long passe à la ligne
        /// après le trait d'union (« SUPER-\nORDINATEUR ») pour ne pas déborder sur les salles voisines.
        /// </summary>
        public static string FormatRoomLabel(string displayName, int widthInSlots)
        {
            string label = (displayName ?? string.Empty).ToUpperInvariant();
            int hyphen = label.IndexOf('-');
            if (widthInSlots <= 1 && label.Length > MaxSingleSlotLabelLength && hyphen > 0 && hyphen < label.Length - 1)
            {
                return label.Substring(0, hyphen + 1) + "\n" + label.Substring(hyphen + 1);
            }
            return label;
        }

        /// <summary>« Énergie : 11 / 12 » (consommée / produite).</summary>
        public static string FormatEnergy(int produced, int consumed)
        {
            return $"Énergie : {consumed} / {produced}";
        }

        /// <summary>« (2 salles désactivées) », en rouge, ajouté à la ligne d'énergie quand elle manque.</summary>
        public static string FormatShortage(int disabledCount)
        {
            string rooms = disabledCount > 1 ? $"{disabledCount} salles désactivées" : "1 salle désactivée";
            return $"<color=#FF7F6E>({rooms})</color>";
        }

        /// <summary>« Lits : 6 / 8 » (soldats / lits de la caserne).</summary>
        public static string FormatBeds(int soldiers, int beds)
        {
            return $"Lits : {soldiers} / {beds}";
        }

        /// <summary>Fiche d'une salle : rôle, taille, étage, capacité, énergie, entretien mensuel.</summary>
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
                builder.Append($"\nÉnergie produite : {data.Energy + room.extraEnergy}");
            }
            else if (data.Energy < 0)
            {
                builder.Append($"\nÉnergie consommée : {-data.Energy}");
            }
            if (data.Upkeep > 0)
            {
                builder.Append($"\nEntretien : {Campaign.CampaignRules.FormatBudget(data.Upkeep)} par mois");
            }
            return builder.ToString();
        }
    }
}
