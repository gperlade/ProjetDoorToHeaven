namespace DoorToHeaven.Skills
{
    /// <summary>Effet d'une compétence active (GameDesign, « Classes et compétences »).</summary>
    public enum SkillKind
    {
        /// <summary>Soldat : se déplacer dans la zone bleue puis tirer, le tout pour le coût de la compétence.</summary>
        AssaultMove,

        /// <summary>Scientifique : rend des points de vie à un soldat voisin ou à lui-même.</summary>
        Heal,

        /// <summary>Jaffa : la cible a un malus pour toucher jusqu'à la fin de son prochain tour, sans dégâts.</summary>
        Suppression,

        /// <summary>Archéologue : un allié en vue, assez proche, regagne des points d'action.</summary>
        Coordination
    }
}
