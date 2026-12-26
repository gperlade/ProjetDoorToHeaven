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
        Coordination,
        /// <summary>Spécialisation (étape 37) : tir visé avec bonus de précision (puissance) et de critique (valeur secondaire).</summary>
        AimedShot,
        /// <summary>Spécialisation : soigne d'un coup tous les blessés à portée, soi-même compris.</summary>
        FieldTriage,
        /// <summary>Spécialisation : un allié en vue à portée (ou soi-même) reçoit un bonus de défense.</summary>
        Shield,
        /// <summary>Spécialisation : le soldat se soigne (puissance) et gagne de la défense (valeur secondaire).</summary>
        Meditation,
        /// <summary>Spécialisation : les alliés à portée (soi-même compris) gagnent de la précision.</summary>
        Rally,
        /// <summary>Spécialisation : un ennemi en vue est analysé : les tirs contre lui ont un bonus pour toucher et pour le critique.</summary>
        Mark,
        /// <summary>Spécialisation : le soldat regagne des points d'action (sans dépasser son maximum).</summary>
        SecondWind,
        /// <summary>Goa'uld (étape 42) : dégâts (puissance) et malus pour toucher (valeur secondaire) à tous les adversaires proches et en vue.</summary>
        Shockwave,
        /// <summary>Pouvoir des Anciens (étape 91) : dégâts sûrs (puissance) à un ennemi en vue à portée, et il est assommé.</summary>
        AncientWave,
        /// <summary>Pouvoir des Anciens : bouclier d'énergie (puissance) sur soi ou sur un allié en vue à portée.</summary>
        AncientShield,
        /// <summary>Pouvoir des Anciens : soigne à distance (puissance), et relève un soldat à terre.</summary>
        AncientHealing,
        /// <summary>Prêtre goa'uld (étape 119) : un soldat humain en vue, à portée, joue pour l'ennemi pendant quelques tours (NishtaRules).</summary>
        Nishta
    }
}
