using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Losange violet au-dessus de chaque personnage secoué (étape 66). Le fonctionnement est dans UnitStatusMarkersView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MoraleMarkersView : UnitStatusMarkersView
    {
        protected override void CollectStatuses(List<IUnitStatus> results)
        {
            results.AddRange(FindObjectsByType<UnitMorale>());
        }
    }
}
