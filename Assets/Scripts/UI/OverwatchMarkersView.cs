using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Losange lumineux qui flotte et tourne au-dessus de la tête de chaque soldat en vigilance
    /// (GameDesign, section « Vigilance », Présentation). Le fonctionnement est dans UnitStatusMarkersView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OverwatchMarkersView : UnitStatusMarkersView
    {
        protected override void CollectStatuses(List<IUnitStatus> results)
        {
            results.AddRange(FindObjectsByType<UnitOverwatch>());
        }
    }
}
