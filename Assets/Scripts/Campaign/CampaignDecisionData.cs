using System;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>Ce qu'une décision change dans la campagne (étape 65). 0 ou vide : rien. Une valeur négative retire.</summary>
    [Serializable]
    public sealed class DecisionEffects
    {
        [Tooltip("Dollars gagnés (ou perdus).")]
        public int budget;
        [Tooltip("Confiance du gouvernement, en points.")]
        [Range(-30, 30)] public int confidence;
        public int naquadah;
        public int trinium;
        [Tooltip("Crans des préparatifs de l'invasion : négatif, l'ennemi est retardé ; positif, il avance.")]
        [Range(-4, 4)] public int invasion;
        [Tooltip("Points d'alliance (étape 83) gagnés ou perdus auprès de chaque peuple.")]
        [Range(-5, 5)] public int tokra;
        [Range(-5, 5)] public int freeJaffa;
        [Range(-5, 5)] public int asgard;
        [Tooltip("Volontaires qui rejoignent la base (avec le délai d'arrivée d'une recrue).")]
        [Range(0, 3)] public int volunteers;
        [Tooltip("Classe des volontaires (nom du fichier, « Class_Jaffa ») ; vide : au hasard.")]
        public string volunteerClassId = string.Empty;
        [Tooltip("Nouvelles adresses pour la porte.")]
        [Range(0, 3)] public int addresses;
        [Tooltip("Soldats blessés, au hasard parmi les disponibles.")]
        [Range(0, 4)] public int wounded;
        [Tooltip("Expérience pour chaque soldat disponible.")]
        [Min(0)] public int experience;
        [Tooltip("Arme ajoutée à l'armurerie, et leur nombre.")]
        public WeaponData weapon;
        [Range(0, 6)] public int weaponCount;
    }

    /// <summary>Un des choix d'une décision.</summary>
    [Serializable]
    public sealed class DecisionOption
    {
        [Tooltip("Texte du bouton, court (« ACCUEILLIR »).")]
        public string label = string.Empty;
        [Header("Prix, payé dans tous les cas")]
        [Min(0)] public int costBudget;
        [Min(0)] public int costNaquadah;
        [Min(0)] public int costTrinium;
        [Header("Résultat")]
        [Tooltip("Chances que cela tourne mal, en %. 0 : le résultat est sûr.")]
        [Range(0, 100)] public int riskPercent;
        [Tooltip("Ce qui change si tout va bien.")]
        public DecisionEffects success = new DecisionEffects();
        [TextArea(2, 5)] public string successText = string.Empty;
        [Tooltip("Ce qui change si cela tourne mal (utilisé seulement avec un risque).")]
        public DecisionEffects failure = new DecisionEffects();
        [TextArea(2, 5)] public string failureText = string.Empty;
    }

    /// <summary>
    /// Une décision que le commandant doit prendre à la base (étape 65, Assets/Data/Decisions/), modifiable dans l'Inspector :
    /// une situation, et deux choix avec leurs conséquences. Les effets sont écrits par le jeu : le texte ne doit pas les répéter.
    /// Une au moins des deux options doit être gratuite, pour que le joueur ne soit jamais bloqué.
    /// </summary>
    [CreateAssetMenu(fileName = "Decision_New", menuName = "Door to Heaven/Décision")]
    public sealed class CampaignDecisionData : ScriptableObject
    {
        [SerializeField] private string title = "Décision";
        [SerializeField, TextArea(4, 10)] private string text = string.Empty;
        [Tooltip("Jour de campagne avant lequel elle n'arrive pas.")]
        [SerializeField, Min(0)] private int minDay;
        [Tooltip("Deux choix.")]
        [SerializeField] private DecisionOption[] options = Array.Empty<DecisionOption>();

        public string Title => title;
        public string Text => text;
        public int MinDay => minDay;
        public DecisionOption[] Options => options ?? Array.Empty<DecisionOption>();

        /// <summary>Contenu (outils d'éditeur, tests).</summary>
        public void Configure(string decisionTitle, string decisionText, int firstDay, params DecisionOption[] choices)
        {
            title = decisionTitle ?? string.Empty;
            text = decisionText ?? string.Empty;
            minDay = Math.Max(0, firstDay);
            options = choices ?? Array.Empty<DecisionOption>();
        }
    }
}
