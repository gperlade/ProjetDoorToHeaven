using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Salles voisines (étape 141, comme les bonus de voisinage de XCOM), logique pure et testable : une salle qui touche, par un côté et au
    /// même étage, la salle qui lui est utile travaille un peu mieux. Rien n'est jamais perdu : c'est seulement un avantage à bien ranger la base.
    /// Les valeurs sont dans StaffRules (NeighborPercent, NeighborEnergy).
    /// </summary>
    public static class RoomNeighbors
    {
        private static readonly List<BaseRoomRecord> DisabledBuffer = new List<BaseRoomRecord>();

        /// <summary>Salle utile à côté de celle-ci (faux : aucune).</summary>
        public static bool TryGetPartner(RoomType type, out RoomType partner)
        {
            switch (type)
            {
                case RoomType.Laboratory: partner = RoomType.Supercomputer; return true; // il calcule ses analyses
                case RoomType.Supercomputer: partner = RoomType.Generator; return true; // une alimentation sans coupure
                case RoomType.Generator: partner = RoomType.Generator; return true; // ils partagent leurs circuits
                case RoomType.Workshop: partner = RoomType.Armory; return true; // les pièces sont à portée de main
                case RoomType.TrainingCenter: partner = RoomType.Barracks; return true;
                case RoomType.Infirmary: partner = RoomType.Barracks; return true;
                case RoomType.SecurityPost: partner = RoomType.CommandCenter; return true; // le renseignement est à côté
                default: partner = type; return false;
            }
        }

        /// <summary>Vrai si les deux salles se touchent par un côté (pas seulement par un coin), au même étage.</summary>
        public static bool Touch(BaseRoomRecord first, BaseRoomRecord second)
        {
            if (first == null || second == null || first == second || first.floor != second.floor)
            {
                return false;
            }
            Vector2Int a = first.Size, b = second.Size;
            bool sideX = first.x + a.x == second.x || second.x + b.x == first.x;
            bool sideZ = first.z + a.y == second.z || second.z + b.y == first.z;
            bool sharedX = first.x < second.x + b.x && second.x < first.x + a.x;
            bool sharedZ = first.z < second.z + b.y && second.z < first.z + a.y;
            return (sideX && sharedZ) || (sideZ && sharedX);
        }

        /// <summary>Vrai si la salle touche la salle qui lui est utile. disabled (facultatif) : salles éteintes, qui n'aident personne.</summary>
        public static bool HasPartner(IReadOnlyList<BaseRoomRecord> rooms, BaseRoomRecord room, List<BaseRoomRecord> disabled = null)
        {
            if (rooms == null || room == null || !TryGetPartner(room.type, out RoomType partner))
            {
                return false;
            }
            foreach (BaseRoomRecord other in rooms)
            {
                if (other != null && other.type == partner && Touch(room, other) && (disabled == null || !disabled.Contains(other)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Salles de ce type qui fonctionnent à côté de leur salle utile, elle aussi en marche.</summary>
        public static int CountActive(CampaignState state, RoomType type, Func<RoomType, RoomData> findRoom)
        {
            if (state?.facility?.rooms == null || findRoom == null)
            {
                return 0;
            }
            BaseRules.GetDisabledRooms(state.facility.rooms, findRoom, DisabledBuffer);
            int count = 0;
            foreach (BaseRoomRecord room in state.facility.rooms)
            {
                count += room != null && room.type == type && !DisabledBuffer.Contains(room) && HasPartner(state.facility.rooms, room, DisabledBuffer) ? 1 : 0;
            }
            return count;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>« super-ordinateur » : la salle utile, sur la ligne courte de la fiche.</summary>
        private static string FormatName(RoomType type)
        {
            switch (type)
            {
                case RoomType.Barracks: return "caserne";
                case RoomType.Armory: return "armurerie";
                case RoomType.Generator: return "générateur";
                case RoomType.Supercomputer: return "super-ordinateur";
                default: return "commandement";
            }
        }

        /// <summary>« à côté d'un super-ordinateur » : la salle utile, dans une phrase.</summary>
        public static string FormatBeside(RoomType type)
        {
            switch (type)
            {
                case RoomType.Barracks: return "à côté d'une caserne";
                case RoomType.Armory: return "à côté d'une armurerie";
                case RoomType.Generator: return "à côté d'un générateur";
                case RoomType.Supercomputer: return "à côté d'un super-ordinateur";
                case RoomType.CommandCenter: return "à côté de la salle de commandement";
                default: return "à côté d'une autre salle";
            }
        }

        /// <summary>Ce que le bon voisinage apporte à cette salle : « +10 % de vitesse ».</summary>
        public static string FormatEffect(RoomType type, StaffRules rules)
        {
            switch (type)
            {
                case RoomType.Generator: return $"+{rules.NeighborEnergy} énergie";
                case RoomType.Infirmary: return $"+{rules.NeighborPercent} % de soins au lit";
                default: return $"+{rules.NeighborPercent} % de vitesse";
            }
        }

        private static bool IsUseful(RoomType type, StaffRules rules, out RoomType partner)
        {
            return TryGetPartner(type, out partner) && rules != null && (type == RoomType.Generator ? rules.NeighborEnergy : rules.NeighborPercent) > 0;
        }

        /// <summary>Conseil pendant la pose d'une salle : « Mieux à côté d'un super-ordinateur : +10 % de vitesse » (vide : aucune préférence).</summary>
        public static string FormatAdvice(RoomType type, StaffRules rules)
        {
            return IsUseful(type, rules, out RoomType partner) ? $"Mieux {FormatBeside(partner)} : {FormatEffect(type, rules)}" : string.Empty;
        }

        /// <summary>Ligne de la fiche d'une salle (vide : le voisinage ne lui apporte rien).</summary>
        public static string FormatRoomStatus(CampaignState state, BaseRoomRecord room, StaffRules rules, Func<RoomType, RoomData> findRoom)
        {
            if (state?.facility?.rooms == null || room == null || findRoom == null || !IsUseful(room.type, rules, out RoomType partner))
            {
                return string.Empty;
            }
            // Une seule ligne : la fiche d'une salle est étroite.
            string name = FormatName(partner) + (room.type == RoomType.Generator ? $" (+{rules.NeighborEnergy} énergie)" : $" (+{rules.NeighborPercent} %)");
            if (!HasPartner(state.facility.rooms, room))
            {
                return "Idéal à côté : " + name;
            }
            BaseRules.GetDisabledRooms(state.facility.rooms, findRoom, DisabledBuffer);
            return HasPartner(state.facility.rooms, room, DisabledBuffer) ? $"<color=#8FE08F>Salle voisine : {name}</color>"
                : "Salle voisine éteinte : " + name;
        }

        /// <summary>
        /// Ce que rapporterait une salle posée ici, pour elle et pour ses voisines (une ligne chacune, vide : rien). Les salles en chantier comptent.
        /// </summary>
        public static string FormatPlacement(BaseFacility facility, RoomType type, int floor, int column, int row, StaffRules rules,
            Func<RoomType, RoomData> findRoom)
        {
            if (facility?.rooms == null || rules == null)
            {
                return string.Empty;
            }
            // Une salle en démolition ne compte plus, une salle en chantier compte déjà.
            var rooms = facility.rooms.FindAll(room => room != null && facility.FindProjectAt(room.floor, room.x, room.z) == null);
            foreach (BaseProject project in facility.projects)
            {
                if (project.kind == ProjectKind.Room)
                {
                    rooms.Add(new BaseRoomRecord(project.roomType, project.floor, project.x, project.z));
                }
            }
            var placed = new BaseRoomRecord(type, floor, column, row);
            var lines = new List<string>();
            if (IsUseful(type, rules, out RoomType partner) && HasPartner(rooms, placed))
            {
                lines.Add($"{FormatEffect(type, rules)} {FormatBeside(partner)}");
            }
            foreach (BaseRoomRecord room in rooms)
            {
                // Une voisine déjà bien placée n'y gagne rien de plus.
                if (IsUseful(room.type, rules, out RoomType wanted) && wanted == type && Touch(room, placed) && !HasPartner(rooms, room))
                {
                    RoomData data = findRoom?.Invoke(room.type);
                    lines.Add($"{(data != null ? data.DisplayName : "Voisine")} : {FormatEffect(room.type, rules)}");
                }
            }
            return string.Join("\n", lines);
        }
    }
}
