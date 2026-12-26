using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Effets permanents des compétences choisies dans l'arbre (étape 37), ajouté à chaque soldat de campagne
    /// par CampaignMissionBridge. Les systèmes concernés (tir, armure, munitions, déplacement…) lisent ces valeurs
    /// avec UnitPerks.Get : sans ce composant (garde, scène de test), la valeur est 0.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitPerks : MonoBehaviour
    {
        private readonly List<SkillModifier> modifiers = new List<SkillModifier>();
        private readonly List<string> skillNames = new List<string>();

        /// <summary>Effets permanents cumulés.</summary>
        public IReadOnlyList<SkillModifier> Modifiers => modifiers;

        /// <summary>Noms des compétences choisies, dans l'ordre (détail du soldat, F1).</summary>
        public IReadOnlyList<string> SkillNames => skillNames;

        /// <summary>Spécialisation choisie (« Tireur d'élite »), ou chaîne vide.</summary>
        public string Specialization { get; private set; } = string.Empty;

        /// <summary>Accessoire porté à la place d'une grenade, avec son effet (F1, étape 120), ou chaîne vide.</summary>
        public string Gear { get; private set; } = string.Empty;

        /// <summary>Accessoire porté : seulement son texte, ses effets sont déjà dans Modifiers.</summary>
        public void SetGear(string description) => Gear = description ?? string.Empty;

        /// <summary>Compétences choisies : effets, noms et spécialisation.</summary>
        public void Configure(IReadOnlyList<SkillModifier> perks, IReadOnlyList<string> names, string specialization)
        {
            modifiers.Clear();
            skillNames.Clear();
            if (perks != null)
            {
                modifiers.AddRange(perks);
            }
            if (names != null)
            {
                skillNames.AddRange(names);
            }
            Specialization = specialization ?? string.Empty;
        }

        /// <summary>Somme des effets généraux d'un type.</summary>
        public int Get(PerkType type)
        {
            return SkillTreeRules.Sum(modifiers, type);
        }

        /// <summary>Somme des effets d'un type portant sur une compétence active.</summary>
        public int GetForSkill(PerkType type, SkillKind skill)
        {
            return SkillTreeRules.SumForSkill(modifiers, type, skill);
        }

        /// <summary>Effet d'un type sur ce personnage (0 sans compétences).</summary>
        public static int Get(Component unit, PerkType type)
        {
            return unit != null && unit.TryGetComponent(out UnitPerks perks) ? perks.Get(type) : 0;
        }

        /// <summary>Effet d'un type sur une compétence active de ce personnage (0 sans compétences).</summary>
        public static int GetForSkill(Component unit, PerkType type, SkillKind skill)
        {
            return unit != null && unit.TryGetComponent(out UnitPerks perks) ? perks.GetForSkill(type, skill) : 0;
        }
    }
}
