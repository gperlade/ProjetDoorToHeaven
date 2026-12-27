using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Pendant la pose d'une salle (étape 141) : un « + » vert sur chaque emplacement creusé où un bon voisinage rapporterait quelque chose, à cette
    /// salle ou à une voisine. Le détail est écrit sous la souris (BaseConstructionController).
    /// </summary>
    internal sealed class PlacementBonusMarks
    {
        private const float Height = 1.2f;
        private const float Scale = 2.6f; // un « + » se voit de loin
        private static readonly Color MarkColor = new Color(0.55f, 1f, 0.55f);

        private readonly List<BaseLabel> marks = new List<BaseLabel>();
        private readonly List<Vector2Int> slots = new List<Vector2Int>();
        private RoomData shownRoom;
        private int shownFloor = -1;

        /// <summary>Emplacements marqués à l'étage regardé.</summary>
        public IReadOnlyList<Vector2Int> Slots => slots;

        /// <summary>Marque les bons emplacements de cet étage ; celui que la souris survole (hovered) garde seulement son texte.</summary>
        public void Show(BaseView baseView, Transform parent, BaseFacility facility, RoomData room, int floor, Vector2Int? hovered, CampaignSettings settings)
        {
            if (shownRoom != room || shownFloor != floor)
            {
                Hide();
                shownRoom = room;
                shownFloor = floor;
                FindSlots(facility, room, floor, settings);
                for (int i = 0; i < slots.Count; i++)
                {
                    if (i >= marks.Count)
                    {
                        BaseLabel created = baseView.CreateLabel(parent, "BonusMark", Vector3.zero, "+", MarkColor);
                        if (created != null)
                        {
                            created.transform.localScale = Vector3.one * Scale;
                        }
                        marks.Add(created);
                    }
                    if (marks[i] != null)
                    {
                        var local = new Vector3((slots[i].x + 0.5f) * baseView.SlotSize, baseView.GetFloorHeight(floor) + Height, (slots[i].y + 0.5f) * baseView.SlotSize);
                        marks[i].transform.position = baseView.transform.TransformPoint(local);
                    }
                }
            }
            for (int i = 0; i < slots.Count; i++)
            {
                bool visible = hovered != slots[i];
                if (marks[i] != null && marks[i].gameObject.activeSelf != visible)
                {
                    marks[i].gameObject.SetActive(visible);
                }
            }
        }

        public void Hide()
        {
            shownRoom = null;
            shownFloor = -1;
            slots.Clear();
            foreach (BaseLabel mark in marks)
            {
                mark?.gameObject.SetActive(false);
            }
        }

        private void FindSlots(BaseFacility facility, RoomData room, int floor, CampaignSettings settings)
        {
            for (int column = 0; column < BaseLayout.Width; column++)
            {
                for (int row = 0; row < BaseLayout.Depth; row++)
                {
                    if (BaseLayout.GetSlotKind(facility, floor, column, row) == BaseSlotKind.Excavated && facility.FindProjectAt(floor, column, row) == null
                        && RoomNeighbors.FormatPlacement(facility, room.Type, floor, column, row, settings.StaffRules, settings.FindRoom).Length > 0)
                    {
                        slots.Add(new Vector2Int(column, row));
                    }
                }
            }
        }
    }
}
