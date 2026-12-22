using System;
using System.Collections.Generic;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>Un emplacement de la base (étage, colonne, rangée), tel qu'il est sauvegardé.</summary>
    [Serializable]
    public sealed class BaseSlotRecord
    {
        public int floor;
        public int x;
        public int z;

        public BaseSlotRecord() { }

        public BaseSlotRecord(int slotFloor, int column, int row)
        {
            floor = slotFloor;
            x = column;
            z = row;
        }

        public bool Is(int slotFloor, int column, int row)
        {
            return floor == slotFloor && x == column && z == row;
        }
    }

    /// <summary>Nature d'un chantier.</summary>
    public enum ProjectKind
    {
        /// <summary>Creusement d'un emplacement de roche.</summary>
        Dig = 0,
        /// <summary>Construction d'un couloir sur un emplacement creusé.</summary>
        Corridor = 1,
        /// <summary>Construction d'une salle sur des emplacements creusés.</summary>
        Room = 2,
        /// <summary>Démolition d'une salle : ses emplacements redeviennent creusés à la fin, et le remboursement est versé.</summary>
        Demolish = 3
    }

    /// <summary>Un chantier en cours : il se termine quand ses heures restantes tombent à 0.</summary>
    [Serializable]
    public sealed class BaseProject
    {
        public ProjectKind kind;
        public RoomType roomType;
        public int floor;
        public int x;
        public int z;
        public int totalHours;
        public int hoursRemaining;

        /// <summary>Démolition : somme rendue au budget quand le chantier se termine.</summary>
        public long refund;

        /// <summary>Taille couverte par le chantier (une salle, construite ou démolie, peut couvrir plusieurs emplacements).</summary>
        public UnityEngine.Vector2Int Size => kind == ProjectKind.Room || kind == ProjectKind.Demolish ? BaseLayout.GetRoomSize(roomType) : UnityEngine.Vector2Int.one;

        public bool Covers(int projectFloor, int column, int row)
        {
            UnityEngine.Vector2Int size = Size;
            return floor == projectFloor && column >= x && column < x + size.x && row >= z && row < z + size.y;
        }
    }

    /// <summary>
    /// Toute la base, telle qu'elle est sauvegardée : nombre d'étages, salles, emplacements creusés (vides),
    /// couloirs construits et chantiers en cours. Le couloir central, l'ascenseur et l'escalier sont fixes (BaseLayout).
    /// </summary>
    [Serializable]
    public sealed class BaseFacility
    {
        public int floorCount;
        public List<BaseRoomRecord> rooms = new List<BaseRoomRecord>();
        public List<BaseSlotRecord> excavated = new List<BaseSlotRecord>();
        public List<BaseSlotRecord> corridors = new List<BaseSlotRecord>();
        public List<BaseProject> projects = new List<BaseProject>();

        /// <summary>Remplace les listes absentes (anciennes sauvegardes) par des listes vides.</summary>
        public void EnsureLists()
        {
            rooms ??= new List<BaseRoomRecord>();
            excavated ??= new List<BaseSlotRecord>();
            corridors ??= new List<BaseSlotRecord>();
            projects ??= new List<BaseProject>();
        }

        public bool IsExcavated(int floor, int column, int row)
        {
            return Find(excavated, floor, column, row) != null;
        }

        public bool HasBuiltCorridor(int floor, int column, int row)
        {
            return Find(corridors, floor, column, row) != null;
        }

        /// <summary>Chantier qui couvre l'emplacement, ou null.</summary>
        public BaseProject FindProjectAt(int floor, int column, int row)
        {
            foreach (BaseProject project in projects)
            {
                if (project != null && project.Covers(floor, column, row))
                {
                    return project;
                }
            }
            return null;
        }

        internal static BaseSlotRecord Find(List<BaseSlotRecord> slots, int floor, int column, int row)
        {
            if (slots == null)
            {
                return null;
            }
            foreach (BaseSlotRecord slot in slots)
            {
                if (slot != null && slot.Is(floor, column, row))
                {
                    return slot;
                }
            }
            return null;
        }
    }
}
