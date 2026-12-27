using DoorToHeaven.Units;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Une chose avec laquelle le soldat sélectionné peut agir (touche 0, étape 40d) : artefact, prisonnier, générateur, DHD, porte.
    /// InteractController propose la première possible, de la plus petite priorité à la plus grande.
    /// </summary>
    public interface IMissionInteraction
    {
        /// <summary>Texte du bouton, en majuscules : « PRENDRE L'ARTEFACT ».</summary>
        string Label { get; }

        /// <summary>Ordre de proposition quand plusieurs actions sont possibles (petit d'abord).</summary>
        int Priority { get; }

        /// <summary>Coût en points d'action (0 : gratuit).</summary>
        int ActionCost => InteractionRules.ActionCost;

        /// <summary>Vrai si un véhicule peut aussi la faire (étape 106) : il n'a pas de mains.</summary>
        bool AllowsVehicle => false;

        /// <summary>Vrai si quelque chose l'empêche pour l'instant (étape 142) : proposée après les autres, bouton grisé, Label dit pourquoi.</summary>
        bool IsBlocked => false;

        /// <summary>Vrai si ce soldat est bien placé et si l'action a un sens (les points d'action sont vérifiés ailleurs).</summary>
        bool CanInteract(Unit unit);

        /// <summary>Fait l'action (le point d'action est déjà dépensé).</summary>
        void Interact(Unit unit);
    }
}
