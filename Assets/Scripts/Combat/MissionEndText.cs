using DoorToHeaven.Maps;

namespace DoorToHeaven.Combat
{
    /// <summary>Titre et phrase de fin de mission (étape 40d), pour l'écran de fin et le rapport de la base.</summary>
    public static class MissionEndText
    {
        /// <summary>« VICTOIRE », « DÉFAITE », ou « REPLI » si l'escouade est rentrée sans avoir atteint l'objectif.</summary>
        public static string GetTitle(bool victory, MissionEndReason reason)
        {
            if (victory)
            {
                return "VICTOIRE";
            }
            return reason == MissionEndReason.Withdrawn ? "REPLI" : "DÉFAITE";
        }

        /// <summary>Phrase sans point final : « L'artefact a été rapporté par la porte ».</summary>
        public static string GetSentence(MissionType type, MissionEndReason reason)
        {
            switch (reason)
            {
                case MissionEndReason.SquadLost:
                    return type == MissionType.BaseDefense ? "Les défenseurs de la base sont tombés"
                        : type == MissionType.Ambush ? "L'équipe n'est pas rentrée"
                        : type == MissionType.Recapture ? "L'assaut a échoué : personne n'est revenu" : "Toute l'escouade a été éliminée";
                case MissionEndReason.Withdrawn:
                    return type == MissionType.Recapture ? "L'équipe s'est repliée sur le Site Alpha" : "L'escouade s'est repliée par la porte";
                case MissionEndReason.ObjectiveFailed:
                    return type == MissionType.Rescue ? "Le prisonnier n'a pas pu être sauvé"
                        : type == MissionType.Sabotage ? "Le générateur n'a pas été détruit à temps"
                        : type == MissionType.Capture ? "Le chef ennemi s'est échappé"
                        : type == MissionType.Escort ? "L'émissaire n'a pas atteint les anneaux"
                        : type == MissionType.Defense ? "Le générateur du village a été détruit"
                        : type == MissionType.Evacuation ? "Trop d'habitants du village ont été emmenés"
                        : type == MissionType.BaseDefense ? "Le générateur de la base a été détruit"
                        : "L'objectif est perdu";
                case MissionEndReason.ObjectiveDone:
                    return type == MissionType.Recovery ? "L'artefact a été rapporté par la porte"
                        : type == MissionType.Rescue ? "Le prisonnier est rentré par la porte"
                        : type == MissionType.Sabotage ? "Le générateur est détruit et l'escouade est rentrée"
                        : type == MissionType.Capture ? "Le chef ennemi ne commandera plus, et l'escouade est rentrée"
                        : type == MissionType.Defense ? "Le bouclier du village est levé"
                        : type == MissionType.Evacuation ? "Le village est évacué et l'escouade est rentrée"
                        : type == MissionType.Ambush ? "L'équipe a franchi la porte"
                        : type == MissionType.Escort ? "L'émissaire est en sûreté et l'escouade est rentrée"
                        : type == MissionType.Study ? "Les dalles des Anciens sont déchiffrées et l'escouade est rentrée"
                        : "L'objectif est atteint";
                case MissionEndReason.ZoneSecured:
                    return type == MissionType.Recovery ? "Zone sécurisée : l'artefact est à nous"
                        : type == MissionType.Rescue ? "Zone sécurisée : le prisonnier est sauvé"
                        : type == MissionType.Sabotage ? "Zone sécurisée : le générateur est hors service"
                        : type == MissionType.Capture ? "Zone sécurisée : le chef ennemi ne commandera plus"
                        : type == MissionType.Defense ? "Toutes les vagues ont été repoussées"
                        : type == MissionType.Evacuation ? "La rafle est stoppée : le village est sauvé"
                        : type == MissionType.BaseDefense ? "L'attaque de la base est repoussée"
                        : type == MissionType.Ambush ? "L'embuscade est brisée : tous les ennemis ont été éliminés"
                        : type == MissionType.Recapture ? "La base est reprise"
                        : type == MissionType.Escort ? "Zone sécurisée : l'émissaire peut partir"
                        : type == MissionType.Study ? "Zone sécurisée : toutes les dalles des Anciens sont déchiffrées"
                        : "Tous les ennemis ont été éliminés";
                default:
                    return string.Empty;
            }
        }
    }
}
