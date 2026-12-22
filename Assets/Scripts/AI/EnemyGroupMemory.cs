using System.Collections.Generic;
using DoorToHeaven.Grid;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Ce qu'un groupe de gardes sait des soldats (logique pure, testée) : la dernière case où chaque soldat a été vu
    /// par un membre du groupe. Un groupe alerté qui ne voit personne se dirige vers ces cases ; une case revue
    /// sans le soldat est oubliée.
    /// </summary>
    public sealed class EnemyGroupMemory
    {
        private readonly Dictionary<object, GridPosition> lastKnownCells = new Dictionary<object, GridPosition>();

        /// <summary>Nombre de soldats dont le groupe connaît une position.</summary>
        public int Count => lastKnownCells.Count;

        /// <summary>Le soldat vient d'être vu sur cette case.</summary>
        public void Remember(object soldier, GridPosition cell)
        {
            if (soldier != null)
            {
                lastKnownCells[soldier] = cell;
            }
        }

        /// <summary>Le groupe ne sait plus où est ce soldat (case revue vide, soldat éliminé).</summary>
        public void Forget(object soldier)
        {
            if (soldier != null)
            {
                lastKnownCells.Remove(soldier);
            }
        }

        public bool TryGetLastKnownCell(object soldier, out GridPosition cell)
        {
            if (soldier == null)
            {
                cell = default;
                return false;
            }
            return lastKnownCells.TryGetValue(soldier, out cell);
        }

        /// <summary>Remplit results (vidée d'abord) avec les dernières cases connues.</summary>
        public void CopyKnownCells(List<GridPosition> results)
        {
            results.Clear();
            foreach (GridPosition cell in lastKnownCells.Values)
            {
                results.Add(cell);
            }
        }
    }
}
