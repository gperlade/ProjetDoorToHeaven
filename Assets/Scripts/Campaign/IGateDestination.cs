namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Ce que la fenêtre de la porte et la préparation de l'équipe savent d'une destination (étape 35) :
    /// une destination fixe (GateDestination, fichier de données) ou une adresse découverte (DiscoveredAddress, sauvegardée).
    /// </summary>
    public interface IGateDestination
    {
        /// <summary>Désignation de la planète (« G3X-219 »).</summary>
        string Designation { get; }
        string Description { get; }
        /// <summary>6 symboles de destination (le point d'origine est ajouté à la composition).</summary>
        int[] Address { get; }
        /// <summary>Scène de la mission (vide : celle des réglages de la campagne).</summary>
        string SceneName { get; }
    }
}
