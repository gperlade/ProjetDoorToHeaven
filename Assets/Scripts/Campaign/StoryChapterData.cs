using System;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Un chapitre de l'histoire (étape 48, Assets/Data/Story/), modifiable dans l'Inspector : un texte, et un but à atteindre.
    /// Le but est une mission à une adresse fixe (Destination remplie) ou une recherche à terminer (Research remplie).
    /// Les chapitres se suivent dans l'ordre de la liste « Story Chapters » de CampaignSettings ; le dernier gagne la campagne.
    /// </summary>
    [CreateAssetMenu(fileName = "Chapter_New", menuName = "Door to Heaven/Chapitre de l'histoire")]
    public sealed class StoryChapterData : ScriptableObject
    {
        [SerializeField] private string title = "Chapitre";
        [Tooltip("Texte lu au début du chapitre (il raconte aussi ce que le chapitre précédent a changé).")]
        [SerializeField, TextArea(5, 14)] private string briefing = string.Empty;
        [Tooltip("But, en une phrase courte : affiché en permanence à la base.")]
        [SerializeField, TextArea(1, 3)] private string goal = string.Empty;

        [Header("But : une mission")]
        [Tooltip("Adresse de la mission (vide : le but est une recherche). Son type est le « First Mission » de la destination.")]
        [SerializeField] private GateDestination destination;
        [Tooltip("Niveau de menace minimum de la mission (1 à 8) : une mission de l'histoire garde ses ennemis même si le joueur arrive très tôt.")]
        [SerializeField, Range(1, 8)] private int minThreatLevel = 1;
        [Tooltip("Groupe qui garde le site, par clés de types (« montu », « kull »…). Vide : groupe tiré au hasard, comme d'habitude.")]
        [SerializeField] private string[] siteGuards = Array.Empty<string>();
        [Tooltip("Site imposé (None : tiré au hasard selon le type de mission).")]
        [SerializeField] private SiteKind site = SiteKind.None;
        [Tooltip("Classe imposée au prisonnier d'une mission de sauvetage (nom du fichier, « Class_Jaffa »). Vide : tirée au hasard.")]
        [SerializeField] private string captiveClassId = string.Empty;

        [Header("But : une recherche")]
        [Tooltip("Recherche à terminer (utilisée seulement sans destination).")]
        [SerializeField] private ResearchData research;

        [Header("Effet")]
        [Tooltip("Crans retirés aux préparatifs de l'invasion quand le chapitre est accompli.")]
        [SerializeField, Range(0, 12)] private int invasionReduction;

        public string Title => title;
        public string Briefing => briefing;
        public string Goal => goal;
        public GateDestination Destination => destination;
        public int MinThreatLevel => minThreatLevel;
        public string[] SiteGuards => siteGuards ?? Array.Empty<string>();
        public SiteKind Site => site;
        public string CaptiveClassId => captiveClassId ?? string.Empty;
        public ResearchData Research => research;
        public int InvasionReduction => invasionReduction;

        /// <summary>Vrai si le but est une mission, faux si c'est une recherche.</summary>
        public bool IsMission => destination != null;

        /// <summary>Textes (outils d'éditeur, tests).</summary>
        public void Configure(string chapterTitle, string chapterBriefing, string chapterGoal, int reduction)
        {
            title = chapterTitle ?? string.Empty;
            briefing = chapterBriefing ?? string.Empty;
            goal = chapterGoal ?? string.Empty;
            invasionReduction = Mathf.Clamp(reduction, 0, 12);
        }

        /// <summary>But : une mission (outils d'éditeur, tests).</summary>
        public void ConfigureMission(GateDestination gate, int threatLevel, SiteKind missionSite, string captiveClass, params string[] guards)
        {
            destination = gate;
            research = null;
            minThreatLevel = Mathf.Clamp(threatLevel, 1, 8);
            site = missionSite;
            captiveClassId = captiveClass ?? string.Empty;
            siteGuards = guards ?? Array.Empty<string>();
        }

        /// <summary>But : une recherche (outils d'éditeur, tests).</summary>
        public void ConfigureResearch(ResearchData project)
        {
            destination = null;
            research = project;
        }
    }
}
