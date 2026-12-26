using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// État en jeu des compétences actives d'un soldat (placé sur chaque soldat) : dernier tour d'utilisation
    /// et utilisations restantes, pour chaque emplacement.
    /// - Emplacement 0 (touche 6) : compétence de la classe (UnitClass).
    /// - Emplacement 1 (touche 8, étape 37) : compétence de la spécialisation choisie dans l'arbre, donnée par la campagne.
    /// - Emplacement 2 (touche F, étape 91) : pouvoir des Anciens éveillé, donné par la campagne.
    /// Les valeurs utiles (puissance, repos, utilisations, portée) tiennent compte des compétences de l'arbre (UnitPerks).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitClass))]
    public sealed class UnitSkills : MonoBehaviour
    {
        /// <summary>Emplacement de la compétence de la classe (touche 6).</summary>
        public const int ClassSlot = 0;
        /// <summary>Emplacement de la compétence de spécialisation (touche 8).</summary>
        public const int SpecialSlot = 1;
        /// <summary>Emplacement du pouvoir des Anciens (touche F).</summary>
        public const int AncientSlot = 2;
        /// <summary>Nombre d'emplacements.</summary>
        public const int SlotCount = 3;

        private UnitClass unitClass;
        private SkillData specialSkill;
        private SkillData ancientSkill;
        private readonly int[] lastUsedTurns = { SkillRules.NeverUsed, SkillRules.NeverUsed, SkillRules.NeverUsed };
        private readonly int[] usesSpent = new int[SlotCount];

        /// <summary>Compétence active de la classe, ou null si elle n'en a pas.</summary>
        public SkillData Skill => GetSkill(ClassSlot);

        /// <summary>Compétence de spécialisation, ou null.</summary>
        public SkillData SpecialSkill => specialSkill;

        /// <summary>Pouvoir des Anciens, ou null.</summary>
        public SkillData AncientSkill => ancientSkill;

        /// <summary>Vrai si au moins un emplacement a une compétence.</summary>
        public bool HasAnySkill => GetSkill(ClassSlot) != null || specialSkill != null || ancientSkill != null;

        /// <summary>Utilisations restantes de la compétence de la classe (-1 = illimité).</summary>
        public int UsesLeft => GetUsesLeft(ClassSlot);

        /// <summary>Compétence de spécialisation donnée par la campagne (null : aucune).</summary>
        public void SetSpecialSkill(SkillData skill)
        {
            specialSkill = skill;
            lastUsedTurns[SpecialSlot] = SkillRules.NeverUsed;
            usesSpent[SpecialSlot] = 0;
        }

        /// <summary>Pouvoir des Anciens donné par la campagne (null : aucun).</summary>
        public void SetAncientSkill(SkillData skill)
        {
            ancientSkill = skill;
            lastUsedTurns[AncientSlot] = SkillRules.NeverUsed;
            usesSpent[AncientSlot] = 0;
        }

        /// <summary>Compétence d'un emplacement, ou null.</summary>
        public SkillData GetSkill(int slot)
        {
            if (slot == AncientSlot)
            {
                return ancientSkill;
            }
            if (slot == SpecialSlot)
            {
                return specialSkill;
            }
            if (slot != ClassSlot)
            {
                return null;
            }
            if (unitClass == null)
            {
                unitClass = GetComponent<UnitClass>();
            }
            return unitClass != null && unitClass.Data != null ? unitClass.Data.ActiveSkill : null;
        }

        /// <summary>Emplacement d'une compétence, ou -1.</summary>
        public int FindSlot(SkillData skill)
        {
            if (skill == null)
            {
                return -1;
            }
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (GetSkill(slot) == skill)
                {
                    return slot;
                }
            }
            return -1;
        }

        /// <summary>Puissance de la compétence, compétences de l'arbre comprises.</summary>
        public int GetPower(int slot)
        {
            SkillData skill = GetSkill(slot);
            return skill != null ? Mathf.Max(0, skill.Power + UnitPerks.GetForSkill(this, PerkType.SkillPower, skill.Kind)) : 0;
        }

        /// <summary>Temps de repos de la compétence, compétences de l'arbre comprises (0 au minimum).</summary>
        public int GetCooldown(int slot)
        {
            SkillData skill = GetSkill(slot);
            return skill != null ? Mathf.Max(0, skill.CooldownTurns - UnitPerks.GetForSkill(this, PerkType.SkillCooldown, skill.Kind)) : 0;
        }

        /// <summary>Utilisations par mission (0 = illimité), compétences de l'arbre comprises.</summary>
        public int GetUsesPerMission(int slot)
        {
            SkillData skill = GetSkill(slot);
            if (skill == null || !skill.HasLimitedUses)
            {
                return 0;
            }
            return skill.UsesPerMission + Mathf.Max(0, UnitPerks.GetForSkill(this, PerkType.SkillUses, skill.Kind));
        }

        /// <summary>Portée en cases, compétences de l'arbre comprises.</summary>
        public float GetRange(int slot)
        {
            SkillData skill = GetSkill(slot);
            return skill != null ? Mathf.Max(0f, skill.RangeInCells + UnitPerks.GetForSkill(this, PerkType.SkillRange, skill.Kind)) : 0f;
        }

        /// <summary>Utilisations restantes dans la mission (-1 = illimité, 0 sans compétence).</summary>
        public int GetUsesLeft(int slot)
        {
            SkillData skill = GetSkill(slot);
            if (skill == null)
            {
                return 0;
            }
            int uses = GetUsesPerMission(slot);
            return uses > 0 ? Mathf.Max(0, uses - usesSpent[slot]) : -1;
        }

        /// <summary>Vrai si la compétence de la classe existe, n'est plus au repos et qu'il reste une utilisation.</summary>
        public bool IsReady(int currentTurn)
        {
            return IsReady(ClassSlot, currentTurn);
        }

        /// <summary>Vrai si la compétence de l'emplacement existe, n'est plus au repos et qu'il reste une utilisation.</summary>
        public bool IsReady(int slot, int currentTurn)
        {
            SkillData skill = GetSkill(slot);
            return skill != null && SkillRules.HasUsesLeft(GetUsesLeft(slot))
                && SkillRules.IsOffCooldown(lastUsedTurns[slot], GetCooldown(slot), currentTurn);
        }

        /// <summary>Tours de repos restants de la compétence de la classe (0 si disponible).</summary>
        public int GetRestTurnsLeft(int currentTurn)
        {
            return GetRestTurnsLeft(ClassSlot, currentTurn);
        }

        /// <summary>Tours de repos restants (0 si disponible).</summary>
        public int GetRestTurnsLeft(int slot, int currentTurn)
        {
            return GetSkill(slot) != null ? SkillRules.GetRestTurnsLeft(lastUsedTurns[slot], GetCooldown(slot), currentTurn) : 0;
        }

        /// <summary>Dernier tour d'utilisation et nombre d'utilisations de chaque compétence, pour la sauvegarde en mission (étape 55).</summary>
        internal void Capture(out int[] turns, out int[] uses)
        {
            turns = (int[])lastUsedTurns.Clone();
            uses = (int[])usesSpent.Clone();
        }

        internal void RestoreState(int[] turns, int[] uses)
        {
            for (int slot = 0; slot < SlotCount; slot++)
            {
                lastUsedTurns[slot] = turns != null && slot < turns.Length ? turns[slot] : SkillRules.NeverUsed;
                usesSpent[slot] = uses != null && slot < uses.Length ? uses[slot] : 0;
            }
        }

        /// <summary>Note l'utilisation de la compétence de la classe.</summary>
        public void MarkUsed(int currentTurn)
        {
            MarkUsed(ClassSlot, currentTurn);
        }

        /// <summary>Note l'utilisation : début du repos, une utilisation de moins.</summary>
        public void MarkUsed(int slot, int currentTurn)
        {
            if (slot < 0 || slot >= SlotCount)
            {
                return;
            }
            lastUsedTurns[slot] = currentTurn;
            usesSpent[slot]++;
        }
    }
}
