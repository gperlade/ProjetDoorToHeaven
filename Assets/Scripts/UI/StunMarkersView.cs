using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Losange bleu électrique qui flotte et tourne au-dessus de chaque personnage assommé par un zat'nik'tel (étape 38).
    /// Le fonctionnement est dans UnitStatusMarkersView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StunMarkersView : UnitStatusMarkersView
    {
        protected override void CollectStatuses(List<IUnitStatus> results)
        {
            results.AddRange(FindObjectsByType<UnitStun>());
        }
    }
}
