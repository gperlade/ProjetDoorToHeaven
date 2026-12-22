using System;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// État temporaire d'un soldat qui s'active puis se termine (vigilance, à l'abri…).
    /// Permet aux affichages (marqueurs au-dessus de la tête) de traiter tous ces états de la même façon.
    /// </summary>
    public interface IUnitStatus
    {
        bool IsActive { get; }

        /// <summary>Le soldat concerné (sa position sert à placer le marqueur).</summary>
        Transform transform { get; }

        /// <summary>Prévient que l'état a commencé ou s'est terminé.</summary>
        event Action<IUnitStatus> StatusChanged;
    }
}
