using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Losange doré qui flotte et tourne au-dessus de chaque personnage dont le bouclier personnel est actif (Goa'uld, étape 38).
    /// Le fonctionnement est dans UnitStatusMarkersView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShieldMarkersView : UnitStatusMarkersView
    {
        protected override void CollectStatuses(List<IUnitStatus> results)
        {
            results.AddRange(FindObjectsByType<UnitEnergyShield>());
        }
    }
}
