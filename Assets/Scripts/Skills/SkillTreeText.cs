using System.Collections.Generic;

namespace DoorToHeaven.Skills
{
    /// <summary>Textes des effets des compétences de l'arbre (étape 37), logique pure et testée.</summary>
    public static class SkillTreeText
    {
        /// <summary>Nom court d'un type de compétence active, pour les effets qui la renforcent.</summary>
        public static string GetKindName(SkillKind kind)
        {
            switch (kind)
            {
                case SkillKind.AssaultMove: return "Assaut éclair";
                case SkillKind.Heal: return "Soins";
                case SkillKind.Suppression: return "Suppression";
                case SkillKind.Coordination: return "Coordination";
                case SkillKind.AimedShot: return "Tir ajusté";
                case SkillKind.FieldTriage: return "Soins d'urgence";
                case SkillKind.Shield: return "Bouclier personnel";
                case SkillKind.Meditation: return "Kel'no'reem";
                case SkillKind.Rally: return "Cri de guerre";
                case SkillKind.Mark: return "Analyse tactique";
                case SkillKind.SecondWind: return "Second souffle";
                case SkillKind.AncientWave: return "Onde de force";
                case SkillKind.AncientShield: return "Bouclier des Anciens";
                case SkillKind.AncientHealing: return "Guérison des Anciens";
                default: return kind.ToString();
            }
        }

        /// <summary>« +5 % de précision », « Soins : +1 de puissance », « Tir ajusté : repos −1 tour ».</summary>
        public static string FormatModifier(SkillModifier modifier)
        {
            int value = modifier.value;
            string signed = (value >= 0 ? "+" : "−") + System.Math.Abs(value);
            bool plural = System.Math.Abs(value) > 1;
            switch (modifier.type)
            {
                case PerkType.Aim: return signed + " % de précision";
                case PerkType.Health: return signed + " PV";
                case PerkType.Mobility: return signed + (plural ? " cases" : " case") + " de déplacement";
                case PerkType.CriticalChance: return signed + " % de critique";
                case PerkType.FlankCritical: return signed + " % de critique sur une cible flanquée";
                case PerkType.Damage: return signed + (plural ? " dégâts" : " dégât");
                case PerkType.Defense: return signed + " en défense";
                case PerkType.Armor: return signed + (plural ? " points" : " point") + " d'armure";
                case PerkType.Grenades: return signed + (plural ? " grenades" : " grenade");
                case PerkType.Ammo: return signed + (plural ? " munitions" : " munition");
                case PerkType.Regeneration: return signed + " PV par tour";
                case PerkType.ReactionAim: return signed + " % en tir de réaction";
                case PerkType.BleedOut: return signed + (plural ? " tours" : " tour") + " à terre avant de mourir";
                case PerkType.ArmorShred: return "les balles détruisent l'armure";
                case PerkType.MachineDamage: return signed + (plural ? " dégâts" : " dégât") + " contre les machines (balles)";
                case PerkType.ClearMind: return "insensible au Nish'ta, jamais secoué";
                case PerkType.StunProof: return "ne peut pas être assommé";
                case PerkType.SymbioteSense: return "sent les symbiotes cachés";
                case PerkType.Stealth: return "remarqué " + System.Math.Abs(value) + (plural ? " cases" : " case") + (value >= 0 ? " moins loin" : " plus loin") + " en approche discrète";
                case PerkType.SkillPower: return GetKindName(modifier.skill) + " : " + signed + " de puissance";
                case PerkType.SkillCooldown:
                    return GetKindName(modifier.skill) + " : repos " + (value >= 0 ? "−" : "+") + System.Math.Abs(value) + (plural ? " tours" : " tour");
                case PerkType.SkillUses: return GetKindName(modifier.skill) + " : " + signed + (plural ? " utilisations" : " utilisation");
                case PerkType.SkillRange: return GetKindName(modifier.skill) + " : " + signed + (plural ? " cases" : " case") + " de portée";
                default: return signed;
            }
        }

        /// <summary>
        /// Résumé des effets cumulés, dans l'ordre où ils apparaissent : « +5 % de précision, +1 PV, Soins : +1 de puissance ».
        /// Chaîne vide s'il n'y en a pas.
        /// </summary>
        public static string FormatSummary(IReadOnlyList<SkillModifier> modifiers)
        {
            if (modifiers == null || modifiers.Count == 0)
            {
                return string.Empty;
            }
            var totals = new List<SkillModifier>(modifiers.Count);
            for (int i = 0; i < modifiers.Count; i++)
            {
                SkillModifier modifier = modifiers[i];
                int index = totals.FindIndex(m => m.type == modifier.type && (!m.IsSkillSpecific || m.skill == modifier.skill));
                if (index < 0)
                {
                    totals.Add(modifier);
                }
                else
                {
                    SkillModifier total = totals[index];
                    total.value += modifier.value;
                    totals[index] = total;
                }
            }
            var parts = new List<string>(totals.Count);
            foreach (SkillModifier total in totals)
            {
                if (total.value != 0)
                {
                    parts.Add(FormatModifier(total));
                }
            }
            return string.Join(", ", parts);
        }
    }
}
