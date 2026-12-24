using System.Collections.Generic;

namespace DoorToHeaven.Skills
{
    /// <summary>État d'une compétence de l'arbre pour un soldat (fiche du soldat, étape 37).</summary>
    public enum SkillNodeState
    {
        /// <summary>Choisie : son effet s'applique.</summary>
        Acquired,
        /// <summary>Proposée à la promotion en attente.</summary>
        Available,
        /// <summary>Grade pas encore atteint.</summary>
        Locked,
        /// <summary>Plus accessible : l'autre choix de ce rang a été pris, ou elle appartient à l'autre spécialisation.</summary>
        NotChosen
    }

    /// <summary>
    /// Règles des arbres de compétences (étape 37), logique pure et testée. Un soldat choisit une compétence par promotion,
    /// dans l'ordre des rangs : au rang r, il peut prendre une compétence de rang r du tronc commun (branche 0) ou de sa
    /// spécialisation ; tant qu'il n'a pas de spécialisation, les deux branches lui sont proposées.
    /// </summary>
    public static class SkillTreeRules
    {
        /// <summary>Compétence d'identifiant id, ou null.</summary>
        public static SkillTreeNode FindNode(IReadOnlyList<SkillTreeNode> nodes, string id)
        {
            if (nodes == null || string.IsNullOrEmpty(id))
            {
                return null;
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] != null && nodes[i].id == id)
                {
                    return nodes[i];
                }
            }
            return null;
        }

        /// <summary>Vrai si l'identifiant figure parmi les compétences choisies.</summary>
        public static bool IsAcquired(IReadOnlyList<string> acquired, string id)
        {
            if (acquired == null || string.IsNullOrEmpty(id))
            {
                return false;
            }
            for (int i = 0; i < acquired.Count; i++)
            {
                if (acquired[i] == id)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Branche de la spécialisation choisie (1 ou 2), 0 si aucune.</summary>
        public static int GetSpecializationBranch(IReadOnlyList<SkillTreeNode> nodes, IReadOnlyList<string> acquired)
        {
            if (acquired == null)
            {
                return 0;
            }
            for (int i = 0; i < acquired.Count; i++)
            {
                SkillTreeNode node = FindNode(nodes, acquired[i]);
                if (node != null && node.branch > 0)
                {
                    return node.branch;
                }
            }
            return 0;
        }

        /// <summary>
        /// Remplit results (vidée d'abord) avec les compétences proposées au rang donné, dans l'ordre de l'arbre :
        /// tronc commun et spécialisation choisie (ou les deux branches sans spécialisation). Les compétences déjà prises sont exclues.
        /// </summary>
        public static void GetOptions(IReadOnlyList<SkillTreeNode> nodes, IReadOnlyList<string> acquired, int rank, List<SkillTreeNode> results)
        {
            results.Clear();
            if (nodes == null)
            {
                return;
            }
            int branch = GetSpecializationBranch(nodes, acquired);
            for (int i = 0; i < nodes.Count; i++)
            {
                SkillTreeNode node = nodes[i];
                if (node == null || node.rank != rank || IsAcquired(acquired, node.id))
                {
                    continue;
                }
                if (branch == 0 || node.branch == 0 || node.branch == branch)
                {
                    results.Add(node);
                }
            }
        }

        /// <summary>Remplit results (vidée d'abord) avec les compétences choisies qui existent dans l'arbre, dans l'ordre du choix.</summary>
        public static void GetAcquiredNodes(IReadOnlyList<SkillTreeNode> nodes, IReadOnlyList<string> acquired, List<SkillTreeNode> results)
        {
            results.Clear();
            if (acquired == null)
            {
                return;
            }
            for (int i = 0; i < acquired.Count; i++)
            {
                SkillTreeNode node = FindNode(nodes, acquired[i]);
                if (node != null)
                {
                    results.Add(node);
                }
            }
        }

        /// <summary>Remplit results (vidée d'abord) avec les effets permanents de toutes les compétences choisies.</summary>
        public static void CollectModifiers(IReadOnlyList<SkillTreeNode> nodes, IReadOnlyList<string> acquired, List<SkillModifier> results)
        {
            results.Clear();
            if (acquired == null)
            {
                return;
            }
            for (int i = 0; i < acquired.Count; i++)
            {
                SkillTreeNode node = FindNode(nodes, acquired[i]);
                if (node?.modifiers == null)
                {
                    continue;
                }
                results.AddRange(node.modifiers);
            }
        }

        /// <summary>Compétence active donnée par une compétence choisie (la spécialisation), ou null.</summary>
        public static SkillData GetActiveSkill(IReadOnlyList<SkillTreeNode> nodes, IReadOnlyList<string> acquired)
        {
            if (acquired == null)
            {
                return null;
            }
            for (int i = 0; i < acquired.Count; i++)
            {
                SkillTreeNode node = FindNode(nodes, acquired[i]);
                if (node != null && node.activeSkill != null)
                {
                    return node.activeSkill;
                }
            }
            return null;
        }

        /// <summary>Somme des effets d'un type (effets généraux).</summary>
        public static int Sum(IReadOnlyList<SkillModifier> modifiers, PerkType type)
        {
            int total = 0;
            if (modifiers == null)
            {
                return 0;
            }
            for (int i = 0; i < modifiers.Count; i++)
            {
                if (modifiers[i].type == type)
                {
                    total += modifiers[i].value;
                }
            }
            return total;
        }

        /// <summary>Somme des effets d'un type portant sur une compétence active donnée.</summary>
        public static int SumForSkill(IReadOnlyList<SkillModifier> modifiers, PerkType type, SkillKind skill)
        {
            int total = 0;
            if (modifiers == null)
            {
                return 0;
            }
            for (int i = 0; i < modifiers.Count; i++)
            {
                if (modifiers[i].type == type && modifiers[i].skill == skill)
                {
                    total += modifiers[i].value;
                }
            }
            return total;
        }

        /// <summary>
        /// État d'une compétence pour un soldat qui a choisi « acquired » (une par promotion, dans l'ordre) et atteint le grade soldierRank
        /// (0 = premier grade ; la compétence de rang r demande le grade r).
        /// </summary>
        public static SkillNodeState GetNodeState(IReadOnlyList<SkillTreeNode> nodes, SkillTreeNode node, IReadOnlyList<string> acquired, int soldierRank)
        {
            if (node == null)
            {
                return SkillNodeState.Locked;
            }
            if (IsAcquired(acquired, node.id))
            {
                return SkillNodeState.Acquired;
            }
            int nextRank = (acquired != null ? acquired.Count : 0) + 1;
            if (node.rank < nextRank)
            {
                return SkillNodeState.NotChosen;
            }
            int branch = GetSpecializationBranch(nodes, acquired);
            if (branch != 0 && node.branch != 0 && node.branch != branch)
            {
                return SkillNodeState.NotChosen;
            }
            return node.rank == nextRank && soldierRank >= node.rank ? SkillNodeState.Available : SkillNodeState.Locked;
        }

        /// <summary>
        /// Contrôle d'un arbre (outils d'éditeur, tests) : identifiants uniques et non vides, rangs de 1 à maxRank,
        /// au moins deux choix à chaque rang, une seule compétence par branche au rang de la spécialisation et chacune
        /// avec sa compétence active, rien que du tronc commun avant. Remplit errors (vidée d'abord) ; vrai si aucune erreur.
        /// </summary>
        public static bool Validate(IReadOnlyList<SkillTreeNode> nodes, int specializationRank, int maxRank, List<string> errors)
        {
            errors.Clear();
            if (nodes == null || nodes.Count == 0)
            {
                errors.Add("L'arbre est vide.");
                return false;
            }
            var ids = new HashSet<string>();
            for (int i = 0; i < nodes.Count; i++)
            {
                SkillTreeNode node = nodes[i];
                if (node == null || string.IsNullOrEmpty(node.id))
                {
                    errors.Add($"Compétence n° {i + 1} sans identifiant.");
                    continue;
                }
                if (!ids.Add(node.id))
                {
                    errors.Add($"Identifiant en double : {node.id}.");
                }
                if (node.rank < 1 || node.rank > maxRank)
                {
                    errors.Add($"{node.id} : rang {node.rank} hors de 1 à {maxRank}.");
                }
                if (node.rank < specializationRank && node.branch != 0)
                {
                    errors.Add($"{node.id} : une spécialisation ne peut pas venir avant le rang {specializationRank}.");
                }
            }
            for (int rank = 1; rank <= maxRank; rank++)
            {
                int common = 0;
                int first = 0;
                int second = 0;
                int firstSkills = 0;
                int secondSkills = 0;
                for (int i = 0; i < nodes.Count; i++)
                {
                    SkillTreeNode node = nodes[i];
                    if (node == null || node.rank != rank)
                    {
                        continue;
                    }
                    if (node.branch == 0)
                    {
                        common++;
                    }
                    else if (node.branch == 1)
                    {
                        first++;
                        firstSkills += node.activeSkill != null ? 1 : 0;
                    }
                    else
                    {
                        second++;
                        secondSkills += node.activeSkill != null ? 1 : 0;
                    }
                }
                if (rank == specializationRank)
                {
                    if (first != 1 || second != 1 || common != 0)
                    {
                        errors.Add($"Rang {rank} : il faut exactement une compétence par spécialisation.");
                    }
                    if (firstSkills != 1 || secondSkills != 1)
                    {
                        errors.Add($"Rang {rank} : chaque spécialisation doit donner une compétence active.");
                    }
                }
                else if (rank > specializationRank)
                {
                    if (common + first < 2 || common + second < 2)
                    {
                        errors.Add($"Rang {rank} : il faut au moins deux choix dans chaque spécialisation.");
                    }
                }
                else if (common < 2)
                {
                    errors.Add($"Rang {rank} : il faut au moins deux choix.");
                }
            }
            return errors.Count == 0;
        }
    }
}
