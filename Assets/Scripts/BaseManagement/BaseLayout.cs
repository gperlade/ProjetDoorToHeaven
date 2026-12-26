using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>Ce qui occupe un emplacement de la base.</summary>
    public enum BaseSlotKind
    {
        /// <summary>Roche non creusée.</summary>
        Rock = 0,
        Corridor = 1,
        Elevator = 2,
        Stairs = 3,
        Room = 4,
        /// <summary>Emplacement creusé, encore vide : on peut y construire un couloir ou une salle.</summary>
        Excavated = 5
    }

    /// <summary>Une salle construite, telle qu'elle est sauvegardée : type, étage (0 = le plus haut) et coin (colonne, rangée).</summary>
    [Serializable]
    public sealed class BaseRoomRecord
    {
        public RoomType type;
        public int floor;
        public int x;
        public int z;

        /// <summary>Énergie en plus d'un générateur amélioré (étape 47, tenue à jour par CampaignResearch.RefreshGenerators).</summary>
        public int extraEnergy;

        /// <summary>Un spécialiste civil y travaille (étape 108, CampaignStaff).</summary>
        public bool specialist;

        public BaseRoomRecord() { }

        public BaseRoomRecord(RoomType roomType, int roomFloor, int column, int row)
        {
            type = roomType;
            floor = roomFloor;
            x = column;
            z = row;
        }

        public Vector2Int Size => BaseLayout.GetRoomSize(type);

        public bool Covers(int roomFloor, int column, int row)
        {
            Vector2Int size = Size;
            return floor == roomFloor && column >= x && column < x + size.x && row >= z && row < z + size.y;
        }
    }

    /// <summary>
    /// Plan de la base, sans Unity (testé automatiquement). Chaque étage est une grille de 8 × 5 emplacements :
    /// la rangée du milieu est un couloir, avec l'ascenseur et l'escalier qui relient les étages ;
    /// les salles occupent les 2 rangées de chaque côté. Les emplacements libres sont de la roche à creuser.
    /// </summary>
    public static class BaseLayout
    {
        public const int Width = 8;
        public const int Depth = 5;
        public const int StartingFloorCount = 3;
        public const int CorridorRow = 2;
        public const int ElevatorColumn = 3;
        public const int StairsColumn = 4;

        /// <summary>Super-ordinateur de départ (étape 35, validé le 2026-12-23) : étage 2, à côté du générateur.</summary>
        public const int StartingSupercomputerFloor = 1;
        public const int StartingSupercomputerColumn = 6;
        public const int StartingSupercomputerRow = 3;

        /// <summary>Taille d'une salle en emplacements (colonnes × rangées) : porte 2 × 2, commandement 2 × 1, autres 1 × 1.</summary>
        public static Vector2Int GetRoomSize(RoomType type)
        {
            switch (type)
            {
                case RoomType.GateRoom: return new Vector2Int(2, 2);
                case RoomType.CommandCenter: return new Vector2Int(2, 1);
                default: return Vector2Int.one;
            }
        }

        public static bool IsInside(int column, int row)
        {
            return column >= 0 && column < Width && row >= 0 && row < Depth;
        }

        /// <summary>Emplacements réservés à la circulation : couloir, ascenseur, escalier (identiques à chaque étage).</summary>
        public static BaseSlotKind GetFixedKind(int column, int row)
        {
            if (row != CorridorRow)
            {
                return BaseSlotKind.Rock;
            }
            return column == ElevatorColumn ? BaseSlotKind.Elevator : column == StairsColumn ? BaseSlotKind.Stairs : BaseSlotKind.Corridor;
        }

        /// <summary>Ce qui occupe l'emplacement dans la base complète : circulation (fixe ou construite), salle, creusé ou roche.</summary>
        public static BaseSlotKind GetSlotKind(BaseFacility facility, int floor, int column, int row)
        {
            BaseSlotKind fixedKind = GetFixedKind(column, row);
            if (fixedKind != BaseSlotKind.Rock || facility == null)
            {
                return fixedKind;
            }
            if (FindRoomAt(facility.rooms, floor, column, row) != null)
            {
                return BaseSlotKind.Room;
            }
            if (facility.HasBuiltCorridor(floor, column, row))
            {
                return BaseSlotKind.Corridor;
            }
            return facility.IsExcavated(floor, column, row) ? BaseSlotKind.Excavated : BaseSlotKind.Rock;
        }

        /// <summary>Vrai pour un emplacement de circulation : couloir (fixe ou construit), ascenseur ou escalier.</summary>
        public static bool IsCirculation(BaseSlotKind kind)
        {
            return kind == BaseSlotKind.Corridor || kind == BaseSlotKind.Elevator || kind == BaseSlotKind.Stairs;
        }

        /// <summary>Salles qu'on ne peut avoir qu'une fois (validé le 2026-12-22) : la salle de la porte et la salle de commandement.</summary>
        public static bool IsUnique(RoomType type)
        {
            return type == RoomType.GateRoom || type == RoomType.CommandCenter;
        }

        /// <summary>Ce qui occupe l'emplacement : circulation, salle ou roche.</summary>
        public static BaseSlotKind GetSlotKind(IReadOnlyList<BaseRoomRecord> rooms, int floor, int column, int row)
        {
            BaseSlotKind fixedKind = GetFixedKind(column, row);
            if (fixedKind != BaseSlotKind.Rock)
            {
                return fixedKind;
            }
            return FindRoomAt(rooms, floor, column, row) != null ? BaseSlotKind.Room : BaseSlotKind.Rock;
        }

        /// <summary>Salle qui couvre l'emplacement (une grande salle couvre plusieurs emplacements), ou null.</summary>
        public static BaseRoomRecord FindRoomAt(IReadOnlyList<BaseRoomRecord> rooms, int floor, int column, int row)
        {
            if (rooms == null)
            {
                return null;
            }
            foreach (BaseRoomRecord room in rooms)
            {
                if (room != null && room.Covers(floor, column, row))
                {
                    return room;
                }
            }
            return null;
        }

        /// <summary>
        /// Vrai si une salle de ce type peut occuper ces emplacements : dans la grille, hors du couloir,
        /// sans chevaucher une autre salle. (Le coût et l'accès viendront avec la construction.)
        /// </summary>
        public static bool CanPlace(IReadOnlyList<BaseRoomRecord> rooms, RoomType type, int floor, int floorCount, int column, int row)
        {
            if (floor < 0 || floor >= floorCount)
            {
                return false;
            }

            Vector2Int size = GetRoomSize(type);
            for (int dx = 0; dx < size.x; dx++)
            {
                for (int dz = 0; dz < size.y; dz++)
                {
                    int x = column + dx;
                    int z = row + dz;
                    if (!IsInside(x, z) || GetFixedKind(x, z) != BaseSlotKind.Rock || FindRoomAt(rooms, floor, x, z) != null)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// Salles de départ (validé le 2026-12-22, inspiré de la base de la série : la porte tout en bas) :
        /// étage 1 caserne, armurerie, infirmerie ; étage 2 générateur et super-ordinateur (étape 35) ; étage 3 salle de la porte
        /// et commandement à côté.
        /// </summary>
        public static List<BaseRoomRecord> CreateStartingRooms()
        {
            return new List<BaseRoomRecord>
            {
                new BaseRoomRecord(RoomType.Barracks, 0, 2, 1),
                new BaseRoomRecord(RoomType.Armory, 0, 5, 1),
                new BaseRoomRecord(RoomType.Infirmary, 0, 2, 3),
                new BaseRoomRecord(RoomType.Generator, 1, 5, 3),
                new BaseRoomRecord(RoomType.GateRoom, 2, 1, 3),
                new BaseRoomRecord(RoomType.CommandCenter, 2, 3, 3),
                new BaseRoomRecord(RoomType.Supercomputer, StartingSupercomputerFloor, StartingSupercomputerColumn, StartingSupercomputerRow)
            };
        }

        /// <summary>« Étage 1 » pour l'étage d'index 0 (le plus haut).</summary>
        public static string FormatFloor(int floor, int floorCount)
        {
            return $"ÉTAGE {floor + 1} / {floorCount}";
        }

        /// <summary>Étage voisin, sans sortir de la base (0 = le plus haut).</summary>
        public static int ClampFloor(int floor, int floorCount)
        {
            return Mathf.Clamp(floor, 0, Mathf.Max(0, floorCount - 1));
        }
    }
}
