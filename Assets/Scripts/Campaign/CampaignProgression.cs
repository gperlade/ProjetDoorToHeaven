using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Règles de la progression (étape 34), créées par CampaignSettings.ProgressionRules.</summary>
    public sealed class ProgressionRules
    {
        public int XpPerKill { get; }
        public int XpPerMission { get; }
        public int XpVictoryBonus { get; }
        /// <summary>Expérience totale de chaque promotion (2e grade, 3e grade…).</summary>
        public IReadOnlyList<int> Thresholds { get; }
        public IReadOnlyList<RankTitle> EarthRanks { get; }
        public IReadOnlyList<RankTitle> JaffaRanks { get; }
        /// <summary>Origine d'une classe (Terre si null).</summary>
        public Func<string, SoldierOrigin> GetOrigin { get; }
        /// <summary>Promotions d'une classe (aucune si null).</summary>
        public Func<string, IReadOnlyList<PromotionStep>> GetPromotions { get; }
        /// <summary>Arbre de compétences d'une classe (étape 37) ; null ou vide : compétences réservées de l'étape 34.</summary>
        public Func<string, IReadOnlyList<SkillTreeNode>> GetSkillTree { get; }

        /// <summary>Grade maximal (index du dernier grade).</summary>
        public int MaxRank => Thresholds.Count;

        public ProgressionRules(int xpPerKill, int xpPerMission, int xpVictoryBonus, IReadOnlyList<int> thresholds,
            IReadOnlyList<RankTitle> earthRanks, IReadOnlyList<RankTitle> jaffaRanks,
            Func<string, SoldierOrigin> getOrigin, Func<string, IReadOnlyList<PromotionStep>> getPromotions,
            Func<string, IReadOnlyList<SkillTreeNode>> getSkillTree = null)
        {
            XpPerKill = Math.Max(0, xpPerKill);
            XpPerMission = Math.Max(0, xpPerMission);
            XpVictoryBonus = Math.Max(0, xpVictoryBonus);
            Thresholds = thresholds ?? Array.Empty<int>();
            EarthRanks = earthRanks ?? ProgressionSettings.DefaultEarthRanks;
            JaffaRanks = jaffaRanks ?? ProgressionSettings.DefaultJaffaRanks;
            GetOrigin = getOrigin;
            GetPromotions = getPromotions;
            GetSkillTree = getSkillTree;
        }

        /// <summary>Valeurs proposées (tests) : 10 par ennemi, 10 par mission, +5 en cas de victoire ; seuils 20, 60, 120, 200, 300.</summary>
        public static ProgressionRules CreateDefault(Func<string, SoldierOrigin> getOrigin = null,
            Func<string, IReadOnlyList<PromotionStep>> getPromotions = null, Func<string, IReadOnlyList<SkillTreeNode>> getSkillTree = null)
        {
            return new ProgressionRules(5, 10, 5, new[] { 20, 60, 120, 200, 300 }, ProgressionSettings.DefaultEarthRanks,
                ProgressionSettings.DefaultJaffaRanks, getOrigin, getPromotions, getSkillTree);
        }
    }

    /// <summary>
    /// Progression des soldats (étape 34, validé le 2026-12-23), logique pure et testable.
    /// Expérience : par ennemi éliminé, plus une part pour chaque survivant (un peu plus en cas de victoire).
    /// 6 grades : de Recrue à Capitaine (Terre), de Novice à Prima (Jaffa). Chaque promotion apporte des améliorations
    /// propres à la classe (points de vie, précision) et le choix définitif d'une compétence, fait à la base (fenêtre PERSONNEL).
    /// Étape 37 : les compétences viennent de l'arbre de la classe (SkillTreeData) : deux choix communs, la spécialisation
    /// au 4e grade, puis deux choix dans la spécialisation. Une classe sans arbre garde les compétences réservées de l'étape 34.
    /// Un blessé gagne son expérience et peut choisir sa compétence pendant ses soins.
    /// </summary>
    public static class CampaignProgression
    {
        /// <summary>Identifiant d'une compétence réservée : « comp_active_soldat_1 », « comp_passive_jaffa_3 ».</summary>
        public static string GetPlaceholderSkillId(bool active, string classKey, int number)
        {
            return $"comp_{(active ? "active" : "passive")}_{classKey}_{number}";
        }

        /// <summary>Promotions par défaut d'une classe : améliorations données, compétences réservées numérotées de 1 à 5.</summary>
        public static PromotionStep[] CreatePlaceholderPromotions(string classKey, int[] healthBonuses, int[] aimBonuses)
        {
            int count = Math.Min(healthBonuses.Length, aimBonuses.Length);
            var steps = new PromotionStep[count];
            for (int i = 0; i < count; i++)
            {
                steps[i] = new PromotionStep(healthBonuses[i], aimBonuses[i],
                    GetPlaceholderSkillId(true, classKey, i + 1), GetPlaceholderSkillId(false, classKey, i + 1));
            }
            return steps;
        }

        /// <summary>Expérience gagnée par un survivant.</summary>
        public static int GetMissionXp(int kills, bool victory, ProgressionRules rules)
        {
            return Math.Max(0, kills) * rules.XpPerKill + rules.XpPerMission + (victory ? rules.XpVictoryBonus : 0);
        }

        /// <summary>Grade correspondant à cette expérience (0 = premier grade).</summary>
        public static int GetRankForXp(int xp, ProgressionRules rules)
        {
            int rank = 0;
            while (rank < rules.Thresholds.Count && xp >= rules.Thresholds[rank])
            {
                rank++;
            }
            return rank;
        }

        /// <summary>
        /// Fin de mission d'un survivant : expérience et grade (le grade ne redescend jamais).
        /// Le résultat note l'expérience gagnée et le grade avant / après. bonusPercent : expérience en plus (entraînement, étape 46).
        /// </summary>
        public static void AwardMission(SoldierRecord soldier, SoldierMissionResult result, bool victory, ProgressionRules rules, int bonusPercent = 0)
        {
            if (soldier == null || result == null || rules == null || !soldier.IsAlive)
            {
                return;
            }
            result.rankBefore = soldier.rank;
            result.xpGained = GetMissionXp(result.kills, victory, rules) * (100 + Math.Max(0, bonusPercent)) / 100;
            soldier.xp += result.xpGained;
            soldier.rank = Math.Max(soldier.rank, GetRankForXp(soldier.xp, rules));
            result.rankAfter = soldier.rank;
        }

        /// <summary>
        /// Expérience donnée hors mission, par exemple par le bouton de test « +10 XP » de la fiche (provisoire) : le grade suit,
        /// sans jamais redescendre. Retourne le nombre de grades gagnés (0 si le soldat est mort ou si la valeur n'est pas positive).
        /// </summary>
        public static int GrantExperience(SoldierRecord soldier, int xp, ProgressionRules rules)
        {
            if (soldier == null || rules == null || !soldier.IsAlive || xp <= 0)
            {
                return 0;
            }
            int rankBefore = soldier.rank;
            soldier.xp += xp;
            soldier.rank = Math.Max(soldier.rank, GetRankForXp(soldier.xp, rules));
            return soldier.rank - rankBefore;
        }

        /// <summary>Promotions dont la compétence n'a pas encore été choisie.</summary>
        public static int GetPendingChoices(SoldierRecord soldier)
        {
            if (soldier == null || !soldier.IsAlive)
            {
                return 0;
            }
            return Math.Max(0, soldier.rank - (soldier.skills != null ? soldier.skills.Count : 0));
        }

        /// <summary>Promotion dont on choisit la compétence maintenant (la plus ancienne en attente).</summary>
        public static bool TryGetNextChoice(SoldierRecord soldier, ProgressionRules rules, out PromotionStep step)
        {
            step = default;
            if (GetPendingChoices(soldier) <= 0)
            {
                return false;
            }
            IReadOnlyList<PromotionStep> steps = GetSteps(soldier, rules);
            int index = soldier.skills != null ? soldier.skills.Count : 0;
            if (index >= steps.Count)
            {
                return false;
            }
            step = steps[index];
            return true;
        }

        /// <summary>
        /// Choix définitif de la compétence de la plus ancienne promotion en attente : avec un arbre, le premier (active = vrai)
        /// ou le deuxième choix proposé ; sans arbre, la compétence réservée active ou passive.
        /// </summary>
        public static bool TryChooseSkill(SoldierRecord soldier, bool active, ProgressionRules rules)
        {
            if (HasSkillTree(soldier, rules))
            {
                var options = new List<SkillTreeNode>(4);
                int index = active ? 0 : 1;
                return TryGetChoiceOptions(soldier, rules, options) && index < options.Count && TryChooseNode(soldier, options[index].id, rules);
            }
            if (!TryGetNextChoice(soldier, rules, out PromotionStep step))
            {
                return false;
            }
            string skill = active ? step.activeChoice : step.passiveChoice;
            if (string.IsNullOrEmpty(skill))
            {
                return false;
            }
            soldier.skills ??= new List<string>();
            soldier.skills.Add(skill);
            return true;
        }

        // ------------------------------------------------------------------
        // Arbre de compétences (étape 37)
        // ------------------------------------------------------------------

        /// <summary>Préfixe des compétences réservées de l'étape 34 (« comp_active_soldat_1 »).</summary>
        public const string PlaceholderPrefix = "comp_";

        /// <summary>Arbre de compétences de la classe du soldat, ou null si elle n'en a pas.</summary>
        public static IReadOnlyList<SkillTreeNode> GetSkillTree(SoldierRecord soldier, ProgressionRules rules)
        {
            if (soldier == null || rules?.GetSkillTree == null)
            {
                return null;
            }
            IReadOnlyList<SkillTreeNode> tree = rules.GetSkillTree(soldier.classId);
            return tree != null && tree.Count > 0 ? tree : null;
        }

        /// <summary>Vrai si la classe du soldat a un arbre de compétences.</summary>
        public static bool HasSkillTree(SoldierRecord soldier, ProgressionRules rules)
        {
            return GetSkillTree(soldier, rules) != null;
        }

        /// <summary>Rang de la prochaine compétence à choisir (1 = promotion au 2e grade).</summary>
        public static int GetNextChoiceRank(SoldierRecord soldier)
        {
            return (soldier?.skills != null ? soldier.skills.Count : 0) + 1;
        }

        /// <summary>
        /// Remplit options (vidée d'abord) avec les compétences de l'arbre proposées à la plus ancienne promotion en attente.
        /// Faux s'il n'y a rien à choisir ou pas d'arbre.
        /// </summary>
        public static bool TryGetChoiceOptions(SoldierRecord soldier, ProgressionRules rules, List<SkillTreeNode> options)
        {
            options.Clear();
            IReadOnlyList<SkillTreeNode> tree = GetSkillTree(soldier, rules);
            if (tree == null || GetPendingChoices(soldier) <= 0)
            {
                return false;
            }
            SkillTreeRules.GetOptions(tree, soldier.skills, GetNextChoiceRank(soldier), options);
            return options.Count > 0;
        }

        /// <summary>Choix définitif d'une compétence de l'arbre, si elle est proposée à la promotion en attente.</summary>
        public static bool TryChooseNode(SoldierRecord soldier, string nodeId, ProgressionRules rules)
        {
            var options = new List<SkillTreeNode>(4);
            if (string.IsNullOrEmpty(nodeId) || !TryGetChoiceOptions(soldier, rules, options))
            {
                return false;
            }
            foreach (SkillTreeNode option in options)
            {
                if (option.id == nodeId)
                {
                    soldier.skills ??= new List<string>();
                    soldier.skills.Add(nodeId);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Compétence choisie à une promotion, ou apprise en plus (étape 114).</summary>
        public static bool Knows(SoldierRecord soldier, string nodeId)
        {
            return soldier != null && (SkillTreeRules.IsAcquired(soldier.skills, nodeId) || SkillTreeRules.IsAcquired(soldier.extraSkills, nodeId));
        }

        /// <summary>Compétences choisies, puis celles apprises en plus (étape 114).</summary>
        private static IReadOnlyList<string> GetKnownSkills(SoldierRecord soldier)
        {
            if (soldier?.extraSkills == null || soldier.extraSkills.Count == 0)
            {
                return soldier?.skills;
            }
            var known = new List<string>(soldier.skills ?? new List<string>());
            known.AddRange(soldier.extraSkills);
            return known;
        }

        /// <summary>État d'une compétence de l'arbre pour ce soldat, celles apprises en plus comprises.</summary>
        public static SkillNodeState GetNodeState(SoldierRecord soldier, IReadOnlyList<SkillTreeNode> tree, SkillTreeNode node)
        {
            return node != null && Knows(soldier, node.id) ? SkillNodeState.Acquired : SkillTreeRules.GetNodeState(tree, node, soldier.skills, soldier.rank);
        }

        /// <summary>Compétences de l'arbre choisies par le soldat, dans l'ordre (vide sans arbre).</summary>
        public static void GetAcquiredNodes(SoldierRecord soldier, ProgressionRules rules, List<SkillTreeNode> results)
        {
            SkillTreeRules.GetAcquiredNodes(GetSkillTree(soldier, rules), GetKnownSkills(soldier), results);
        }

        /// <summary>Effets permanents des compétences choisies (vide sans arbre).</summary>
        public static void CollectModifiers(SoldierRecord soldier, ProgressionRules rules, List<SkillModifier> results)
        {
            SkillTreeRules.CollectModifiers(GetSkillTree(soldier, rules), GetKnownSkills(soldier), results);
        }

        /// <summary>Compétence active de la spécialisation choisie (touche 8), ou null.</summary>
        public static SkillData GetSpecialSkill(SoldierRecord soldier, ProgressionRules rules)
        {
            return SkillTreeRules.GetActiveSkill(GetSkillTree(soldier, rules), soldier?.skills);
        }

        /// <summary>Nom de la spécialisation choisie (« Tireur d'élite »), ou chaîne vide.</summary>
        public static string GetSpecializationName(SoldierRecord soldier, ProgressionRules rules)
        {
            IReadOnlyList<SkillTreeNode> tree = GetSkillTree(soldier, rules);
            if (tree == null || soldier.skills == null)
            {
                return string.Empty;
            }
            foreach (string id in soldier.skills)
            {
                SkillTreeNode node = SkillTreeRules.FindNode(tree, id);
                if (node != null && node.branch > 0 && node.activeSkill != null)
                {
                    return node.displayName;
                }
            }
            return string.Empty;
        }

        /// <summary>Nom d'une compétence choisie : celui de l'arbre, sinon son identifiant (compétence réservée).</summary>
        public static string GetSkillName(SoldierRecord soldier, string skillId, ProgressionRules rules)
        {
            SkillTreeNode node = SkillTreeRules.FindNode(GetSkillTree(soldier, rules), skillId);
            return node != null ? node.displayName : skillId;
        }

        /// <summary>
        /// Sauvegarde d'avant l'étape 37 : chaque compétence réservée est remplacée, dans l'ordre, par un choix de l'arbre
        /// de la classe (« active » : le premier proposé, « passive » : le deuxième). Retourne vrai si quelque chose a changé.
        /// </summary>
        public static bool MigratePlaceholderSkills(SoldierRecord soldier, ProgressionRules rules)
        {
            IReadOnlyList<SkillTreeNode> tree = GetSkillTree(soldier, rules);
            if (tree == null || soldier.skills == null || soldier.skills.Count == 0)
            {
                return false;
            }
            var migrated = new List<string>(soldier.skills.Count);
            var options = new List<SkillTreeNode>(4);
            bool changed = false;
            for (int i = 0; i < soldier.skills.Count; i++)
            {
                string id = soldier.skills[i];
                if (SkillTreeRules.FindNode(tree, id) == null && id != null && id.StartsWith(PlaceholderPrefix, StringComparison.Ordinal))
                {
                    SkillTreeRules.GetOptions(tree, migrated, i + 1, options);
                    if (options.Count > 0)
                    {
                        int index = id.StartsWith(PlaceholderPrefix + "passive_", StringComparison.Ordinal) ? 1 : 0;
                        id = options[Math.Min(index, options.Count - 1)].id;
                        changed = true;
                    }
                }
                migrated.Add(id);
            }
            if (changed)
            {
                soldier.skills = migrated;
            }
            return changed;
        }

        /// <summary>Conversion des compétences réservées de tous les soldats (voir l'autre surcharge). Retourne le nombre de soldats changés.</summary>
        public static int MigratePlaceholderSkills(CampaignState state, ProgressionRules rules)
        {
            int changed = 0;
            if (state?.soldiers == null || rules == null)
            {
                return 0;
            }
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (MigratePlaceholderSkills(soldier, rules))
                {
                    changed++;
                }
            }
            return changed;
        }

        /// <summary>Points de vie en plus dus au grade (promotions atteintes de la classe).</summary>
        public static int GetHealthBonus(SoldierRecord soldier, ProgressionRules rules)
        {
            int bonus = 0;
            IReadOnlyList<PromotionStep> steps = GetSteps(soldier, rules);
            for (int i = 0; i < steps.Count && i < soldier.rank; i++)
            {
                bonus += steps[i].healthBonus;
            }
            return bonus;
        }

        /// <summary>Précision en plus due au grade.</summary>
        public static int GetAimBonus(SoldierRecord soldier, ProgressionRules rules)
        {
            int bonus = 0;
            IReadOnlyList<PromotionStep> steps = GetSteps(soldier, rules);
            for (int i = 0; i < steps.Count && i < soldier.rank; i++)
            {
                bonus += steps[i].aimBonus;
            }
            return bonus;
        }

        /// <summary>Vrai si le soldat porte les grades jaffa.</summary>
        public static bool UsesJaffaRanks(SoldierRecord soldier, ProgressionRules rules)
        {
            return soldier != null && rules?.GetOrigin != null && rules.GetOrigin(soldier.classId) == SoldierOrigin.Jaffa;
        }

        /// <summary>Grade d'un soldat (nom et abréviation), selon son origine.</summary>
        public static RankTitle GetRankTitle(SoldierRecord soldier, int rank, ProgressionRules rules)
        {
            IReadOnlyList<RankTitle> ranks = UsesJaffaRanks(soldier, rules) ? rules.JaffaRanks : rules.EarthRanks;
            if (ranks == null || ranks.Count == 0)
            {
                return new RankTitle(string.Empty, string.Empty);
            }
            return ranks[Math.Max(0, Math.Min(rank, ranks.Count - 1))];
        }

        /// <summary>Abréviation du grade actuel (vide sans règles).</summary>
        public static string GetRankAbbreviation(SoldierRecord soldier, ProgressionRules rules)
        {
            return rules == null || soldier == null ? string.Empty : GetRankTitle(soldier, soldier.rank, rules).abbreviation;
        }

        /// <summary>« Sgt Ren Nakamura », « Prima Dal'run » (le nom seul sans règles).</summary>
        public static string FormatRankedName(SoldierRecord soldier, ProgressionRules rules)
        {
            if (soldier == null)
            {
                return "?";
            }
            return WithRank(GetRankAbbreviation(soldier, rules), soldier.FullName);
        }

        /// <summary>Nom court pour les listes sur une ligne : « Sgt « Faucon » » s'il a un surnom, sinon « Cal Lena Weber ».</summary>
        public static string FormatShortName(SoldierRecord soldier, ProgressionRules rules)
        {
            return soldier == null || string.IsNullOrEmpty(soldier.nickname) ? FormatRankedName(soldier, rules)
                : WithRank(GetRankAbbreviation(soldier, rules), $"« {soldier.nickname} »");
        }

        /// <summary>Abréviation devant un nom (« Sgt Ren Nakamura ») ; le nom seul si l'abréviation est vide.</summary>
        public static string WithRank(string abbreviation, string text)
        {
            return string.IsNullOrEmpty(abbreviation) ? text : $"{abbreviation} {text}";
        }

        /// <summary>« Sergent — XP 75 / 120 » ; « Capitaine — XP 320 (grade maximal) ».</summary>
        public static string FormatProgress(SoldierRecord soldier, ProgressionRules rules)
        {
            string rankName = GetRankTitle(soldier, soldier.rank, rules).name;
            if (soldier.rank >= rules.MaxRank)
            {
                return $"{rankName} — XP {soldier.xp} (grade maximal)";
            }
            return $"{rankName} — XP {soldier.xp} / {rules.Thresholds[soldier.rank]}";
        }

        /// <summary>Améliorations d'une promotion : « +1 PV, +4 % de précision » (vide s'il n'y en a pas).</summary>
        public static string FormatImprovements(PromotionStep step)
        {
            var parts = new List<string>(2);
            if (step.healthBonus != 0)
            {
                parts.Add($"{(step.healthBonus > 0 ? "+" : string.Empty)}{step.healthBonus} PV");
            }
            if (step.aimBonus != 0)
            {
                parts.Add($"{(step.aimBonus > 0 ? "+" : string.Empty)}{step.aimBonus} % de précision");
            }
            return string.Join(", ", parts);
        }

        /// <summary>« Compétences : comp_active_soldat_1, comp_passive_soldat_2 » (vide s'il n'y en a pas).</summary>
        public static string FormatSkills(SoldierRecord soldier)
        {
            return FormatSkills(soldier, null);
        }

        /// <summary>
        /// « Tireur d'élite — Compétences : Tireur entraîné, Flanqueur, Tireur d'élite » : spécialisation, puis noms de l'arbre
        /// (identifiants pour les compétences réservées). Vide s'il n'y en a pas.
        /// </summary>
        public static string FormatSkills(SoldierRecord soldier, ProgressionRules rules)
        {
            if (soldier?.skills == null || soldier.skills.Count == 0)
            {
                return string.Empty;
            }
            var names = new List<string>(soldier.skills.Count);
            foreach (string id in soldier.skills)
            {
                names.Add(GetSkillName(soldier, id, rules));
            }
            string specialization = GetSpecializationName(soldier, rules);
            string skills = "Compétences : " + string.Join(", ", names);
            return specialization.Length > 0 ? $"Spécialisation : {specialization} — {skills}" : skills;
        }

        /// <summary>Texte de la fenêtre de promotion : grade, améliorations, choix.</summary>
        public static string FormatPromotionChoice(SoldierRecord soldier, ProgressionRules rules)
        {
            if (!TryGetNextChoice(soldier, rules, out PromotionStep step))
            {
                return string.Empty;
            }
            int promotionRank = (soldier.skills != null ? soldier.skills.Count : 0) + 1;
            var builder = new StringBuilder();
            builder.Append($"{FormatRankedName(soldier, rules)} — promotion au grade de {GetRankTitle(soldier, promotionRank, rules).name}.");
            string improvements = FormatImprovements(step);
            if (improvements.Length > 0)
            {
                builder.Append($"\nAméliorations : {improvements}.");
            }
            var options = new List<SkillTreeNode>(4);
            if (!TryGetChoiceOptions(soldier, rules, options))
            {
                builder.Append("\n\nChoisissez une compétence (choix définitif). Les compétences de cette classe sont encore à créer : elles n'ont pas d'effet pour l'instant.");
                return builder.ToString();
            }
            bool specialization = false;
            foreach (SkillTreeNode option in options)
            {
                specialization |= option.branch > 0 && option.activeSkill != null;
            }
            builder.Append(specialization
                ? "\n\nChoisissez sa spécialisation (choix définitif) : elle donne une nouvelle compétence active et décide de la suite de son arbre."
                : "\n\nChoisissez une compétence (choix définitif).");
            foreach (SkillTreeNode option in options)
            {
                builder.Append($"\n• <b>{option.displayName}</b> — {option.description}");
            }
            return builder.ToString();
        }

        private static IReadOnlyList<PromotionStep> GetSteps(SoldierRecord soldier, ProgressionRules rules)
        {
            if (soldier == null || rules?.GetPromotions == null)
            {
                return Array.Empty<PromotionStep>();
            }
            return rules.GetPromotions(soldier.classId) ?? Array.Empty<PromotionStep>();
        }
    }
}
