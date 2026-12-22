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
        Suppression
    }
}
