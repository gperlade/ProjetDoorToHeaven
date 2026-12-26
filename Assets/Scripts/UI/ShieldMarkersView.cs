using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Losange doré qui flotte et tourne au-dessus de chaque personnage dont le bouclier est actif (Goa'uld, étape 38 ; soldat protégé
    /// par le Bouclier des Anciens, étape 91).
    /// Le fonctionnement est dans UnitStatusMarkersView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShieldMarkersView : UnitStatusMarkersView
    {
        private void OnEnable() => UnitEnergyShield.Added += Track;

        private void OnDisable() => UnitEnergyShield.Added -= Track;

        protected override void CollectStatuses(List<IUnitStatus> results)
        {
            results.AddRange(FindObjectsByType<UnitEnergyShield>());
        }
    }
}
