using System;
using System.Collections.Generic;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Vision
{
    /// <summary>
    /// Visibilité d'un garde pour le joueur (brouillard de guerre). Hors de vue, son modèle et sa barre de vie
    /// sont cachés ; il continue d'exister et d'agir normalement. Mis à jour par SquadVision.
    /// Un personnage sans ce composant (les soldats) est toujours visible.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitVisibility : MonoBehaviour
    {
        private readonly List<Renderer> renderers = new List<Renderer>();
        private Unit unit;

        /// <summary>Prévient que le garde vient d'apparaître ou de disparaître.</summary>
        public event Action<UnitVisibility> VisibilityChanged;

        /// <summary>Vrai si le joueur voit ce personnage en ce moment.</summary>
        public bool IsVisible { get; private set; } = true;

        public Unit Unit => unit != null ? unit : unit = GetComponent<Unit>();

        /// <summary>Vrai si le joueur voit ce personnage (toujours vrai sans composant UnitVisibility).</summary>
        public static bool IsVisibleToPlayer(Component unit)
        {
            if (unit == null)
            {
                return false;
            }
            return !unit.TryGetComponent(out UnitVisibility visibility) || visibility.IsVisible;
        }

        /// <summary>Montre ou cache le personnage (modèle, barre de vie et tout ce qui lui est attaché).</summary>
        public void SetVisible(bool visible)
        {
            if (visible == IsVisible)
            {
                return;
            }

            IsVisible = visible;
            Reapply();
            VisibilityChanged?.Invoke(this);
        }

        /// <summary>Montre ou cache de nouveau tous les éléments du personnage, y compris ceux ajoutés depuis le dernier changement.</summary>
        public void Reapply()
        {
            // Relu à chaque fois : la barre de vie ou d'autres éléments ont pu être ajoutés depuis.
            GetComponentsInChildren(true, renderers);
            for (int i = 0; i < renderers.Count; i++)
            {
                renderers[i].enabled = IsVisible;
            }
        }
    }
}
