namespace DoorToHeaven.Skills
{
    /// <summary>Effet d'une compétence passive (GameDesign, « Classes et compétences »).</summary>
    public enum PassiveKind
    {
        /// <summary>Soldat : malus de son tir de réaction en vigilance remplacé par la valeur (0 = aucun malus).</summary>
        Discipline,

        /// <summary>Scientifique : nombre de grenades au début de la mission.</summary>
        Gadgets,

        /// <summary>Jaffa : points de vie récupérés au début de chaque tour du joueur.</summary>
        Symbiote,

        /// <summary>Archéologue : ouverture de son cône de vigilance, en degrés.</summary>
        Observer
    }
}
