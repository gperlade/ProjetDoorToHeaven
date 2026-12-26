using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>Où se fait un projet : au laboratoire (recherche) ou au centre d'entraînement (programme).</summary>
    public enum ResearchBranch
    {
        Laboratory = 0,
        Training = 1
    }

    /// <summary>Effet d'un projet terminé sur toute la campagne (les effets sur les soldats en mission sont des SkillModifier).</summary>
    public enum ResearchEffectType
    {
        /// <summary>Soldats en plus dans l'équipe envoyée en mission.</summary>
        SquadSize = 0,
        /// <summary>Soins plus rapides, en %.</summary>
        HealingSpeed = 1,
        /// <summary>Recherche d'adresses plus rapide, en %.</summary>
        DiscoverySpeed = 2,
        /// <summary>Expérience de mission en plus, en %.</summary>
        Experience = 3,
        /// <summary>Grade des recrues à leur arrivée (1 = 2e grade).</summary>
        RecruitRank = 4,
        /// <summary>Matériaux récupérés en mission en plus, en %.</summary>
        RecoveredMaterials = 5,
        /// <summary>Énergie en plus produite par chaque générateur (étape 47).</summary>
        GeneratorEnergy = 6,
        /// <summary>Les soldats sont testés : on sait lesquels portent le gène des Anciens (étape 91).</summary>
        AncientGene = 7
    }

    [Serializable]
    public struct ResearchEffect
    {
        public ResearchEffectType type;
        [Tooltip("Valeur : nombre de soldats, pourcentage ou grade selon l'effet.")]
        public int value;

        public ResearchEffect(ResearchEffectType effectType, int effectValue)
        {
            type = effectType;
            value = effectValue;
        }
    }

    /// <summary>
    /// Un projet de recherche ou un programme d'entraînement (étape 46, Assets/Data/Research/), modifiable dans l'Inspector :
    /// prix, matériaux, durée, conditions et effets. Une sauvegarde le désigne par le nom de son fichier.
    /// </summary>
    [CreateAssetMenu(fileName = "Research_New", menuName = "Door to Heaven/Recherche ou entraînement")]
    public sealed class ResearchData : ScriptableObject
    {
        [SerializeField] private ResearchBranch branch;
        [SerializeField] private string displayName = "Recherche";
        [SerializeField, TextArea(2, 5)] private string description = string.Empty;

        [Tooltip("Percée (étape 107) : proposée quelques jours après une autre recherche, puis perdue si elle n'est pas lancée.")]
        [SerializeField] private bool breakthrough;

        [Header("Prix et durée")]
        [Tooltip("Prix en dollars, payé au lancement.")]
        [SerializeField, Min(0)] private long cost;
        [Tooltip("Naquadah utilisé, pris au lancement.")]
        [SerializeField, Min(0)] private int naquadah;
        [Tooltip("Trinium utilisé, pris au lancement.")]
        [SerializeField, Min(0)] private int trinium;
        [Tooltip("Durée en jours avec une seule salle et aucun Scientifique disponible.")]
        [SerializeField, Min(1)] private int days = 5;

        [Header("Conditions")]
        [Tooltip("Projets à terminer avant.")]
        [SerializeField] private ResearchData[] prerequisites = Array.Empty<ResearchData>();
        [Tooltip("Arme ennemie démontée pour l'étude : un exemplaire du stock de l'armurerie est utilisé (vide : aucun).")]
        [SerializeField] private WeaponData sample;
        [Tooltip("Un soldat vivant doit avoir atteint ce grade (0 : aucun, 1 : 2e grade…).")]
        [SerializeField, Range(0, 5)] private int requiredRank;
        [Tooltip("Type d'ennemi à avoir éliminé, zone sécurisée, pour l'étudier (vide : aucun).")]
        [SerializeField] private EnemyTypeData requiredEnemy;
        [Tooltip("Chapitres de l'histoire à accomplir avant que ce projet apparaisse (0 : visible dès le début).")]
        [SerializeField, Min(0)] private int requiredChapters;

        [Header("Effets")]
        [SerializeField] private ResearchEffect[] effects = Array.Empty<ResearchEffect>();
        [Tooltip("Effets donnés à tous les soldats en mission (précision, points de vie, dégâts…).")]
        [SerializeField] private SkillModifier[] squadModifiers = Array.Empty<SkillModifier>();

        /// <summary>Identifiant dans les sauvegardes : le nom du fichier.</summary>
        public string Id => name;
        public ResearchBranch Branch => branch;
        public string DisplayName => displayName;
        public bool IsBreakthrough => breakthrough;
        public string Description => description;
        public long Cost => cost;
        public int Naquadah => naquadah;
        public int Trinium => trinium;
        public int Days => days;
        public WeaponData Sample => sample;
        public int RequiredRank => requiredRank;
        public EnemyTypeData RequiredEnemy => requiredEnemy;
        public int RequiredChapters => requiredChapters;
        public IReadOnlyList<ResearchData> Prerequisites => prerequisites ?? Array.Empty<ResearchData>();
        public IReadOnlyList<ResearchEffect> Effects => effects ?? Array.Empty<ResearchEffect>();
        public IReadOnlyList<SkillModifier> SquadModifiers => squadModifiers ?? Array.Empty<SkillModifier>();

        /// <summary>Outils d'éditeur et tests : nom, prix et durée.</summary>
        public void Configure(ResearchBranch researchBranch, string projectName, string projectDescription, long price, int naquadahCost,
            int triniumCost, int durationDays)
        {
            branch = researchBranch;
            displayName = projectName ?? string.Empty;
            description = projectDescription ?? string.Empty;
            cost = Math.Max(0, price);
            naquadah = Mathf.Max(0, naquadahCost);
            trinium = Mathf.Max(0, triniumCost);
            days = Mathf.Max(1, durationDays);
        }

        /// <summary>Outils d'éditeur et tests : conditions.</summary>
        public void ConfigureConditions(int rank, WeaponData studiedWeapon, params ResearchData[] required)
        {
            requiredRank = Mathf.Clamp(rank, 0, 5);
            sample = studiedWeapon;
            prerequisites = required ?? Array.Empty<ResearchData>();
        }

        /// <summary>Outils d'éditeur et tests : ce projet est une percée.</summary>
        public void SetBreakthrough(bool isBreakthrough)
        {
            breakthrough = isBreakthrough;
        }

        /// <summary>Outils d'éditeur et tests : ennemi à étudier.</summary>
        public void SetRequiredEnemy(EnemyTypeData enemy)
        {
            requiredEnemy = enemy;
        }

        /// <summary>Outils d'éditeur et tests : projet caché jusqu'à un chapitre de l'histoire.</summary>
        public void SetRequiredChapters(int chapters)
        {
            requiredChapters = Mathf.Max(0, chapters);
        }

        /// <summary>Outils d'éditeur et tests : effets.</summary>
        public void ConfigureEffects(ResearchEffect[] campaignEffects, params SkillModifier[] soldierEffects)
        {
            effects = campaignEffects ?? Array.Empty<ResearchEffect>();
            squadModifiers = soldierEffects ?? Array.Empty<SkillModifier>();
        }
    }
}
