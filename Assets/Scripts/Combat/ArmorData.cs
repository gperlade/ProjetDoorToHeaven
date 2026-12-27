using System;
using System.Collections.Generic;
using DoorToHeaven.Skills;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Fichier de réglages d'une armure (GameDesign, « Armures ») : nom, points d'armure et description.
    /// Donnée aujourd'hui par la classe du soldat (SoldierClassData) ou par le prefab des gardes ;
    /// plus tard par l'équipement choisi avant la mission.
    /// </summary>
    [CreateAssetMenu(fileName = "Armor_New", menuName = "Door to Heaven/Armure")]
    public sealed class ArmorData : ScriptableObject
    {
        [SerializeField] private string displayName = "Armure";
        [Tooltip("Points d'armure au début de la mission. Ils encaissent les dégâts avant les points de vie.")]
        [SerializeField, Min(0)] private int armorPoints = 1;
        [SerializeField, TextArea] private string description = string.Empty;
        [Tooltip("Tenue spéciale (étape 163) : effets donnés au soldat qui la porte, les mêmes que ceux des accessoires (déplacement, discrétion, grenades…).")]
        [SerializeField] private SkillModifier[] modifiers = Array.Empty<SkillModifier>();

        public string DisplayName => displayName;
        public int ArmorPoints => armorPoints;
        public string Description => description;
        public IReadOnlyList<SkillModifier> Modifiers => modifiers ?? Array.Empty<SkillModifier>();

        /// <summary>Tenue spéciale (étape 163) : ce n'est pas seulement plus ou moins de protection, le joueur la choisit lui-même.</summary>
        public bool IsSpecial => Modifiers.Count > 0;

        /// <summary>« 1 point d'armure, +1 case de déplacement ».</summary>
        public string FormatStats()
        {
            string effects = SkillTreeText.FormatSummary(Modifiers);
            return $"{armorPoints} point{(armorPoints > 1 ? "s" : string.Empty)} d'armure" + (effects.Length > 0 ? ", " + effects : string.Empty);
        }

        /// <summary>Réglages appliqués par les outils d'éditeur et les tests.</summary>
        public void Configure(string armorName, int points, string armorDescription)
        {
            displayName = armorName;
            armorPoints = Mathf.Max(0, points);
            description = armorDescription ?? string.Empty;
        }

        /// <summary>Tenue spéciale (outils d'éditeur, tests).</summary>
        public void ConfigureEffects(params SkillModifier[] effects) => modifiers = effects ?? Array.Empty<SkillModifier>();
    }
}
