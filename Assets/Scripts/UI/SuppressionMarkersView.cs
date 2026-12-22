using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Losange orange qui flotte et tourne au-dessus de chaque garde sous suppression (Tir de suppression du Jaffa).
    /// Le fonctionnement est dans UnitStatusMarkersView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SuppressionMarkersView : UnitStatusMarkersView
    {
        protected override void CollectStatuses(List<IUnitStatus> results)
        {
            results.AddRange(FindObjectsByType<UnitSuppression>());
        }
    }
}
