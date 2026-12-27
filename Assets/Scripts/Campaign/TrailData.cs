using System;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>Une étape d'une piste : une adresse, une mission, et l'indice qui y mène.</summary>
    [Serializable]
    public sealed class TrailStep
    {
        [Tooltip("Élimination, récupération, sauvetage, sabotage, exploration, capture ou escorte (les défenses ont leurs propres règles). Ni exploration ni escorte à bord d'un vaisseau.")]
        public MissionType mission = MissionType.Recovery;
        [Tooltip("Description de l'adresse. Elle choisit l'environnement : « désert », « jungle », « neige »…")]
        public string place = string.Empty;
        [Tooltip("Texte lu quand l'équipe trouve cette adresse.")]
        [TextArea(3, 7)] public string clue = string.Empty;
        [Tooltip("Niveaux de menace en plus : des ennemis plus dangereux gardent la fin de la piste.")]
        [Range(0, 3)] public int extraThreat;
    }

    /// <summary>
    /// Une piste (étape 74, Assets/Data/Trails/), modifiable dans l'Inspector : une suite d'adresses, comme un chemin de quête, et une
    /// grosse récompense au bout. La récompense est écrite par le jeu : le texte de fin ne doit pas la répéter.
    /// </summary>
    [CreateAssetMenu(fileName = "Trail_New", menuName = "Door to Heaven/Piste")]
    public sealed class TrailData : ScriptableObject
    {
        [SerializeField] private string title = "Piste";
        [Tooltip("Jour de campagne avant lequel elle ne peut pas commencer.")]
        [SerializeField, Min(0)] private int minDay;
        [SerializeField] private TrailStep[] steps = Array.Empty<TrailStep>();
        [SerializeField] private DecisionEffects reward = new DecisionEffects();
        [Tooltip("Texte lu à la fin de la piste.")]
        [SerializeField, TextArea(3, 7)] private string ending = string.Empty;

        public string Title => title;
        public int MinDay => minDay;
        public TrailStep[] Steps => steps ?? Array.Empty<TrailStep>();
        public DecisionEffects Reward => reward;
        public string Ending => ending;

        /// <summary>Contenu (outils d'éditeur, tests).</summary>
        public void Configure(string trailTitle, int firstDay, DecisionEffects prize, string endingText, params TrailStep[] path)
        {
            title = trailTitle ?? string.Empty;
            minDay = Math.Max(0, firstDay);
            reward = prize ?? new DecisionEffects();
            ending = endingText ?? string.Empty;
            steps = path ?? Array.Empty<TrailStep>();
        }
    }
}
