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
        [Tooltip("Repos de chaque soldat disponible, en jours (étape 161) : négatif, du repos rattrapé ; positif, du repos en plus à prendre.")]
        [Range(-20, 20)] public int restDays;
        [Tooltip("Jours de travail offerts au laboratoire (étape 170).")]
        [Range(0, 10)] public int labDays;
        [Header("Le soldat dont parle la décision (étape 161)")]
        [Tooltip("Son repos, en jours : négatif, rattrapé ; positif, à prendre en plus.")]
        [Range(-20, 20)] public int soldierRestDays;
        [Tooltip("Son expérience.")]
        [Min(0)] public int soldierExperience;
        [Tooltip("Endurci : il ne gardera plus jamais de séquelle.")]
        public bool soldierHardened;
        [Tooltip("Il est blessé.")]
        public bool soldierWounded;
        [Tooltip("Il devient l'hôte d'un symbiote tok'ra (étape 162).")]
        public bool soldierHost;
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
        [Tooltip("Arme donnée, prise dans l'armurerie (étape 170). La décision n'arrive que si la base en a assez en réserve.")]
        public WeaponData costWeapon;
        [Range(0, 6)] public int costWeaponCount;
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
        [Tooltip("Soldat de la base dont elle parle (étape 161) : « {soldat} » devient son nom dans les textes. Elle n'arrive pas si personne ne convient.")]
        [SerializeField] private DecisionSubject subject;
        [Header("Alliance demandée (étape 162)")]
        [Tooltip("Palier d'alliance à avoir atteint. 0 : aucun. Avec un palier, la décision passe avant les autres.")]
        [SerializeField, Range(0, 3)] private int allianceLevel;
        [Tooltip("Avec quel peuple.")]
        [SerializeField] private AllyFaction ally;
        [Tooltip("Deux choix.")]
        [SerializeField] private DecisionOption[] options = Array.Empty<DecisionOption>();

        public string Title => title;
        public string Text => text;
        public int MinDay => minDay;
        public DecisionSubject Subject => subject;
        public int AllianceLevel => allianceLevel;
        public AllyFaction Ally => ally;
        public DecisionOption[] Options => options ?? Array.Empty<DecisionOption>();

        /// <summary>Contenu (outils d'éditeur, tests).</summary>
        public void Configure(string decisionTitle, string decisionText, int firstDay, params DecisionOption[] choices)
        {
            title = decisionTitle ?? string.Empty;
            text = decisionText ?? string.Empty;
            minDay = Math.Max(0, firstDay);
            options = choices ?? Array.Empty<DecisionOption>();
        }

        /// <summary>Soldat dont parle la décision (outils d'éditeur, tests).</summary>
        public void ConfigureSubject(DecisionSubject decisionSubject) => subject = decisionSubject;

        /// <summary>Palier d'alliance demandé (outils d'éditeur, tests).</summary>
        public void ConfigureAlliance(AllyFaction faction, int level)
        {
            ally = faction;
            allianceLevel = Math.Max(0, level);
        }
    }
}
