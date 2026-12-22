using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// État en jeu de la compétence active d'un soldat (placé sur chaque soldat) : dernier tour d'utilisation
    /// et utilisations restantes. La compétence elle-même vient de la classe du soldat (UnitClass).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitClass))]
    public sealed class UnitSkills : MonoBehaviour
    {
        private UnitClass unitClass;
        private int lastUsedTurn = SkillRules.NeverUsed;
        private int usesSpent;

        /// <summary>Compétence active de la classe, ou null si elle n'en a pas.</summary>
        public SkillData Skill
        {
            get
            {
                if (unitClass == null)
                {
                    unitClass = GetComponent<UnitClass>();
                }
                return unitClass != null && unitClass.Data != null ? unitClass.Data.ActiveSkill : null;
            }
        }

        /// <summary>Utilisations restantes dans la mission (-1 = illimité).</summary>
        public int UsesLeft
        {
            get
            {
                SkillData skill = Skill;
                if (skill == null)
                {
                    return 0;
                }
                return skill.HasLimitedUses ? Mathf.Max(0, skill.UsesPerMission - usesSpent) : -1;
            }
        }

        /// <summary>Vrai si la compétence existe, n'est plus au repos et qu'il reste une utilisation.</summary>
        public bool IsReady(int currentTurn)
        {
            SkillData skill = Skill;
            return skill != null && SkillRules.HasUsesLeft(UsesLeft)
                && SkillRules.IsOffCooldown(lastUsedTurn, skill.CooldownTurns, currentTurn);
        }

        /// <summary>Tours de repos restants (0 si disponible).</summary>
        public int GetRestTurnsLeft(int currentTurn)
        {
            SkillData skill = Skill;
            return skill != null ? SkillRules.GetRestTurnsLeft(lastUsedTurn, skill.CooldownTurns, currentTurn) : 0;
        }

        /// <summary>Note l'utilisation : début du repos, une utilisation de moins.</summary>
        public void MarkUsed(int currentTurn)
        {
            lastUsedTurn = currentTurn;
            usesSpent++;
        }
    }
}
