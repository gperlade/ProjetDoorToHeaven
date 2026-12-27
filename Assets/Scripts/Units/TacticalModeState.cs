using System;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>Ce que les clics du joueur commandent en ce moment.</summary>
    public enum TacticalMode
    {
        /// <summary>Mode normal : zone de déplacement, clic droit pour se déplacer, Entrée pour finir le tour.</summary>
        Move,

        /// <summary>Mode visée : choix d'une cible, Entrée pour tirer, Échap ou clic droit pour annuler.</summary>
        Aim,

        /// <summary>Choix de la vigilance : le cône suit la souris, clic gauche pour valider, Échap ou clic droit pour abandonner.</summary>
        Overwatch,

        /// <summary>Visée de la grenade : la zone d'explosion suit la souris, clic gauche pour lancer, Échap ou clic droit pour annuler.</summary>
        Grenade,

        /// <summary>Assaut éclair : zone bleue seulement, clic droit pour se déplacer (puis tir), Échap pour annuler.</summary>
        AssaultMove,

        /// <summary>Choix d'un allié pour une compétence (Soins, Coordination) : clic gauche sur un allié entouré en vert.</summary>
        SkillTarget,

        /// <summary>Appui aérien d'un F-302 (étape 140) : la bande suit la souris, clic gauche pour la désigner, Échap ou clic droit pour annuler.</summary>
        AirSupport
    }

    /// <summary>
    /// Mode tactique en cours, placé sur "Squad". Les scripts qui réagissent aux touches le consultent
    /// au lieu de se connaître entre eux : le déplacement n'agit qu'en mode Move, la visée qu'en mode Aim.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TacticalModeState : MonoBehaviour
    {
        private int lastChangeFrame = -1;

        /// <summary>Prévient que le mode a changé.</summary>
        public event Action<TacticalMode> ModeChanged;

        public TacticalMode Current { get; private set; } = TacticalMode.Move;

        /// <summary>Mode d'avant le dernier changement.</summary>
        public TacticalMode Previous { get; private set; } = TacticalMode.Move;

        /// <summary>
        /// Vrai si le mode a changé pendant l'image en cours. Une même touche (Entrée, clic droit) peut servir
        /// dans les deux modes : un script qui la lit après le changement doit l'ignorer pour ne pas agir deux fois.
        /// </summary>
        public bool ChangedThisFrame => lastChangeFrame == Time.frameCount;

        public void SetMode(TacticalMode mode)
        {
            if (mode == Current)
            {
                return;
            }

            Previous = Current;
            Current = mode;
            lastChangeFrame = Time.frameCount;
            ModeChanged?.Invoke(mode);
        }
    }
}
