using System;
using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Effet permanent d'une compétence de l'arbre (étape 37). Les effets « Skill… » ne touchent que les compétences actives
    /// du type indiqué par SkillModifier.skill (par exemple « Soins : +1 point de vie rendu »).
    /// </summary>
    public enum PerkType
    {
        /// <summary>Précision en plus (points de pourcentage).</summary>
        Aim = 0,
        /// <summary>Points de vie en plus.</summary>
        Health = 1,
        /// <summary>Cases de déplacement en plus par action.</summary>
        Mobility = 2,
        /// <summary>Chance de coup critique en plus (%).</summary>
        CriticalChance = 3,
        /// <summary>Chance de coup critique en plus sur une cible flanquée (%).</summary>
        FlankCritical = 4,
        /// <summary>Dégâts en plus à chaque tir réussi.</summary>
        Damage = 5,
        /// <summary>Défense : les tirs ennemis contre ce soldat ont ce malus pour toucher.</summary>
        Defense = 6,
        /// <summary>Points d'armure en plus (seulement avec une armure).</summary>
        Armor = 7,
        /// <summary>Grenades en plus (seulement si une grenade est emportée).</summary>
        Grenades = 8,
        /// <summary>Munitions en plus dans le chargeur.</summary>
        Ammo = 9,
        /// <summary>Points de vie récupérés au début de chaque tour.</summary>
        Regeneration = 10,
        /// <summary>Malus du tir de réaction réduit d'autant.</summary>
        ReactionAim = 11,
        /// <summary>Puissance en plus d'une compétence active (points de vie, malus, bonus…).</summary>
        SkillPower = 12,
        /// <summary>Temps de repos réduit d'une compétence active.</summary>
        SkillCooldown = 13,
        /// <summary>Utilisations en plus par mission d'une compétence active.</summary>
        SkillUses = 14,
        /// <summary>Portée en plus (cases) d'une compétence active.</summary>
        SkillRange = 15,
        /// <summary>Tours en plus avant de mourir quand le soldat est à terre.</summary>
        BleedOut = 16,
        /// <summary>Munitions perforantes (étape 120) : les balles détruisent l'armure, comme une lance jaffa. Armes à balles seulement.</summary>
        ArmorShred = 17,
        /// <summary>Munitions à fragmentation (étape 120) : dégâts en plus contre un Réplicateur ou un canon. Armes à balles seulement.</summary>
        MachineDamage = 18,
        /// <summary>Antidote (étape 120) : insensible au Nish'ta, et jamais secoué par la chute d'un camarade.</summary>
        ClearMind = 19,
        /// <summary>Doublure isolante (étape 120) : ni zat'nik'tel, ni grenade étourdissante, ni onde de choc ne l'assomment.</summary>
        StunProof = 20,
        /// <summary>Hôte de la Tok'ra (étape 162) : sent un symbiote caché parmi des villageois, comme un Jaffa.</summary>
        SymbioteSense = 21,
        /// <summary>Tenue d'éclaireur (étape 163) : pendant l'approche discrète, les gardes le remarquent de quelques cases moins loin.</summary>
        Stealth = 22
    }

    /// <summary>Un effet permanent : type, valeur et, pour les effets « Skill… », la compétence concernée.</summary>
    [Serializable]
    public struct SkillModifier
    {
        [Tooltip("Effet.")]
        public PerkType type;
        [Tooltip("Valeur de l'effet (points, cases, tours…).")]
        public int value;
        [Tooltip("Compétence active concernée (seulement pour les effets « Skill… »).")]
        public SkillKind skill;

        public SkillModifier(PerkType perkType, int perkValue, SkillKind skillKind = SkillKind.AssaultMove)
        {
            type = perkType;
            value = perkValue;
            skill = skillKind;
        }

        /// <summary>Vrai si l'effet porte sur une compétence active précise.</summary>
        public bool IsSkillSpecific => type == PerkType.SkillPower || type == PerkType.SkillCooldown
            || type == PerkType.SkillUses || type == PerkType.SkillRange;
    }
}
