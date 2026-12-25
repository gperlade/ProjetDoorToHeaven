using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using DoorToHeaven.Skills;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Compétences d'un ennemi pendant la mission (étape 42) : la liste vient de son type (EnemyTypeData.Skills),
    /// ce composant retient seulement les temps de repos et les utilisations. Ajouté à sa première utilisation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemySkills : MonoBehaviour
    {
        private readonly Dictionary<SkillData, int> lastUsedTurns = new Dictionary<SkillData, int>();
        private readonly Dictionary<SkillData, int> usesSpent = new Dictionary<SkillData, int>();

        /// <summary>Compétence de ce genre donnée par le type de l'ennemi, ou null.</summary>
        public static SkillData Find(Unit enemy, SkillKind kind)
        {
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            if (type == null)
            {
                return null;
            }
            IReadOnlyList<SkillData> skills = type.Skills;
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i] != null && skills[i].Kind == kind)
                {
                    return skills[i];
                }
            }
            return null;
        }

        /// <summary>Vrai si l'ennemi a une compétence de ce genre, reposée, et assez de points pour l'utiliser.</summary>
        public static bool TryGetReady(Unit enemy, SkillKind kind, int currentTurn, int actionPoints, out SkillData skill)
        {
            skill = Find(enemy, kind);
            if (skill == null || skill.ActionPointCost > actionPoints)
            {
                return false;
            }
            return !enemy.TryGetComponent(out EnemySkills state) || state.IsReady(skill, currentTurn);
        }

        /// <summary>Note l'utilisation : le temps de repos commence.</summary>
        public static void MarkUsed(Unit enemy, SkillData skill, int currentTurn)
        {
            if (enemy == null || skill == null)
            {
                return;
            }
            EnemySkills state = enemy.TryGetComponent(out EnemySkills existing) ? existing : enemy.gameObject.AddComponent<EnemySkills>();
            state.lastUsedTurns[skill] = currentTurn;
            state.usesSpent.TryGetValue(skill, out int spent);
            state.usesSpent[skill] = spent + 1;
        }

        /// <summary>Compétences déjà utilisées, pour la sauvegarde en mission (étape 55).</summary>
        internal static void Capture(Unit enemy, List<EnemySkillSnapshot> results)
        {
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            if (type == null || !enemy.TryGetComponent(out EnemySkills state))
            {
                return;
            }
            foreach (SkillData skill in type.Skills) // dans l'ordre de la fiche
            {
                if (skill != null && state.lastUsedTurns.TryGetValue(skill, out int turn))
                {
                    state.usesSpent.TryGetValue(skill, out int spent);
                    results.Add(new EnemySkillSnapshot { skill = skill.name, lastTurn = turn, uses = spent });
                }
            }
        }

        internal static void Restore(Unit enemy, List<EnemySkillSnapshot> saved)
        {
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            if (type == null || saved.Count == 0)
            {
                return;
            }
            EnemySkills state = enemy.TryGetComponent(out EnemySkills existing) ? existing : enemy.gameObject.AddComponent<EnemySkills>();
            foreach (SkillData skill in type.Skills)
            {
                EnemySkillSnapshot entry = skill != null ? saved.Find(used => used.skill == skill.name) : null;
                if (entry != null)
                {
                    state.lastUsedTurns[skill] = entry.lastTurn;
                    state.usesSpent[skill] = entry.uses;
                }
            }
        }

        private bool IsReady(SkillData skill, int currentTurn)
        {
            int lastUsed = lastUsedTurns.TryGetValue(skill, out int turn) ? turn : SkillRules.NeverUsed;
            usesSpent.TryGetValue(skill, out int spent);
            int usesLeft = skill.HasLimitedUses ? Mathf.Max(0, skill.UsesPerMission - spent) : -1;
            return SkillRules.HasUsesLeft(usesLeft) && SkillRules.IsOffCooldown(lastUsed, skill.CooldownTurns, currentTurn);
        }
    }
}
