using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Ouvrir une porte fermée sans la franchir (étape 50, comme dans XCOM) : touche 0, gratuit. Utile pour regarder dans une pièce avant
    /// d'y entrer, ou quand quelqu'un se tient juste derrière : sa case étant occupée, la porte ne peut pas s'ouvrir en passant.
    /// Proposée en dernier : les autres actions de la touche 0 passent d'abord.
    /// </summary>
    public sealed class DoorInteraction : IMissionInteraction
    {
        public string Label => "OUVRIR LA PORTE";
        public int Priority => 40;
        public int ActionCost => 0;

        public bool CanInteract(Unit unit)
        {
            return unit != null && InteractionRules.TryFindClosedDoor(unit.Grid, unit.GridPosition, out _);
        }

        public void Interact(Unit unit)
        {
            if (InteractionRules.TryFindClosedDoor(unit.Grid, unit.GridPosition, out IGridDoor door))
            {
                door.Open();
                Debug.Log($"[DoorInteraction] {unit.DisplayName} ouvre une porte.", unit);
            }
        }
    }
}
