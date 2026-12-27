using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Types d'ennemis (étape 38) : fichiers Assets/Data/Enemies/EnemyType_*.asset, avec leurs armes et armures,
    /// créés s'ils n'existent pas (un fichier existant est gardé avec ses réglages, peut-être modifiés à la main).
    /// Valeurs de départ proposées le 2026-12-24, à ajuster après les essais.
    /// Appelé par CombatTestSceneBuilder (types des ennemis du plan) et CampaignScenesBuilder (zat à l'armurerie).
    /// </summary>
    internal static class EnemyTypesBuilder
    {
        private const string LogPrefix = "[EnemyTypesBuilder] ";
        private const string EnemiesFolder = "Assets/Data/Enemies";
        private const string WeaponsFolder = "Assets/Data/Weapons";
        private const string ArmorsFolder = "Assets/Data/Armors";
        private const string SkillsFolder = "Assets/Data/Skills";
        private const string CharactersFolder = "Assets/Art/Characters";

        /// <summary>Tous les types, par clé du plan de carte (section [TYPES]).</summary>
        internal static Dictionary<string, EnemyTypeData> EnsureEnemyTypes()
        {
            WeaponData soldierStaff = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponsFolder + "/Weapon_JaffaStaff.asset");
            EnsureStaffMelee(soldierStaff);

            WeaponData enemyStaff = GetOrCreateWeapon("Weapon_EnemyStaff", "Lance Jaffa", 1, 2, 15f, magazine: 1, critical: 10,
                infinite: true, aimModifier: 0, closeBonus: 0, WeaponCategory.StaffWeapon, destroysArmor: true, stuns: false);
            WeaponData officerStaff = GetOrCreateWeapon("Weapon_OfficerStaff", "Lance d'officier", 2, 3, 15f, magazine: 1, critical: 10,
                infinite: true, aimModifier: 0, closeBonus: 0, WeaponCategory.StaffWeapon, destroysArmor: true, stuns: false);
            WeaponData zat = GetOrCreateZat();
            WeaponData wristWeapon = GetOrCreateWeapon("Weapon_KullWrist", "Arme de poignet", 3, 4, 16f, magazine: 1, critical: 10,
                infinite: true, aimModifier: 0, closeBonus: 0, WeaponCategory.Rifle, destroysArmor: false, stuns: false);

            ArmorData guardArmor = AssetDatabase.LoadAssetAtPath<ArmorData>(ArmorsFolder + "/Armor_Guard.asset");
            ArmorData lightArmor = AssetDatabase.LoadAssetAtPath<ArmorData>(ArmorsFolder + "/Armor_GuardLight.asset");
            ArmorData kullArmor = GetOrCreateArmor("Armor_Kull", "Armure de super-soldat", 3, "Armure noire des super-soldats, presque impénétrable.");

            EnsureFolder();
            var types = new Dictionary<string, EnemyTypeData>();
            Add(types, "Jaffa", "JaffaWarrior", type =>
            {
                type.ConfigureIdentity("jaffa", "Guerrier jaffa",
                    "Guerrier au service d'un Goa'uld, armé d'une lance. Se met à couvert et frappe au contact.",
                    new Color(0.78f, 0.66f, 0.45f), 1f);
                type.ConfigureStats(5, 55, enemyStaff, lightArmor, grenade: true, movement: 7);
                type.ConfigureMelee("Coup de lance", 2, 3);
                type.ConfigureTraits(true, false, 0, 6, 0, soldierStaff);
                type.SetMaterials(1, 1);
                type.ConfigureSurrender(true, 0); // étape 139
            });
            Add(types, "Officier", "JaffaOfficer", type =>
            {
                type.ConfigureIdentity("officier", "Officier jaffa",
                    "Chef d'un groupe de guerriers. Ses ordres rendent les ennemis proches plus précis.",
                    new Color(0.95f, 0.78f, 0.3f), 1.05f);
                type.ConfigureStats(7, 60, officerStaff, guardArmor, grenade: true, movement: 7);
                type.ConfigureMelee("Coup de lance", 2, 4);
                type.ConfigureTraits(true, false, 10, 6, 0, soldierStaff);
                type.SetMaterials(2, 1);
                type.ConfigureSurrender(true, 20); // étape 139
            });
            Add(types, "Zat", "ZatGuard", type =>
            {
                type.ConfigureIdentity("zat", "Garde au zat",
                    "Garde armé d'un zat'nik'tel : un premier tir assomme, un second neutralise.",
                    new Color(0.58f, 0.66f, 0.78f), 1f);
                type.ConfigureStats(4, 50, zat, lightArmor, grenade: false, movement: 7);
                type.ConfigureMelee(string.Empty, 0, 0);
                type.ConfigureTraits(true, false, 0, 6, 0, zat);
                type.SetMaterials(2, 1);
                type.ConfigureSurrender(true, 0); // étape 139
            });
            Add(types, "Unas", "Unas", type =>
            {
                type.ConfigureIdentity("unas", "Unas",
                    "Créature massive et rapide, sans arme : elle fonce au contact et frappe de ses griffes.",
                    new Color(0.45f, 0.35f, 0.25f), 1.2f);
                type.ConfigureStats(10, 50, null, null, grenade: false, movement: 9);
                type.ConfigureMelee("Griffes", 3, 4);
                type.ConfigureTraits(false, false, 0, 6, 0, null);
                type.SetMaterials(0, 0);
            });
            Add(types, "Goauld", "Goauld", type =>
            {
                type.ConfigureIdentity("goauld", "Goa'uld",
                    "Seigneur protégé par un bouclier personnel, qui arrête tirs et grenades mais pas les coups au contact.",
                    new Color(0.72f, 0.18f, 0.25f), 1f);
                type.ConfigureStats(6, 65, zat, null, grenade: false, movement: 7);
                type.ConfigureMelee("Appareil à main", 3, 5);
                type.ConfigureTraits(true, false, 0, 6, 8, null);
                type.SetMaterials(4, 2);
            });
            Add(types, "Kull", "SuperSoldier", type =>
            {
                type.ConfigureIdentity("kull", "Super-soldat",
                    "Guerrier en armure noire, insensible au zat. Il avance sans se mettre à couvert.",
                    new Color(0.18f, 0.18f, 0.2f), 1.1f);
                type.ConfigureStats(12, 60, wristWeapon, kullArmor, grenade: false, movement: 5);
                type.ConfigureMelee(string.Empty, 0, 0);
                type.ConfigureTraits(false, true, 0, 6, 0, null);
                type.SetMaterials(3, 4);
            });
            // Étape 40e : les gardes personnels des Goa'uld, plus solides et plus précis, à partir du milieu de la campagne.
            Add(types, "Elite", "JaffaElite", type =>
            {
                type.ConfigureIdentity("elite", "Garde d'élite",
                    "Jaffa de la garde personnelle d'un Goa'uld, en armure lourde. Plus résistant et plus précis qu'un guerrier.",
                    new Color(0.42f, 0.5f, 0.42f), 1.05f);
                type.ConfigureStats(8, 65, officerStaff, guardArmor, grenade: true, movement: 7);
                type.ConfigureMelee("Coup de lance", 2, 4);
                type.ConfigureTraits(true, false, 0, 6, 0, soldierStaff);
                type.SetMaterials(2, 2);
                type.ConfigureSurrender(true, 20); // étape 139
            });
            // Étape 48 : l'adversaire de la campagne, dans la mission finale. Il n'est jamais tiré au hasard (absent d'EnemyForces).
            Add(types, "Montu", "Montu", type =>
            {
                type.ConfigureIdentity("montu", "Montu",
                    "Goa'uld qui se fait passer pour un dieu de la guerre. Son bouclier arrête tirs et grenades, mais pas les coups au contact.",
                    new Color(0.95f, 0.7f, 0.2f), 1.1f);
                type.ConfigureStats(12, 70, officerStaff, guardArmor, grenade: false, movement: 7);
                type.ConfigureMelee("Appareil à main", 4, 6);
                type.ConfigureTraits(true, true, 10, 6, 12, null);
                type.SetMaterials(10, 5);
                type.SetUnique(true);
            });
            // Étape 85 : les Réplicateurs, sur les mondes envahis seulement (EnemyForces, « Réplicateurs »). Corps de blocs provisoire.
            Add(types, "Replicateur", "Replicator", type =>
            {
                type.ConfigureIdentity(InfestationRules.ReplicatorKey, "Réplicateur",
                    "Araignée faite de petits blocs de métal. Fragile et rapide, elle ne craint pas les armes à énergie et frappe au contact, "
                        + "une fois par tour.",
                    new Color(0.62f, 0.66f, 0.72f), 1f);
                type.ConfigureStats(4, 50, null, null, grenade: false, movement: 10);
                type.ConfigureMelee("Pinces", 2, 3);
                type.ConfigureTraits(false, true, 0, 6, 0, null);
                type.ConfigureMachine(energyImmune: true, swarmUnit: true, blocks: true);
                type.SetMaterials(0, 1);
            });
            Add(types, "Mere", "ReplicatorMother", type =>
            {
                type.ConfigureIdentity(InfestationRules.MotherKey, "Mère des Réplicateurs",
                    "Grande machine lente qui assemble d'autres Réplicateurs, tous les deux tours, tant qu'elle est debout. Les armes à énergie "
                        + "ne lui font rien.",
                    new Color(0.42f, 0.45f, 0.52f), 2f);
                type.ConfigureStats(16, 50, null, null, grenade: false, movement: 4);
                type.ConfigureMelee("Pinces", 3, 5);
                type.ConfigureTraits(false, true, 0, 6, 0, null);
                type.ConfigureMachine(energyImmune: true, swarmUnit: false, blocks: true);
                type.SetMaterials(2, 6);
                type.SetUnique(true);
            });
            // Étape 89 : l'Ashrak, assassin invisible qui suit l'équipe pendant la campagne (EnemyForces, « Ashrak »).
            Add(types, "Ashrak", "Ashrak", type =>
            {
                type.ConfigureIdentity(AshrakSpawn.Key, "Ashrak",
                    "Assassin goa'uld invisible, qui traque un soldat de l'équipe et le frappe à la lame. Son bouclier arrête les tirs, pas les coups "
                        + "au contact.",
                    new Color(0.24f, 0.2f, 0.34f), 1f);
                type.ConfigureStats(8, 50, null, null, grenade: false, movement: 10);
                type.ConfigureMelee("Lame", 3, 5);
                type.ConfigureTraits(false, false, 0, 6, 4, null);
                type.SetCloaked(true);
                type.SetMaterials(6, 4);
                type.SetUnique(true);
            });
            AddSkills(types);
            AssetDatabase.SaveAssets();
            return types;
        }

        /// <summary>
        /// Compétences des ennemis (étape 42) : créées avec leurs valeurs de départ si elles n'existent pas, puis données aux types
        /// qui n'en ont aucune.
        /// </summary>
        private static void AddSkills(Dictionary<string, EnemyTypeData> types)
        {
            SkillData mark = GetOrCreateSkill("Skill_EnemyMark", "Désignation", SkillKind.Mark, cost: 1, cooldown: 2, power: 15, range: 0f,
                secondary: 10, duration: 1, "désigne un soldat : +15 pour toucher et +10 % de critique contre lui pendant ce tour ennemi.");
            SkillData suppression = GetOrCreateSkill("Skill_EnemySuppression", "Tir de suppression", SkillKind.Suppression, cost: 1, cooldown: 2,
                power: 30, range: 0f, secondary: 0, duration: 1,
                "cloue un soldat bien protégé : −30 pour toucher et aucun déplacement à son prochain tour. S'arrête si le tireur est mis hors de combat.");
            SkillData shockwave = GetOrCreateSkill("Skill_Shockwave", "Onde de choc", SkillKind.Shockwave, cost: 1, cooldown: 2, power: 2, range: 4f,
                secondary: 20, duration: 2,
                "2 dégâts à tous les soldats en vue à 4 cases ou moins, couvertures ignorées, et −20 pour toucher à leur prochain tour.");
            SetSkillsIfNone(types, "officier", mark);
            SetSkillsIfNone(types, "elite", suppression);
            SetSkillsIfNone(types, "goauld", shockwave);
            SetSkillsIfNone(types, "montu", shockwave);
        }

        private static void SetSkillsIfNone(Dictionary<string, EnemyTypeData> types, string key, SkillData skill)
        {
            if (types.TryGetValue(key, out EnemyTypeData type) && type.Skills.Count == 0)
            {
                type.SetSkills(skill);
                EditorUtility.SetDirty(type);
                Debug.Log(LogPrefix + $"Compétence « {skill.DisplayName} » donnée au type {type.DisplayName}.");
            }
        }

        private static SkillData GetOrCreateSkill(string fileName, string skillName, SkillKind kind, int cost, int cooldown, int power,
            float range, int secondary, int duration, string description)
        {
            string path = $"{SkillsFolder}/{fileName}.asset";
            var skill = AssetDatabase.LoadAssetAtPath<SkillData>(path);
            if (skill != null)
            {
                return skill;
            }
            skill = ScriptableObject.CreateInstance<SkillData>();
            skill.Configure(skillName, kind, cost, cooldown, 0, power, range, description);
            skill.ConfigureEffect(secondary, duration);
            AssetDatabase.CreateAsset(skill, path);
            Debug.Log(LogPrefix + "Compétence d'ennemi créée : " + path);
            return skill;
        }

        /// <summary>Groupes d'ennemis selon le niveau de menace (étape 40e) : créés avec les valeurs de départ, puis gardés tels quels.</summary>
        internal static EnemyForceData EnsureEnemyForces(Dictionary<string, EnemyTypeData> types)
        {
            const string path = EnemiesFolder + "/EnemyForces.asset";
            var forces = AssetDatabase.LoadAssetAtPath<EnemyForceData>(path);
            if (forces != null)
            {
                LinkSpecials(forces, types);
                return forces;
            }
            var groups = new List<EnemyForceData.Group>();
            foreach (EnemyForceGroup source in EnemyForceTable.CreateDefault().Groups)
            {
                var members = new EnemyTypeData[source.Members.Length];
                for (int i = 0; i < members.Length; i++)
                {
                    if (!types.TryGetValue(source.Members[i], out members[i]))
                    {
                        Debug.LogError(LogPrefix + $"Type d'ennemi inconnu dans les groupes : « {source.Members[i]} ».");
                    }
                }
                groups.Add(new EnemyForceData.Group
                {
                    members = members, minLevel = source.MinLevel, maxLevel = source.MaxLevel, weight = source.Weight,
                    guardsSite = source.GuardsSite, oncePerMission = source.OncePerMission
                });
            }
            forces = ScriptableObject.CreateInstance<EnemyForceData>();
            forces.Configure(groups.ToArray());
            LinkSpecials(forces, types);
            AssetDatabase.CreateAsset(forces, path);
            Debug.Log(LogPrefix + "Groupes d'ennemis créés : " + path);
            return forces;
        }

        /// <summary>Fiches des Réplicateurs (étape 85) et de l'Ashrak (étape 89), si elles manquent dans EnemyForces.</summary>
        private static void LinkSpecials(EnemyForceData forces, Dictionary<string, EnemyTypeData> types)
        {
            if (forces.Ashrak == null && types.TryGetValue(AshrakSpawn.Key, out EnemyTypeData ashrak))
            {
                forces.SetAshrak(ashrak);
                EditorUtility.SetDirty(forces);
            }
            InfestationSettings infestation = forces.Infestation;
            if (infestation.replicator != null && infestation.mother != null)
            {
                return;
            }
            types.TryGetValue(InfestationRules.ReplicatorKey, out EnemyTypeData replicator);
            types.TryGetValue(InfestationRules.MotherKey, out EnemyTypeData mother);
            infestation.replicator = infestation.replicator != null ? infestation.replicator : replicator;
            infestation.mother = infestation.mother != null ? infestation.mother : mother;
            EditorUtility.SetDirty(forces);
        }

        /// <summary>Zat'nik'tel : arme des gardes et des Goa'uld, récupérable pour l'armurerie (arme de poing).</summary>
        internal static WeaponData GetOrCreateZat()
        {
            return GetOrCreateWeapon("Weapon_Zat", "Zat'nik'tel", 1, 1, 12f, magazine: 3, critical: 0,
                infinite: false, aimModifier: 0, closeBonus: 10, WeaponCategory.Sidearm, destroysArmor: false, stuns: true);
        }

        /// <summary>La lance des soldats jaffas frappe au contact (3 à 4 dégâts), si rien n'est encore réglé.</summary>
        private static void EnsureStaffMelee(WeaponData staff)
        {
            if (staff == null || staff.HasMeleeDamage)
            {
                return;
            }
            staff.ConfigureMelee("Coup de lance", 3, 4);
            EditorUtility.SetDirty(staff);
        }

        private delegate void TypeSetup(EnemyTypeData type);

        /// <summary>
        /// Crée le type s'il n'existe pas, puis lui branche son modèle 3D s'il n'en a pas et que le fichier attendu existe :
        /// Assets/Art/Characters/&lt;modelName&gt;/&lt;modelName&gt;.fbx (construit par Tools/Blender/build_character.py, étape 39).
        /// </summary>
        private static void Add(Dictionary<string, EnemyTypeData> types, string fileKey, string modelName, TypeSetup setup)
        {
            string path = $"{EnemiesFolder}/EnemyType_{fileKey}.asset";
            var type = AssetDatabase.LoadAssetAtPath<EnemyTypeData>(path);
            if (type == null)
            {
                type = ScriptableObject.CreateInstance<EnemyTypeData>();
                setup(type);
                AssetDatabase.CreateAsset(type, path);
                Debug.Log(LogPrefix + "Type d'ennemi créé : " + path);
            }
            if (!type.HasOwnModel)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharactersFolder}/{modelName}/{modelName}.fbx");
                if (model != null)
                {
                    type.SetModel(model);
                    EditorUtility.SetDirty(type);
                    Debug.Log(LogPrefix + $"Modèle 3D branché sur {path} : {AssetDatabase.GetAssetPath(model)}");
                }
            }
            if (string.IsNullOrEmpty(type.Key) || types.ContainsKey(type.Key))
            {
                Debug.LogError(LogPrefix + $"Clé de type absente ou en double dans {path} : « {type.Key} ».", type);
                return;
            }
            types.Add(type.Key, type);
        }

        private static WeaponData GetOrCreateWeapon(string fileName, string weaponName, int minDamage, int maxDamage, float range,
            int magazine, int critical, bool infinite, int aimModifier, int closeBonus, WeaponCategory category, bool destroysArmor, bool stuns)
        {
            string path = $"{WeaponsFolder}/{fileName}.asset";
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
            if (weapon != null)
            {
                return weapon;
            }
            weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.Configure(weaponName, minDamage, maxDamage, range);
            weapon.ConfigureTraits(magazine, critical, infinite, aimModifier, closeBonus, 6f);
            weapon.SetCategory(category);
            weapon.SetDestroysArmor(destroysArmor);
            weapon.SetStunsTarget(stuns);
            AssetDatabase.CreateAsset(weapon, path);
            Debug.Log(LogPrefix + "Arme créée : " + path);
            return weapon;
        }

        private static ArmorData GetOrCreateArmor(string fileName, string armorName, int points, string description)
        {
            string path = $"{ArmorsFolder}/{fileName}.asset";
            var armor = AssetDatabase.LoadAssetAtPath<ArmorData>(path);
            if (armor != null)
            {
                return armor;
            }
            armor = ScriptableObject.CreateInstance<ArmorData>();
            armor.Configure(armorName, points, description);
            AssetDatabase.CreateAsset(armor, path);
            return armor;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(EnemiesFolder))
            {
                AssetDatabase.CreateFolder("Assets/Data", "Enemies");
            }
        }
    }
}
