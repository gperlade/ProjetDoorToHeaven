using System;
using System.Collections.Generic;
using DoorToHeaven.Skills;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Accessoire (étape 47) : un objet porté à la place d'une grenade, qui donne des effets permanents pendant la mission
    /// (précision, points de vie, munitions…). Il n'est pas consommé. Les effets sont les mêmes que ceux des arbres de compétences.
    /// Création d'un nouveau fichier : clic droit dans la fenêtre Project > Create > Door to Heaven > Accessoire.
    /// </summary>
    [CreateAssetMenu(fileName = "Gear_New", menuName = "Door to Heaven/Accessoire")]
    public sealed class GearData : ItemData
    {
        [Tooltip("Effets donnés au soldat qui porte l'accessoire.")]
        [SerializeField] private SkillModifier[] modifiers = Array.Empty<SkillModifier>();

        public IReadOnlyList<SkillModifier> Modifiers => modifiers ?? Array.Empty<SkillModifier>();

        public override string FormatStats()
        {
            return SkillTreeText.FormatSummary(Modifiers);
        }

        /// <summary>Réglages appliqués par les outils d'éditeur et les tests.</summary>
        public void Configure(string gearName, params SkillModifier[] effects)
        {
            SetDisplayName(gearName);
            modifiers = effects ?? Array.Empty<SkillModifier>();
        }
    }
}
