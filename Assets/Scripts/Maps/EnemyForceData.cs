using System;
using System.Collections.Generic;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Groupes d'ennemis des cartes générées (étape 40e) : fichier Assets/Data/Enemies/EnemyForces.asset, réglable dans l'Inspector.
    /// Chaque ligne est un groupe possible, avec les niveaux de menace où il apparaît (1 : début de campagne, 8 : fin).
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyForces", menuName = "Door to Heaven/Enemy Forces")]
    public sealed class EnemyForceData : ScriptableObject
    {
        [Serializable]
        public sealed class Group
        {
            [Tooltip("Ennemis du groupe, le chef d'abord. Glisser ici les fichiers EnemyType_….")]
            public EnemyTypeData[] members = Array.Empty<EnemyTypeData>();
            [Tooltip("Premier niveau de menace où ce groupe peut apparaître.")]
            [Range(EnemyForceRules.MinLevel, EnemyForceRules.MaxLevel)] public int minLevel = EnemyForceRules.MinLevel;
            [Tooltip("Dernier niveau de menace où ce groupe peut apparaître.")]
            [Range(EnemyForceRules.MinLevel, EnemyForceRules.MaxLevel)] public int maxLevel = EnemyForceRules.MaxLevel;
            [Tooltip("Chances d'être tiré, par rapport aux autres groupes possibles (0 : jamais).")]
            [Min(0)] public int weight = 1;
            [Tooltip("Coché : garde le site principal (un par carte). Décoché : groupe dispersé sur la carte.")]
            public bool guardsSite;
            [Tooltip("Coché : une seule fois par mission.")]
            public bool oncePerMission;
        }

        [SerializeField] private Group[] groups = Array.Empty<Group>();

        [Header("Planeur de la mort (étape 68)")]
        [SerializeField] private DoorToHeaven.AI.GliderSettings glider = new DoorToHeaven.AI.GliderSettings();

        public DoorToHeaven.AI.GliderSettings Glider => glider;

        [Header("Caches ennemies (étape 71)")]
        [SerializeField] private DoorToHeaven.Objectives.CacheSettings caches = new DoorToHeaven.Objectives.CacheSettings();

        public DoorToHeaven.Objectives.CacheSettings Caches => caches;

        [Header("Réplicateurs (étape 85) : ils remplacent tous les ennemis d'un monde envahi")]
        [SerializeField] private InfestationSettings infestation = new InfestationSettings();

        public InfestationSettings Infestation => infestation;

        [Header("Ashrak (étape 89) : assassin invisible qui suit l'équipe pendant la campagne")]
        [SerializeField] private EnemyTypeData ashrak;
        [Tooltip("Canon de défense (étape 94), ajouté à certaines missions par CannonRules. Il ne figure dans aucun groupe.")]
        [SerializeField] private EnemyTypeData cannon;
        [Tooltip("Goa'uld caché parmi les villageois à évacuer (étape 112, InfiltrationRules). Il ne figure dans aucun groupe.")]
        [SerializeField] private EnemyTypeData infiltrator;

        [Tooltip("Prêtre goa'uld (étape 119), mis à la place d'un garde dans certaines missions par PriestRules. Il ne figure dans aucun groupe.")]
        [SerializeField] private EnemyTypeData priest;

        [Tooltip("Tireur d'élite (étape 137), mis à la place d'un garde du site dans certaines missions par SniperRules. Il ne figure dans aucun groupe.")]
        [SerializeField] private EnemyTypeData sniper;

        [Header("Le Trust (étape 145) : des humains, dans ses bases seulement")]
        [Tooltip("Groupes du Trust, réglés comme ceux du haut. Ils remplacent les Goa'uld quand la mission mène à une de ses bases.")]
        [SerializeField] private Group[] trustGroups = Array.Empty<Group>();
        [Tooltip("Directeur du Trust : il garde son quartier général. Il ne figure dans aucun groupe.")]
        [SerializeField] private EnemyTypeData trustDirector;

        public EnemyTypeData Ashrak => ashrak;

        /// <summary>Outils d'éditeur.</summary>
        public void SetAshrak(EnemyTypeData type)
        {
            ashrak = type;
        }

        /// <summary>Fiche d'un ennemi que la scène de mission ne connaît pas elle-même : Réplicateur, Ashrak, canon, infiltré, prêtre, tireur d'élite ou homme du Trust (null : inconnu).</summary>
        public EnemyTypeData FindSpecial(string key)
        {
            return ashrak != null && ashrak.Key == key ? ashrak : cannon != null && cannon.Key == key ? cannon
                : infiltrator != null && infiltrator.Key == key ? infiltrator : priest != null && priest.Key == key ? priest
                : sniper != null && sniper.Key == key ? sniper : infestation.Find(key) ?? FindTrust(key);
        }

        private EnemyTypeData FindTrust(string key)
        {
            foreach (Group group in trustGroups ?? Array.Empty<Group>())
            {
                EnemyTypeData found = group?.members != null ? Array.Find(group.members, member => member != null && member.Key == key) : null;
                if (found != null)
                {
                    return found;
                }
            }
            return trustDirector != null && trustDirector.Key == key ? trustDirector : null;
        }

        /// <summary>Fiche d'un ennemi, spécial ou membre d'un groupe (null : inconnu, par exemple Montu, que le plan de sa mission apporte).</summary>
        public EnemyTypeData Find(string key)
        {
            foreach (EnemyTypeData type in GetAllTypes())
            {
                if (type.Key == key)
                {
                    return type;
                }
            }
            return null;
        }

        /// <summary>Tous les types d'ennemis, chacun une fois : ceux des groupes (du premier niveau de menace au dernier), puis les spéciaux.</summary>
        public List<EnemyTypeData> GetAllTypes()
        {
            var types = new List<EnemyTypeData>();
            for (int level = EnemyForceRules.MinLevel; level <= EnemyForceRules.MaxLevel; level++)
            {
                foreach (Group group in groups)
                {
                    if (group?.members != null && group.minLevel == level)
                    {
                        for (int i = group.members.Length - 1; i >= 0; i--) // le chef est écrit en premier : les simples guerriers d'abord
                        {
                            AddType(types, group.members[i]);
                        }
                    }
                }
            }
            AddType(types, sniper);
            AddType(types, priest);
            AddType(types, cannon);
            AddType(types, ashrak);
            AddType(types, infiltrator);
            AddType(types, infestation.replicator);
            AddType(types, infestation.mother);
            foreach (Group group in trustGroups ?? Array.Empty<Group>())
            {
                for (int i = (group?.members?.Length ?? 0) - 1; i >= 0; i--)
                {
                    AddType(types, group.members[i]);
                }
            }
            AddType(types, trustDirector);
            return types;
        }

        private static void AddType(List<EnemyTypeData> types, EnemyTypeData type)
        {
            if (type != null && !types.Contains(type))
            {
                types.Add(type);
            }
        }

        public IReadOnlyList<Group> Groups => groups;

        /// <summary>Réglages appliqués par les outils d'éditeur.</summary>
        public void Configure(Group[] values)
        {
            groups = values ?? Array.Empty<Group>();
        }

        /// <summary>Liste utilisée par le tirage (les cases vides sont ignorées).</summary>
        public EnemyForceTable CreateTable() => CreateTable(groups);

        /// <summary>Groupes du Trust (étape 145).</summary>
        public EnemyForceTable CreateTrustTable() => CreateTable(trustGroups ?? Array.Empty<Group>());

        private static EnemyForceTable CreateTable(Group[] source)
        {
            var result = new List<EnemyForceGroup>(source.Length);
            foreach (Group group in source)
            {
                if (group?.members == null)
                {
                    continue;
                }
                var members = new List<string>(group.members.Length);
                foreach (EnemyTypeData member in group.members)
                {
                    if (member != null)
                    {
                        members.Add(member.Key);
                    }
                }
                result.Add(new EnemyForceGroup(members.ToArray(), group.minLevel, group.maxLevel, group.weight, group.guardsSite, group.oncePerMission));
            }
            return new EnemyForceTable(result);
        }
    }
}
