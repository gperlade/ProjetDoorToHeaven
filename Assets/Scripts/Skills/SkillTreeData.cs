using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Une compétence de l'arbre d'une classe (étape 37) : choisie à une promotion, définitive.
    /// Rang 1 à 5 : promotion au 2e grade, 3e grade… Branche 0 : tronc commun ; branche 1 ou 2 : spécialisation.
    /// Au rang de la spécialisation, chaque branche n'a qu'une compétence : la choisir, c'est choisir la spécialisation.
    /// </summary>
    [Serializable]
    public sealed class SkillTreeNode
    {
        [Tooltip("Identifiant enregistré dans la sauvegarde (ne pas changer une fois la campagne commencée).")]
        public string id = string.Empty;
        [Tooltip("Nom affiché.")]
        public string displayName = string.Empty;
        [Tooltip("Ce que fait la compétence, affiché dans la fiche et la fenêtre de promotion.")]
        [TextArea] public string description = string.Empty;
        [Tooltip("Promotion où elle est proposée : 1 = 2e grade … 5 = 6e grade.")]
        [Range(1, 5)] public int rank = 1;
        [Tooltip("0 = tronc commun, 1 ou 2 = spécialisation.")]
        [Range(0, 2)] public int branch;
        [Tooltip("Compétence active donnée (touche 8), ou vide.")]
        public SkillData activeSkill;
        [Tooltip("Effets permanents.")]
        public SkillModifier[] modifiers = Array.Empty<SkillModifier>();

        public SkillTreeNode()
        {
        }

        public SkillTreeNode(string nodeId, string name, string text, int nodeRank, int nodeBranch, SkillData skill,
            params SkillModifier[] nodeModifiers)
        {
            id = nodeId;
            displayName = name;
            description = text;
            rank = nodeRank;
            branch = nodeBranch;
            activeSkill = skill;
            modifiers = nodeModifiers ?? Array.Empty<SkillModifier>();
        }
    }

    /// <summary>
    /// Arbre de compétences d'une classe (étape 37), dans Assets/Data/SkillTrees/ et modifiable dans l'Inspector.
    /// Deux choix communs (rangs 1 et 2), une spécialisation au rang 3 (Sergent ou Maître d'armes) qui donne une nouvelle
    /// compétence active, puis deux choix dans la spécialisation retenue (rangs 4 et 5).
    /// </summary>
    [CreateAssetMenu(fileName = "SkillTree_New", menuName = "Door to Heaven/Skill Tree")]
    public sealed class SkillTreeData : ScriptableObject
    {
        [Tooltip("Rang où l'on choisit sa spécialisation.")]
        [SerializeField, Range(1, 5)] private int specializationRank = 3;
        [Tooltip("Compétences de l'arbre.")]
        [SerializeField] private SkillTreeNode[] nodes = Array.Empty<SkillTreeNode>();

        public int SpecializationRank => specializationRank;
        public IReadOnlyList<SkillTreeNode> Nodes => nodes;

        /// <summary>Réglages appliqués par les outils d'éditeur et les tests.</summary>
        public void Configure(int specialization, SkillTreeNode[] treeNodes)
        {
            specializationRank = Mathf.Clamp(specialization, 1, 5);
            nodes = treeNodes ?? Array.Empty<SkillTreeNode>();
        }
    }
}
