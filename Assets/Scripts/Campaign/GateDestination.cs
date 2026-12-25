using System;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Destination de la porte (étape 32) : désignation de la planète (« G3X-219 »), description, adresse de 6 symboles
    /// et scène de la mission. Pour l'instant, la liste des destinations est fixe (3 destinations dans CampaignSettings) ;
    /// les super-ordinateurs en découvrent d'autres (étape 35, DiscoveredAddress).
    /// </summary>
    [CreateAssetMenu(fileName = "Destination", menuName = "Door to Heaven/Campaign/Gate Destination")]
    public sealed class GateDestination : ScriptableObject, IGateDestination
    {
        [Tooltip("Désignation de la planète, sur le modèle « G3X-219 ».")]
        [SerializeField] private string designation = "G0X-000";
        [TextArea(2, 5)]
        [SerializeField] private string description = string.Empty;
        [Tooltip("6 symboles de destination, de 2 à 39 (le point d'origine de la Terre, le 1, est ajouté à la composition).")]
        [SerializeField] private int[] address = Array.Empty<int>();
        [Tooltip("Scène de la mission (vide : celle des réglages de la campagne).")]
        [SerializeField] private string sceneName = string.Empty;
        [Tooltip("Mission de test (provisoire, étape 40) : la carte faite à la main ForestTest au lieu d'une carte générée.")]
        [SerializeField] private bool testMap;
        [Tooltip("Type de la première mission sur cette planète (étape 40d). Ensuite, le type est tiré après chaque mission.")]
        [SerializeField] private MissionType firstMission = MissionType.Elimination;

        [Tooltip("Mission de l'histoire (étape 48) : le type de mission reste toujours le « First Mission », même après un échec.")]
        [SerializeField] private bool storyMission;

        public string Designation => designation;
        public string Description => description;
        public int[] Address => address;
        public string SceneName => sceneName;
        public bool UsesTestMap => testMap;
        public MissionType FirstMission => firstMission;

        public bool IsStoryMission => storyMission;

        /// <summary>Outils d'éditeur, tests : mission de l'histoire, du type donné.</summary>
        public void SetStoryMission(MissionType type)
        {
            storyMission = true;
            firstMission = type;
        }

        /// <summary>Outils d'éditeur : type de la première mission.</summary>
        public void SetFirstMission(MissionType type)
        {
            firstMission = type;
        }

        /// <summary>Outils d'éditeur : destination de la mission de test.</summary>
        public void SetTestMap(bool value)
        {
            testMap = value;
        }

        /// <summary>Réglage appliqué par les outils d'éditeur.</summary>
        public void Configure(string planetDesignation, string text, int[] glyphs, string scene)
        {
            designation = planetDesignation;
            description = text;
            address = glyphs ?? Array.Empty<int>();
            sceneName = scene ?? string.Empty;
        }

        private void OnValidate()
        {
            GateAddressCheck check = GateGlyphs.CheckAddress(address);
            if (check != GateAddressCheck.Ok)
            {
                Debug.LogWarning($"[GateDestination] {name} : {GateGlyphs.FormatCheck(check)}", this);
            }
        }
    }
}
