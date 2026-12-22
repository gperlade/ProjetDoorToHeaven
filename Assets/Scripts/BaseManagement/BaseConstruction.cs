using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>Réponse d'une vérification de construction (OK, ou la raison du refus).</summary>
    public enum ConstructionCheck
    {
        Ok = 0,
        OutsideBase,
        NotRock,
        NotExcavated,
        Busy,
        NotConnected,
        NotNextToCorridor,
        UniqueRoom,
        NotEnoughEnergy,
        NotEnoughMoney,
        Protected,
        MissingData
    }

    /// <summary>Prix et durées du creusement et des couloirs, part remboursée et durée d'une démolition (CampaignSettings).</summary>
    public readonly struct ConstructionPrices
    {
        public ConstructionPrices(long digCost, int digHours, long corridorCost, int corridorHours, int refundPercent, int demolishHours)
        {
            DigCost = digCost;
            DigHours = digHours;
            CorridorCost = corridorCost;
            CorridorHours = corridorHours;
            RefundPercent = refundPercent;
            DemolishHours = demolishHours;
        }

        public long DigCost { get; }
        public int DigHours { get; }
        public long CorridorCost { get; }
        public int CorridorHours { get; }
        public int RefundPercent { get; }
        public int DemolishHours { get; }
    }

    /// <summary>
    /// Règles de construction, sans Unity (testées automatiquement), validées le 2026-12-22 :
    /// - on creuse d'abord la roche, à côté d'un espace déjà creusé ;
    /// - un couloir se construit sur un emplacement creusé, à côté d'un couloir (ou de l'ascenseur, de l'escalier) ;
    /// - une salle se construit sur des emplacements creusés, et doit toucher un couloir, ou une salle du même type
    ///   (construite ou en chantier) : deux casernes côte à côte communiquent directement ;
    /// - une salle qui consomme de l'énergie n'est acceptée que s'il en reste assez (chantiers compris) ;
    /// - la salle de la porte et le commandement sont uniques ; les autres salles peuvent être construites plusieurs fois ;
    /// - démolir une salle prend quelques heures ; à la fin, une partie de son prix est rendue et les emplacements restent creusés.
    /// Le budget n'est pas modifié ici : les fonctions Start rendent le prix, que la campagne retire.
    /// </summary>
    public static class BaseConstruction
    {
        public const int HoursPerDay = 24;

        // ------------------------------------------------------------------
        // Vérifications
        // ------------------------------------------------------------------

        public static ConstructionCheck CheckDig(BaseFacility facility, int floor, int column, int row, long budget, ConstructionPrices prices)
        {
            if (!IsInsideBase(facility, floor, column, row))
            {
                return ConstructionCheck.OutsideBase;
            }
            if (BaseLayout.GetSlotKind(facility, floor, column, row) != BaseSlotKind.Rock)
            {
                return ConstructionCheck.NotRock;
            }
            if (facility.FindProjectAt(floor, column, row) != null)
            {
                return ConstructionCheck.Busy;
            }
            if (!HasNeighbor(facility, floor, column, row, kind => kind != BaseSlotKind.Rock))
            {
                return ConstructionCheck.NotConnected;
            }
            return budget >= prices.DigCost ? ConstructionCheck.Ok : ConstructionCheck.NotEnoughMoney;
        }

        public static ConstructionCheck CheckCorridor(BaseFacility facility, int floor, int column, int row, long budget, ConstructionPrices prices)
        {
            if (!IsInsideBase(facility, floor, column, row))
            {
                return ConstructionCheck.OutsideBase;
            }
            if (BaseLayout.GetSlotKind(facility, floor, column, row) != BaseSlotKind.Excavated)
            {
                return ConstructionCheck.NotExcavated;
            }
            if (facility.FindProjectAt(floor, column, row) != null)
            {
                return ConstructionCheck.Busy;
            }
            if (!HasNeighbor(facility, floor, column, row, BaseLayout.IsCirculation))
            {
                return ConstructionCheck.NotNextToCorridor;
            }
            return budget >= prices.CorridorCost ? ConstructionCheck.Ok : ConstructionCheck.NotEnoughMoney;
        }

        public static ConstructionCheck CheckRoom(BaseFacility facility, RoomData data, int floor, int column, int row, long budget,
            Func<RoomType, RoomData> roomData)
        {
            if (data == null || facility == null)
            {
                return ConstructionCheck.MissingData;
            }
            if (data.IsUnique && CountRooms(facility, data.Type) > 0)
            {
                return ConstructionCheck.UniqueRoom;
            }

            Vector2Int size = data.Size;
            bool nextToCorridor = false;
            for (int dx = 0; dx < size.x; dx++)
            {
                for (int dz = 0; dz < size.y; dz++)
                {
                    int x = column + dx;
                    int z = row + dz;
                    if (!IsInsideBase(facility, floor, x, z))
                    {
                        return ConstructionCheck.OutsideBase;
                    }
                    if (BaseLayout.GetSlotKind(facility, floor, x, z) != BaseSlotKind.Excavated)
                    {
                        return ConstructionCheck.NotExcavated;
                    }
                    if (facility.FindProjectAt(floor, x, z) != null)
                    {
                        return ConstructionCheck.Busy;
                    }
                    nextToCorridor |= HasNeighbor(facility, floor, x, z, BaseLayout.IsCirculation)
                        || TouchesSameRoomType(facility, data.Type, floor, x, z);
                }
            }
            if (!nextToCorridor)
            {
                return ConstructionCheck.NotNextToCorridor;
            }

            if (data.Energy < 0)
            {
                GetPlannedEnergy(facility, roomData, out int produced, out int consumed);
                if (consumed - data.Energy > produced)
                {
                    return ConstructionCheck.NotEnoughEnergy;
                }
            }
            return budget >= data.BuildCost ? ConstructionCheck.Ok : ConstructionCheck.NotEnoughMoney;
        }

        /// <summary>
        /// Démolition (validé le 2026-12-22 : 6 heures) : on ne peut démolir ni une salle unique, ni une salle déjà en démolition.
        /// </summary>
        public static ConstructionCheck CheckDemolish(BaseFacility facility, BaseRoomRecord room, RoomData data)
        {
            if (facility == null || room == null || data == null)
            {
                return ConstructionCheck.MissingData;
            }
            if (data.IsUnique)
            {
                return ConstructionCheck.Protected;
            }
            return facility.FindProjectAt(room.floor, room.x, room.z) != null ? ConstructionCheck.Busy : ConstructionCheck.Ok;
        }

        // ------------------------------------------------------------------
        // Lancement des chantiers (à appeler après une vérification OK) : rend le prix à payer
        // ------------------------------------------------------------------

        public static long StartDig(BaseFacility facility, int floor, int column, int row, ConstructionPrices prices)
        {
            AddProject(facility, ProjectKind.Dig, default, floor, column, row, prices.DigHours);
            return prices.DigCost;
        }

        public static long StartCorridor(BaseFacility facility, int floor, int column, int row, ConstructionPrices prices)
        {
            AddProject(facility, ProjectKind.Corridor, default, floor, column, row, prices.CorridorHours);
            return prices.CorridorCost;
        }

        public static long StartRoom(BaseFacility facility, RoomData data, int floor, int column, int row)
        {
            AddProject(facility, ProjectKind.Room, data.Type, floor, column, row, data.BuildDays * HoursPerDay);
            return data.BuildCost;
        }

        /// <summary>
        /// Lance la démolition : la salle reste en place (et compte encore) pendant le chantier ; à la fin, elle disparaît,
        /// ses emplacements redeviennent creusés et le remboursement est versé (rendu par Progress).
        /// </summary>
        public static void StartDemolish(BaseFacility facility, BaseRoomRecord room, RoomData data, ConstructionPrices prices)
        {
            BaseProject project = AddProject(facility, ProjectKind.Demolish, room.type, room.floor, room.x, room.z, prices.DemolishHours);
            project.refund = GetRefund(data, prices);
        }

        public static long GetRefund(RoomData data, ConstructionPrices prices)
        {
            return data != null ? data.BuildCost * Mathf.Clamp(prices.RefundPercent, 0, 100) / 100 : 0;
        }

        // ------------------------------------------------------------------
        // Avancement
        // ------------------------------------------------------------------

        /// <summary>
        /// Fait avancer tous les chantiers. Les chantiers terminés sont appliqués à la base et ajoutés à completed.
        /// Rend la somme à ajouter au budget (remboursement des démolitions terminées).
        /// </summary>
        public static long Progress(BaseFacility facility, int hours, List<BaseProject> completed)
        {
            long refunds = 0;
            if (facility == null || hours <= 0)
            {
                return refunds;
            }
            for (int i = facility.projects.Count - 1; i >= 0; i--)
            {
                BaseProject project = facility.projects[i];
                project.hoursRemaining -= hours;
                if (project.hoursRemaining > 0)
                {
                    continue;
                }
                project.hoursRemaining = 0;
                facility.projects.RemoveAt(i);
                refunds += Complete(facility, project);
                completed?.Add(project);
            }
            return refunds;
        }

        /// <summary>Applique un chantier terminé. Rend le remboursement (démolition), sinon 0.</summary>
        private static long Complete(BaseFacility facility, BaseProject project)
        {
            switch (project.kind)
            {
                case ProjectKind.Demolish:
                    BaseRoomRecord room = BaseLayout.FindRoomAt(facility.rooms, project.floor, project.x, project.z);
                    if (room == null || !facility.rooms.Remove(room))
                    {
                        return 0;
                    }
                    Vector2Int size = room.Size;
                    for (int dx = 0; dx < size.x; dx++)
                    {
                        for (int dz = 0; dz < size.y; dz++)
                        {
                            facility.excavated.Add(new BaseSlotRecord(room.floor, room.x + dx, room.z + dz));
                        }
                    }
                    return project.refund;
                case ProjectKind.Dig:
                    facility.excavated.Add(new BaseSlotRecord(project.floor, project.x, project.z));
                    break;
                case ProjectKind.Corridor:
                    RemoveExcavated(facility, project);
                    facility.corridors.Add(new BaseSlotRecord(project.floor, project.x, project.z));
                    break;
                case ProjectKind.Room:
                    RemoveExcavated(facility, project);
                    facility.rooms.Add(new BaseRoomRecord(project.roomType, project.floor, project.x, project.z));
                    break;
            }
            return 0;
        }

        // ------------------------------------------------------------------
        // Totaux et textes
        // ------------------------------------------------------------------

        /// <summary>Énergie produite et consommée, en comptant aussi les salles en chantier (elles sont déjà réservées).</summary>
        public static void GetPlannedEnergy(BaseFacility facility, Func<RoomType, RoomData> roomData, out int produced, out int consumed)
        {
            BaseRules.GetEnergy(facility.rooms, roomData, out produced, out consumed);
            foreach (BaseProject project in facility.projects)
            {
                RoomData data = project.kind == ProjectKind.Room && roomData != null ? roomData(project.roomType) : null;
                if (data != null && data.Energy < 0)
                {
                    consumed -= data.Energy;
                }
            }
        }

        /// <summary>Raison d'un refus, affichée sous l'aperçu.</summary>
        public static string FormatCheck(ConstructionCheck check)
        {
            switch (check)
            {
                case ConstructionCheck.Ok: return string.Empty;
                case ConstructionCheck.OutsideBase: return "Hors de la base";
                case ConstructionCheck.NotRock: return "Déjà creusé";
                case ConstructionCheck.NotExcavated: return "Emplacement à creuser d'abord";
                case ConstructionCheck.Busy: return "Chantier en cours";
                case ConstructionCheck.NotConnected: return "Trop loin des zones creusées";
                case ConstructionCheck.NotNextToCorridor: return "Doit toucher un couloir ou une salle du même type";
                case ConstructionCheck.UniqueRoom: return "Salle unique : déjà construite";
                case ConstructionCheck.NotEnoughEnergy: return "Énergie insuffisante : construisez un générateur";
                case ConstructionCheck.NotEnoughMoney: return "Budget insuffisant";
                case ConstructionCheck.Protected: return "Cette salle ne peut pas être démolie";
                default: return "Impossible";
            }
        }

        /// <summary>Durée affichée : « 2 j », « 1 j 5 h », « 5 h ».</summary>
        public static string FormatDuration(int hours)
        {
            hours = Mathf.Max(0, hours);
            int days = hours / HoursPerDay;
            int rest = hours % HoursPerDay;
            if (days == 0)
            {
                return rest + " h";
            }
            return rest == 0 ? days + " j" : $"{days} j {rest} h";
        }

        private static int CountRooms(BaseFacility facility, RoomType type)
        {
            int count = 0;
            foreach (BaseRoomRecord room in facility.rooms)
            {
                if (room != null && room.type == type)
                {
                    count++;
                }
            }
            foreach (BaseProject project in facility.projects)
            {
                if (project != null && project.kind == ProjectKind.Room && project.roomType == type)
                {
                    count++;
                }
            }
            return count;
        }

        private static bool IsInsideBase(BaseFacility facility, int floor, int column, int row)
        {
            return facility != null && floor >= 0 && floor < facility.floorCount && BaseLayout.IsInside(column, row);
        }

        /// <summary>Vrai si un des 4 voisins (dans la grille, même étage) vérifie la condition.</summary>
        /// <summary>Vrai si un des 4 voisins appartient à une salle de ce type, construite ou en chantier (validé le 2026-12-22).</summary>
        private static bool TouchesSameRoomType(BaseFacility facility, RoomType type, int floor, int column, int row)
        {
            return IsSameRoomType(facility, type, floor, column + 1, row) || IsSameRoomType(facility, type, floor, column - 1, row)
                || IsSameRoomType(facility, type, floor, column, row + 1) || IsSameRoomType(facility, type, floor, column, row - 1);
        }

        private static bool IsSameRoomType(BaseFacility facility, RoomType type, int floor, int column, int row)
        {
            if (!BaseLayout.IsInside(column, row))
            {
                return false;
            }
            BaseRoomRecord room = BaseLayout.FindRoomAt(facility.rooms, floor, column, row);
            if (room != null)
            {
                return room.type == type;
            }
            BaseProject project = facility.FindProjectAt(floor, column, row);
            return project != null && project.kind == ProjectKind.Room && project.roomType == type;
        }

        private static bool HasNeighbor(BaseFacility facility, int floor, int column, int row, Func<BaseSlotKind, bool> condition)
        {
            return Matches(facility, floor, column + 1, row, condition) || Matches(facility, floor, column - 1, row, condition)
                || Matches(facility, floor, column, row + 1, condition) || Matches(facility, floor, column, row - 1, condition);
        }

        private static bool Matches(BaseFacility facility, int floor, int column, int row, Func<BaseSlotKind, bool> condition)
        {
            return BaseLayout.IsInside(column, row) && condition(BaseLayout.GetSlotKind(facility, floor, column, row));
        }

        private static BaseProject AddProject(BaseFacility facility, ProjectKind kind, RoomType type, int floor, int column, int row, int hours)
        {
            int total = Mathf.Max(1, hours);
            var project = new BaseProject
            {
                kind = kind,
                roomType = type,
                floor = floor,
                x = column,
                z = row,
                totalHours = total,
                hoursRemaining = total
            };
            facility.projects.Add(project);
            return project;
        }

        private static void RemoveExcavated(BaseFacility facility, BaseProject project)
        {
            Vector2Int size = project.Size;
            for (int dx = 0; dx < size.x; dx++)
            {
                for (int dz = 0; dz < size.y; dz++)
                {
                    BaseSlotRecord slot = BaseFacility.Find(facility.excavated, project.floor, project.x + dx, project.z + dz);
                    if (slot != null)
                    {
                        facility.excavated.Remove(slot);
                    }
                }
            }
        }
    }
}
