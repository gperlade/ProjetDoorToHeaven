namespace DoorToHeaven.Combat
{
    /// <summary>Pourquoi le mode visée est ouvert : le même choix de cible sert au tir et à certaines compétences.</summary>
    public enum AimPurpose
    {
        /// <summary>Tir normal (touche 1) : coûte 1 point d'action.</summary>
        Shot,

        /// <summary>Tir de l'Assaut éclair, après le déplacement : déjà payé par la compétence.</summary>
        AssaultShot,

        /// <summary>Tir de suppression du Jaffa : pas de jet ni de dégâts, la cible subit un malus pour toucher.</summary>
        Suppression,

        /// <summary>Tir ajusté (spécialisation, étape 37) : bonus de précision et de critique, payé par la compétence.</summary>
        AimedShot,

        /// <summary>Analyse tactique (spécialisation, étape 37) : pas de tir, la cible est analysée (bonus pour toucher contre elle).</summary>
        Mark,

        /// <summary>Onde de force (gène des Anciens, étape 91) : pas de tir, la cible est blessée et assommée à coup sûr.</summary>
        AncientWave
    }
}
