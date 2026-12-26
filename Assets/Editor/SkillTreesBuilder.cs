using System.Collections.Generic;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Arbres de compétences des classes (étape 37) et compétences actives des spécialisations, créés dans
    /// Assets/Data/SkillTrees/ et Assets/Data/Skills/ s'ils n'existent pas (un fichier existant est gardé, avec ses réglages).
    /// Inspirés de l'univers de la série (Goa'uld, Kel'no'reem, naquadah), sans aucun personnage de la série.
    /// Appelé par CampaignScenesBuilder.
    /// </summary>
    internal static class SkillTreesBuilder
    {
        private const string LogPrefix = "[SkillTreesBuilder] ";
        private const string SkillsFolder = "Assets/Data/Skills";
        private const string TreesFolder = "Assets/Data/SkillTrees";
        private const int SpecializationRank = 3;
        private const int MaxRank = 5;

        /// <summary>Donne son arbre à chaque classe qui n'en a pas encore.</summary>
        internal static void EnsureSkillTrees(IEnumerable<SoldierClassData> classes)
        {
            EnsureFolder(SkillsFolder);
            EnsureFolder(TreesFolder);
            foreach (SoldierClassData classData in classes)
            {
                if (classData == null || classData.SkillTree != null)
                {
                    continue;
                }
                SkillTreeData tree = GetOrCreateTree(classData.name);
                if (tree == null)
                {
                    continue;
                }
                classData.SetSkillTree(tree);
                EditorUtility.SetDirty(classData);
                Debug.Log(LogPrefix + $"Arbre de compétences branché sur {classData.name} : {AssetDatabase.GetAssetPath(tree)}");
            }
            AssetDatabase.SaveAssets();
        }

        private static SkillTreeData GetOrCreateTree(string classAsset)
        {
            string key = classAsset.StartsWith("Class_") ? classAsset.Substring(6) : classAsset;
            string path = $"{TreesFolder}/SkillTree_{key}.asset";
            var tree = AssetDatabase.LoadAssetAtPath<SkillTreeData>(path);
            if (tree != null)
            {
                return tree;
            }
            SkillTreeNode[] nodes = CreateNodes(classAsset);
            if (nodes == null)
            {
                return null; // classe inconnue : elle garde les compétences réservées
            }
            var errors = new List<string>();
            if (!SkillTreeRules.Validate(nodes, SpecializationRank, MaxRank, errors))
            {
                Debug.LogError(LogPrefix + $"Arbre de {classAsset} incorrect : {string.Join(" ", errors)}");
            }
            tree = ScriptableObject.CreateInstance<SkillTreeData>();
            tree.Configure(SpecializationRank, nodes);
            AssetDatabase.CreateAsset(tree, path);
            return tree;
        }

        private static SkillTreeNode[] CreateNodes(string classAsset)
        {
            switch (classAsset)
            {
                case "Class_Soldat": return CreateSoldierTree();
                case "Class_Scientifique": return CreateScientistTree();
                case "Class_Jaffa": return CreateJaffaTree();
                case "Class_Archeologue": return CreateArchaeologistTree();
                default: return null;
            }
        }

        // ------------------------------------------------------------------
        // Soldat : Tireur d'élite ou Appui-feu
        // ------------------------------------------------------------------

        private static SkillTreeNode[] CreateSoldierTree()
        {
            SkillData aimedShot = GetOrCreateSkill("Skill_AimedShot", "Tir ajusté", SkillKind.AimedShot, cost: 1, cooldown: 3, uses: 0,
                power: 15, range: 0f, secondary: 20, duration: 0,
                "Tir soigneusement ajusté : +15 % pour toucher et +20 % de critique. Coûte 1 point, tir compris.");
            SkillData coveringFire = GetOrCreateSkill("Skill_CoveringFire", "Feu de couverture", SkillKind.Suppression, cost: 1, cooldown: 2, uses: 0,
                power: 30, range: 0f, secondary: 0, duration: 0,
                "La cible a −30 % pour toucher jusqu'à la fin de son prochain tour, sans dégâts.");
            return new[]
            {
                Node("soldat_r1_tir", "Tireur entraîné", "+5 % de précision.", 1, 0, null, Perk(PerkType.Aim, 5)),
                Node("soldat_r1_condition", "Condition physique", "+1 PV et +1 case de déplacement.", 1, 0, null,
                    Perk(PerkType.Health, 1), Perk(PerkType.Mobility, 1)),
                Node("soldat_r2_chargeur", "Chargeur grande capacité", "+1 munition dans le chargeur.", 2, 0, null, Perk(PerkType.Ammo, 1)),
                Node("soldat_r2_flanqueur", "Flanqueur", "+20 % de critique sur une cible flanquée.", 2, 0, null, Perk(PerkType.FlankCritical, 20)),
                Node("soldat_r3_elite", "Tireur d'élite",
                    "Spécialisation : le tir de précision. Donne Tir ajusté : +15 % pour toucher et +20 % de critique.",
                    3, 1, aimedShot),
                Node("soldat_r3_appui", "Appui-feu",
                    "Spécialisation : le soutien de l'escouade. Donne Feu de couverture : la cible a −30 % pour toucher jusqu'à la fin de son prochain tour.",
                    3, 2, coveringFire),
                Node("soldat_r4_lynx", "Œil de lynx", "+5 % de précision et +10 % de critique.", 4, 1, null,
                    Perk(PerkType.Aim, 5), Perk(PerkType.CriticalChance, 10)),
                Node("soldat_r4_mortel", "Tir mortel", "+1 dégât à chaque tir réussi.", 4, 1, null, Perk(PerkType.Damage, 1)),
                Node("soldat_r4_grenadier", "Grenadier", "+1 grenade (si une grenade est emportée).", 4, 2, null, Perk(PerkType.Grenades, 1)),
                Node("soldat_r4_nourri", "Feu nourri", "Feu de couverture : malus de la cible augmenté de 10 % (−40 %).", 4, 2, null,
                    SkillPerk(PerkType.SkillPower, 10, SkillKind.Suppression)),
                Node("soldat_r5_exception", "Tireur d'exception", "Tir ajusté : repos réduit d'un tour (2 au lieu de 3).", 5, 1, null,
                    SkillPerk(PerkType.SkillCooldown, 1, SkillKind.AimedShot)),
                Node("soldat_r5_chirurgical", "Précision chirurgicale", "+15 % de critique.", 5, 1, null, Perk(PerkType.CriticalChance, 15)),
                Node("soldat_r5_permanent", "Couverture permanente", "Feu de couverture : repos réduit d'un tour (1 au lieu de 2).", 5, 2, null,
                    SkillPerk(PerkType.SkillCooldown, 1, SkillKind.Suppression)),
                Node("soldat_r5_blindage", "Blindage renforcé", "+1 point d'armure (si une armure est portée).", 5, 2, null, Perk(PerkType.Armor, 1))
            };
        }

        // ------------------------------------------------------------------
        // Scientifique : Médecin de combat ou Technologie extraterrestre
        // ------------------------------------------------------------------

        private static SkillTreeNode[] CreateScientistTree()
        {
            SkillData fieldTriage = GetOrCreateSkill("Skill_FieldTriage", "Soins d'urgence", SkillKind.FieldTriage, cost: 1, cooldown: 3, uses: 2,
                power: 2, range: 2f, secondary: 0, duration: 0,
                "Rend 2 points de vie à chaque soldat blessé à 2 cases ou moins, soi-même compris (2 fois par mission).");
            SkillData shield = GetOrCreateSkill("Skill_PersonalShield", "Bouclier personnel", SkillKind.Shield, cost: 1, cooldown: 3, uses: 0,
                power: 25, range: 6f, secondary: 0, duration: 1,
                "Un champ de force protège un allié en vue à 6 cases ou moins, ou soi-même : les tirs contre lui ont −25 % pour toucher jusqu'au début du prochain tour.");
            return new[]
            {
                Node("sci_r1_trousse", "Trousse de terrain", "Soins : +1 point de vie rendu (4 au lieu de 3).", 1, 0, null,
                    SkillPerk(PerkType.SkillPower, 1, SkillKind.Heal)),
                Node("sci_r1_bricoleur", "Bricoleur", "+1 grenade (si une grenade est emportée).", 1, 0, null, Perk(PerkType.Grenades, 1)),
                Node("sci_r2_analyse", "Esprit analytique", "+5 % de précision et +5 % de critique.", 2, 0, null,
                    Perk(PerkType.Aim, 5), Perk(PerkType.CriticalChance, 5)),
                Node("sci_r2_reflexes", "Réflexes", "+10 en défense : les tirs ennemis contre lui ont −10 % pour toucher.", 2, 0, null,
                    Perk(PerkType.Defense, 10)),
                Node("sci_r3_medecin", "Médecin de combat",
                    "Spécialisation : la médecine d'urgence. Donne Soins d'urgence : soigne d'un coup tous les blessés proches.",
                    3, 1, fieldTriage),
                Node("sci_r3_techno", "Technologie extraterrestre",
                    "Spécialisation : la technologie prise aux Goa'uld. Donne Bouclier personnel : un champ de force protège un allié.",
                    3, 2, shield),
                Node("sci_r4_pharmacie", "Pharmacie de campagne", "Soins : +1 utilisation par mission (3 au lieu de 2).", 4, 1, null,
                    SkillPerk(PerkType.SkillUses, 1, SkillKind.Heal)),
                Node("sci_r4_stimulants", "Stimulants", "Soins d'urgence : +1 point de vie rendu (3 au lieu de 2).", 4, 1, null,
                    SkillPerk(PerkType.SkillPower, 1, SkillKind.FieldTriage)),
                Node("sci_r4_champ", "Champ renforcé", "Bouclier personnel : +10 en défense (−35 % pour toucher).", 4, 2, null,
                    SkillPerk(PerkType.SkillPower, 10, SkillKind.Shield)),
                Node("sci_r4_recharge", "Recharge rapide", "Bouclier personnel : repos réduit d'un tour (2 au lieu de 3).", 4, 2, null,
                    SkillPerk(PerkType.SkillCooldown, 1, SkillKind.Shield)),
                Node("sci_r5_triage", "Triage rapide", "Soins d'urgence : +1 case de portée (3 au lieu de 2).", 5, 1, null,
                    SkillPerk(PerkType.SkillRange, 1, SkillKind.FieldTriage)),
                Node("sci_r5_pointe", "Médecine de pointe", "Soins d'urgence : +1 utilisation par mission (3 au lieu de 2).", 5, 1, null,
                    SkillPerk(PerkType.SkillUses, 1, SkillKind.FieldTriage)),
                Node("sci_r5_naquadah", "Munitions au naquadah", "+1 dégât à chaque tir réussi.", 5, 2, null, Perk(PerkType.Damage, 1)),
                Node("sci_r5_projecteur", "Projecteur de champ", "Bouclier personnel : +4 cases de portée (10 au lieu de 6).", 5, 2, null,
                    SkillPerk(PerkType.SkillRange, 4, SkillKind.Shield))
            };
        }

        // ------------------------------------------------------------------
        // Jaffa : Gardien ou Chef de guerre
        // ------------------------------------------------------------------

        private static SkillTreeNode[] CreateJaffaTree()
        {
            SkillData kelnoreem = GetOrCreateSkill("Skill_Kelnoreem", "Kel'no'reem", SkillKind.Meditation, cost: 2, cooldown: 4, uses: 0,
                power: 3, range: 0f, secondary: 20, duration: 1,
                "Méditation jaffa : le symbiote rend 3 points de vie, et les tirs contre lui ont −20 % pour toucher jusqu'au début du prochain tour. Coûte 2 points.");
            SkillData warCry = GetOrCreateSkill("Skill_WarCry", "Cri de guerre", SkillKind.Rally, cost: 1, cooldown: 3, uses: 2,
                power: 10, range: 6f, secondary: 0, duration: 2,
                "Les soldats à 6 cases ou moins, lui compris, ont +10 % pour toucher pendant ce tour et le suivant (2 fois par mission).");
            return new[]
            {
                Node("jaffa_r1_force", "Force du guerrier", "+2 PV.", 1, 0, null, Perk(PerkType.Health, 2)),
                Node("jaffa_r1_lance", "Maîtrise de la lance", "+5 % de précision.", 1, 0, null, Perk(PerkType.Aim, 5)),
                Node("jaffa_r2_symbiote", "Symbiote vigoureux", "+1 PV récupéré au début de chaque tour (2 au lieu de 1).", 2, 0, null,
                    Perk(PerkType.Regeneration, 1)),
                Node("jaffa_r2_ecrasante", "Suppression écrasante", "Tir de suppression : malus de la cible augmenté de 10 % (−40 %).", 2, 0, null,
                    SkillPerk(PerkType.SkillPower, 10, SkillKind.Suppression)),
                Node("jaffa_r3_gardien", "Gardien",
                    "Spécialisation : le rempart de l'escouade. Donne Kel'no'reem : une méditation qui soigne et protège.",
                    3, 1, kelnoreem),
                Node("jaffa_r3_chef", "Chef de guerre",
                    "Spécialisation : le meneur de guerriers. Donne Cri de guerre : de la précision en plus pour les soldats proches.",
                    3, 2, warCry),
                Node("jaffa_r4_cuirasse", "Cuirasse renforcée", "+1 point d'armure (si une armure est portée).", 4, 1, null, Perk(PerkType.Armor, 1)),
                Node("jaffa_r4_endurci", "Endurci", "+10 en défense : les tirs ennemis contre lui ont −10 % pour toucher.", 4, 1, null,
                    Perk(PerkType.Defense, 10)),
                Node("jaffa_r4_voix", "Voix du Prima", "Cri de guerre : +5 % pour toucher en plus (+15 %).", 4, 2, null,
                    SkillPerk(PerkType.SkillPower, 5, SkillKind.Rally)),
                Node("jaffa_r4_charge", "Charge", "+1 case de déplacement.", 4, 2, null, Perk(PerkType.Mobility, 1)),
                Node("jaffa_r5_inebranlable", "Inébranlable", "À terre, tient 2 tours de plus avant de mourir.", 5, 1, null,
                    Perk(PerkType.BleedOut, 2)),
                Node("jaffa_r5_meditation", "Méditation profonde", "Kel'no'reem : +2 points de vie rendus (5 au lieu de 3).", 5, 1, null,
                    SkillPerk(PerkType.SkillPower, 2, SkillKind.Meditation)),
                Node("jaffa_r5_exemple", "Exemple vivant", "Cri de guerre : +1 utilisation par mission (3 au lieu de 2).", 5, 2, null,
                    SkillPerk(PerkType.SkillUses, 1, SkillKind.Rally)),
                Node("jaffa_r5_frappe", "Frappe du guerrier", "+1 dégât à chaque tir réussi.", 5, 2, null, Perk(PerkType.Damage, 1))
            };
        }

        // ------------------------------------------------------------------
        // Archéologue : Érudit ou Explorateur
        // ------------------------------------------------------------------

        private static SkillTreeNode[] CreateArchaeologistTree()
        {
            SkillData analysis = GetOrCreateSkill("Skill_TacticalAnalysis", "Analyse tactique", SkillKind.Mark, cost: 1, cooldown: 3, uses: 0,
                power: 15, range: 0f, secondary: 15, duration: 2,
                "Un ennemi en vue est analysé : les tirs de l'escouade contre lui ont +15 % pour toucher et +15 % de critique pendant ce tour et le suivant. Sans munition.");
            SkillData secondWind = GetOrCreateSkill("Skill_SecondWind", "Second souffle", SkillKind.SecondWind, cost: 0, cooldown: 0, uses: 1,
                power: 1, range: 0f, secondary: 0, duration: 0,
                "Une fois par mission, regagne 1 point d'action (sans dépasser son maximum). Gratuit.");
            return new[]
            {
                Node("arch_r1_oeil", "Œil exercé", "+5 % de précision.", 1, 0, null, Perk(PerkType.Aim, 5)),
                Node("arch_r1_marcheur", "Marcheur infatigable", "+1 case de déplacement.", 1, 0, null, Perk(PerkType.Mobility, 1)),
                Node("arch_r2_plan", "Plan de bataille", "Coordination : repos réduit d'un tour (2 au lieu de 3).", 2, 0, null,
                    SkillPerk(PerkType.SkillCooldown, 1, SkillKind.Coordination)),
                Node("arch_r2_prudence", "Prudence", "+10 en défense : les tirs ennemis contre lui ont −10 % pour toucher.", 2, 0, null,
                    Perk(PerkType.Defense, 10)),
                Node("arch_r3_erudit", "Érudit",
                    "Spécialisation : la connaissance de l'ennemi. Donne Analyse tactique : un ennemi analysé devient plus facile à toucher pour toute l'escouade.",
                    3, 1, analysis),
                Node("arch_r3_explorateur", "Explorateur",
                    "Spécialisation : l'éclaireur des mondes inconnus. Donne Second souffle : regagne 1 point d'action une fois par mission.",
                    3, 2, secondWind),
                Node("arch_r4_goauld", "Connaissance des Goa'uld", "Analyse tactique : +10 % pour toucher en plus (+25 %).", 4, 1, null,
                    SkillPerk(PerkType.SkillPower, 10, SkillKind.Mark)),
                Node("arch_r4_liaison", "Liaison radio", "Coordination : +4 cases de portée (9 au lieu de 5).", 4, 1, null,
                    SkillPerk(PerkType.SkillRange, 4, SkillKind.Coordination)),
                Node("arch_r4_pied", "Pied léger", "+1 case de déplacement.", 4, 2, null, Perk(PerkType.Mobility, 1)),
                Node("arch_r4_vigilance", "Vigilance", "Tir de réaction : malus réduit de 10 % (−5 % au lieu de −15 %).", 4, 2, null,
                    Perk(PerkType.ReactionAim, 10)),
                Node("arch_r5_linguiste", "Linguiste", "Analyse tactique : repos réduit d'un tour (2 au lieu de 3).", 5, 1, null,
                    SkillPerk(PerkType.SkillCooldown, 1, SkillKind.Mark)),
                Node("arch_r5_stratege", "Maître stratège", "Coordination : repos réduit d'un tour de plus.", 5, 1, null,
                    SkillPerk(PerkType.SkillCooldown, 1, SkillKind.Coordination)),
                Node("arch_r5_survivant", "Survivant", "Second souffle : +1 utilisation par mission (2 au lieu de 1).", 5, 2, null,
                    SkillPerk(PerkType.SkillUses, 1, SkillKind.SecondWind)),
                Node("arch_r5_insaisissable", "Insaisissable", "+15 en défense : les tirs ennemis contre lui ont −15 % pour toucher.", 5, 2, null,
                    Perk(PerkType.Defense, 15))
            };
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        private static SkillTreeNode Node(string id, string name, string description, int rank, int branch, SkillData skill,
            params SkillModifier[] modifiers)
        {
            return new SkillTreeNode(id, name, description, rank, branch, skill, modifiers);
        }

        private static SkillModifier Perk(PerkType type, int value)
        {
            return new SkillModifier(type, value);
        }

        private static SkillModifier SkillPerk(PerkType type, int value, SkillKind skill)
        {
            return new SkillModifier(type, value, skill);
        }

        /// <summary>Fichier d'une compétence active, créé s'il n'existe pas (un fichier existant est gardé).</summary>
        /// <summary>Pouvoirs des Anciens (étape 91), ajoutés aux réglages s'il n'y en a pas encore.</summary>
        internal static void EnsureAncientPowers(Campaign.CampaignSettings settings)
        {
            if (settings.AncientPowers != null && settings.AncientPowers.Length > 0)
            {
                return;
            }
            EnsureFolder(SkillsFolder);
            settings.SetAncientPowers(new[]
            {
                GetOrCreateSkill("Skill_AncientWave", "Onde de force", SkillKind.AncientWave, cost: 1, cooldown: 4, uses: 0, power: 2, range: 10f, secondary: 0,
                    duration: 0, "Frappe un ennemi en vue sans jamais manquer, malgré sa couverture et son armure, et l'assomme. Un bouclier l'arrête."),
                GetOrCreateSkill("Skill_AncientShield", "Bouclier des Anciens", SkillKind.AncientShield, cost: 1, cooldown: 2, uses: 2, power: 4, range: 8f,
                    secondary: 0, duration: 0, "Entoure un soldat en vue d'un bouclier qui arrête les tirs et les explosions, jusqu'à épuisement."),
                GetOrCreateSkill("Skill_AncientHealing", "Guérison des Anciens", SkillKind.AncientHealing, cost: 1, cooldown: 2, uses: 2, power: 3, range: 8f,
                    secondary: 0, duration: 0, "Soigne à distance un soldat en vue, et relève un soldat à terre.")
            });
            EditorUtility.SetDirty(settings);
        }

        private static SkillData GetOrCreateSkill(string fileName, string skillName, SkillKind kind, int cost, int cooldown, int uses,
            int power, float range, int secondary, int duration, string description)
        {
            string path = SkillsFolder + "/" + fileName + ".asset";
            var skill = AssetDatabase.LoadAssetAtPath<SkillData>(path);
            if (skill != null)
            {
                return skill;
            }
            skill = ScriptableObject.CreateInstance<SkillData>();
            skill.Configure(skillName, kind, cost, cooldown, uses, power, range, description);
            skill.ConfigureEffect(secondary, duration);
            AssetDatabase.CreateAsset(skill, path);
            return skill;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }
            int slash = folder.LastIndexOf('/');
            AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
        }
    }
}
