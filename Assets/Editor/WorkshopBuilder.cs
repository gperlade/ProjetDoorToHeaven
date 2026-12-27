using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur de l'atelier (étape 47) : crée les nouvelles armes, armures, grenades et accessoires, leurs fabrications
    /// (Assets/Data/Workshop), les ajoute au catalogue de l'armurerie et aux réglages (un fichier existant est gardé),
    /// et construit la fenêtre ATELIER de la scène Base.
    /// </summary>
    internal static class WorkshopBuilder
    {
        private const string LogPrefix = "[WorkshopBuilder] ";
        private const string RecipesFolder = "Assets/Data/Workshop";
        private const string WeaponsFolder = "Assets/Data/Weapons";
        private const string ArmorsFolder = "Assets/Data/Armors";
        private const string ItemsFolder = "Assets/Data/Items";
        private const string ResearchFolder = "Assets/Data/Research";

        // ------------------------------------------------------------------
        // Données
        // ------------------------------------------------------------------

        internal static void EnsureWorkshop(CampaignSettings settings)
        {
            EnsureFolder("Assets/Data", "Workshop");
            EnsureFolder("Assets/Data", "Items");
            ArmoryCatalog catalog = settings.ArmoryCatalog;
            var recipes = new List<WorkshopRecipe>();
            WeaponData staff = Load<WeaponData>(WeaponsFolder, "Weapon_JaffaStaff");

            // --- Protections (alliages de trinium, puis étude du super-soldat) ---
            ArmorData vest = GetOrCreate<ArmorData>(ArmorsFolder, "Armor_TriniumVest", asset =>
                asset.Configure("Gilet au trinium", 2, "Plaques de trinium dans un gilet léger."));
            ArmorData reinforced = GetOrCreate<ArmorData>(ArmorsFolder, "Armor_Reinforced", asset =>
                asset.Configure("Armure renforcée", 3, "Trinium et fibres copiées sur l'armure des super-soldats."));
            GearData plates = GetOrCreate<GearData>(ItemsFolder, "Gear_TriniumPlates", asset =>
                asset.Configure("Plaques de trinium", new SkillModifier(PerkType.Health, 2)));
            recipes.Add(Recipe("Recipe_TriniumVest", vest, 1, "Plus solide que le gilet tactique, sans être plus lourd.",
                20000, 0, 8, null, 4, "Research_TriniumAlloys"));
            recipes.Add(Recipe("Recipe_TriniumPlates", plates, 1, "Des plaques cousues dans l'uniforme. Elles prennent la place de la grenade.",
                12000, 0, 5, null, 3, "Research_TriniumAlloys"));

            // --- Tenues spéciales (étape 163) : un choix, pas seulement plus de protection ---
            ArmorData scoutSuit = GetOrCreate<ArmorData>(ArmorsFolder, "Armor_Scout", asset =>
            {
                asset.Configure("Tenue d'éclaireur", 1, "Légère, silencieuse, sans une pièce de métal qui brille.");
                asset.ConfigureEffects(new SkillModifier(PerkType.Mobility, 1), new SkillModifier(PerkType.Stealth, 3));
            });
            ArmorData assaultSuit = GetOrCreate<ArmorData>(ArmorsFolder, "Armor_Assault", asset =>
            {
                asset.Configure("Armure d'assaut", 4, "Des plaques partout, et un harnais pour une charge de plus. On avance moins vite, mais on avance.");
                asset.ConfigureEffects(new SkillModifier(PerkType.Mobility, -1), new SkillModifier(PerkType.Grenades, 1));
            });
            recipes.Add(Recipe("Recipe_ScoutSuit", scoutSuit, 1, "Une tenue légère pour celui qui passe devant. Les gardes au repos le remarquent plus tard que les autres.",
                18000, 0, 5, null, 3, "Research_TriniumAlloys"));
            recipes.Add(Recipe("Recipe_AssaultSuit", assaultSuit, 1, "La plus épaisse de nos armures. Son harnais porte une grenade, ou une roquette, de plus.",
                40000, 2, 16, null, 6, "Research_TriniumAlloys"));

            // --- Grenades ---
            GrenadeData naquadahGrenade = GetOrCreate<GrenadeData>(ItemsFolder, "Grenade_Naquadah", asset =>
                asset.Configure("Grenade au naquadah", 5, 1, 10f, false, true));
            GrenadeData stunGrenade = GetOrCreate<GrenadeData>(ItemsFolder, "Grenade_Stun", asset =>
                asset.Configure("Grenade étourdissante", 0, 1, 10f, true, false));
            recipes.Add(Recipe("Recipe_NaquadahGrenade", naquadahGrenade, 2, "Une pincée de naquadah raffiné suffit à presque doubler la puissance de l'explosion.",
                8000, 3, 0, null, 2, "Research_NaquadahExplosives"));
            recipes.Add(Recipe("Recipe_StunGrenade", stunGrenade, 2, "Copie des grenades des Goa'uld : tout le monde perd connaissance dans la zone, y compris vos soldats. Le bouclier personnel et les super-soldats y résistent.",
                5000, 1, 1, null, 2, "Research_Zat"));

            // --- Objets posés (étape 90) : fumigène et balise vendus sur Terre, leurre fabriqué ---
            GrenadeData smoke = GetOrCreate<GrenadeData>(ItemsFolder, "Device_Smoke", asset =>
                asset.ConfigureDevice("Grenade fumigène", FieldDeviceKind.Smoke, 2, 10f, 20, 2));
            GrenadeData scanner = GetOrCreate<GrenadeData>(ItemsFolder, "Device_Scanner", asset =>
                asset.ConfigureDevice("Balise de détection", FieldDeviceKind.Scanner, 8, 14f, 0, 2));
            GrenadeData decoy = GetOrCreate<GrenadeData>(ItemsFolder, "Device_Decoy", asset =>
                asset.ConfigureDevice("Leurre holographique", FieldDeviceKind.Decoy, 0, 12f, 4, 2));
            recipes.Add(Recipe("Recipe_HologramDecoy", decoy, 1, "Un projecteur copié sur la technologie des Goa'uld : l'image de votre soldat attire les tirs. Les ennemis qui se battent au contact et les Réplicateurs ne s'y trompent pas.",
                12000, 2, 1, null, 3, "Research_Zat"));

            // --- Voile (étape 118) : ni vendu ni fabriqué, on le prend à un Ashrak vaincu (AshrakRules.VeilItemId) ---
            GrenadeData veil = GetOrCreate<GrenadeData>(ItemsFolder, "Device_Veil", asset =>
                asset.ConfigureDevice("Voile de l'Ashrak", FieldDeviceKind.Veil, 0, 1f, 0, 2));

            // --- Munitions spéciales, protections et trousse de secours (étape 120) : portées à la place d'une grenade ---
            GrenadeData medkit = GetOrCreate<GrenadeData>(ItemsFolder, "Device_Medkit", asset =>
                asset.ConfigureDevice("Trousse de secours", FieldDeviceKind.Medkit, 0, 1f, 4, 1));
            GearData piercing = GetOrCreate<GearData>(ItemsFolder, "Gear_PiercingAmmo", asset =>
                asset.Configure("Munitions perforantes", new SkillModifier(PerkType.ArmorShred, 1)));
            GearData fragment = GetOrCreate<GearData>(ItemsFolder, "Gear_FragmentAmmo", asset =>
                asset.Configure("Munitions à fragmentation", new SkillModifier(PerkType.MachineDamage, 2)));
            GearData antidote = GetOrCreate<GearData>(ItemsFolder, "Gear_NishtaAntidote", asset =>
                asset.Configure("Antidote au Nish'ta", new SkillModifier(PerkType.ClearMind, 1)));
            GearData lining = GetOrCreate<GearData>(ItemsFolder, "Gear_InsulatedLining", asset =>
                asset.Configure("Doublure isolante", new SkillModifier(PerkType.StunProof, 1)));
            recipes.Add(Recipe("Recipe_PiercingAmmo", piercing, 1, "Un chargeur de balles à noyau de trinium : chaque point arrêté détruit un point d'armure, comme le fait une lance jaffa.",
                10000, 0, 6, null, 3, "Research_TriniumAmmo"));
            recipes.Add(Recipe("Recipe_FragmentAmmo", fragment, 1, "La balle éclate dans sa cible. Terrible contre les blocs des Réplicateurs et les canons, sans effet de plus sur les êtres vivants.",
                12000, 2, 0, null, 3, "Research_NaquadahExplosives"));
            recipes.Add(Recipe("Recipe_NishtaAntidote", antidote, 1, "Une dose avant le départ, et le gaz des prêtres goa'uld ne peut plus rien contre la volonté du soldat.",
                10000, 1, 0, null, 3, "Research_GoauldMedicine"));
            recipes.Add(Recipe("Recipe_InsulatedLining", lining, 1, "Une doublure tissée de trinium qui disperse les décharges : ni zat'nik'tel ni grenade étourdissante ne font perdre connaissance.",
                10000, 0, 4, null, 3, "Research_Zat"));

            // --- Charge de C4 (étape 121), vendue sur Terre : lancée de près, elle ouvre les murs ---
            GrenadeData charge = GetOrCreate<GrenadeData>(ItemsFolder, "Grenade_C4", asset =>
                asset.Configure("Charge de C4", 6, 1, 4f, false, true));

            // --- Lance-roquettes (étape 163), vendu sur Terre : une grenade puissante, tirée de loin ---
            GrenadeData rocket = GetOrCreate<GrenadeData>(ItemsFolder, "Grenade_Rocket", asset =>
            {
                asset.Configure("Lance-roquettes", 5, 1, 18f, false, true);
                asset.SetFliesStraight(true);
            });

            // --- Grenade incendiaire (étape 124), vendue sur Terre : la zone brûle deux tours, personne n'y entre ---
            GrenadeData incendiary = GetOrCreate<GrenadeData>(ItemsFolder, "Grenade_Incendiary", asset =>
                asset.ConfigureIncendiary("Grenade incendiaire", 2, 1, 10f, 2, 2));

            // --- Armes ---
            WeaponData zat = Load<WeaponData>(WeaponsFolder, "Weapon_Zat");
            WeaponData assault = GetOrCreate<WeaponData>(WeaponsFolder, "Weapon_NaquadahAssaultRifle", asset =>
            {
                asset.Configure("Fusil d'assaut au naquadah", 4, 6, 20f);
                asset.ConfigureTraits(4, 20, false, 0, 0, 6f);
                asset.SetCategory(WeaponCategory.AssaultRifle);
            });
            WeaponData rifle = GetOrCreate<WeaponData>(WeaponsFolder, "Weapon_NaquadahRifle", asset =>
            {
                asset.Configure("Fusil au naquadah", 3, 5, 20f);
                asset.ConfigureTraits(4, 15, false, 0, 0, 6f);
                asset.SetCategory(WeaponCategory.Rifle);
            });
            WeaponData sidearm = GetOrCreate<WeaponData>(WeaponsFolder, "Weapon_NaquadahSidearm", asset =>
            {
                asset.Configure("Pistolet au naquadah", 3, 4, 12f);
                asset.ConfigureTraits(6, 15, false, 0, 10, 6f);
                asset.SetCategory(WeaponCategory.Sidearm);
            });
            WeaponData eliteStaff = GetOrCreate<WeaponData>(WeaponsFolder, "Weapon_EliteStaff", asset =>
            {
                asset.Configure("Lance améliorée", 5, 7, 15f);
                asset.ConfigureTraits(1, 10, true, -5, 0, 6f);
                asset.SetCategory(WeaponCategory.StaffWeapon);
                asset.SetDestroysArmor(true);
                asset.ConfigureMelee("Coup de lance", 3, 5);
            });
            WeaponData disruptor = GetOrCreate<WeaponData>(WeaponsFolder, "Weapon_KullDisruptor", asset =>
            {
                asset.Configure("Perturbateur", 2, 4, 14f);
                asset.ConfigureTraits(3, 10, false, 5, 0, 6f);
                asset.SetCategory(WeaponCategory.Rifle);
                asset.SetDestroysArmor(true);
                asset.SetSuperSoldierBonus(5);
            });
            // --- Armes vendues sur Terre, une par rôle, et leur version au naquadah (étape 132) ---
            WeaponData p90 = Weapon("Weapon_P90", "P90", WeaponCategory.SubmachineGun, 3, 4, 16f, 6, 15, 2, 0, 10, 1, 1, 1f);
            WeaponData sniper = Weapon("Weapon_SniperRifle", "Fusil de précision", WeaponCategory.SniperRifle, 6, 8, 30f, 3, 30, 3, 0, -20, 2, 0, 1.5f);
            WeaponData shotgun = Weapon("Weapon_Shotgun", "Fusil à pompe", WeaponCategory.Shotgun, 5, 7, 10f, 4, 20, 2, 0, 15, 1, 0, 1f);
            WeaponData machineGun = Weapon("Weapon_MachineGun", "Mitrailleuse M249", WeaponCategory.MachineGun, 3, 4, 18f, 8, 5, 2, -5, 0, 1, -1, 1f);
            WeaponData naquadahP90 = Weapon("Weapon_NaquadahP90", "P90 au naquadah", WeaponCategory.SubmachineGun, 4, 5, 16f, 6, 20, 2, 0, 10, 1, 1, 1f);
            WeaponData naquadahSniper = Weapon("Weapon_NaquadahSniperRifle", "Fusil de précision au naquadah", WeaponCategory.SniperRifle, 7, 10, 30f, 3, 35, 3, 0, -20, 2, 0, 1.5f);
            WeaponData naquadahShotgun = Weapon("Weapon_NaquadahShotgun", "Fusil à pompe au naquadah", WeaponCategory.Shotgun, 6, 9, 10f, 4, 25, 2, 0, 15, 1, 0, 1f);
            WeaponData naquadahMachineGun = Weapon("Weapon_NaquadahMachineGun", "M249 au naquadah", WeaponCategory.MachineGun, 4, 5, 18f, 8, 10, 2, -5, 0, 1, -1, 1f);
            recipes.Add(Recipe("Recipe_NaquadahP90", naquadahP90, 1, "Un P90 modifié : aussi léger, mais chaque balle frappe comme celle d'un fusil d'assaut.",
                20000, 4, 2, p90, 4, "Research_NaquadahWeapons"));
            recipes.Add(Recipe("Recipe_NaquadahSniperRifle", naquadahSniper, 1, "Une micro-charge de naquadah derrière chaque balle : peu d'ennemis se relèvent d'un tir posé.",
                30000, 6, 3, sniper, 5, "Research_NaquadahWeapons"));
            recipes.Add(Recipe("Recipe_NaquadahShotgun", naquadahShotgun, 1, "La gerbe de plomb est accélérée au naquadah. À bout portant, il ne reste pas grand-chose de la cible.",
                18000, 4, 2, shotgun, 4, "Research_NaquadahWeapons"));
            recipes.Add(Recipe("Recipe_NaquadahMachineGun", naquadahMachineGun, 1, "Le canon est renforcé au trinium pour supporter des balles au naquadah en rafale.",
                28000, 6, 4, machineGun, 5, "Research_NaquadahWeapons"));
            recipes.Add(Recipe("Recipe_Zat", zat, 1, "Une copie de l'arme de poing goa'uld : le premier tir assomme, le second neutralise.",
                20000, 4, 1, null, 3, "Research_Zat"));
            recipes.Add(Recipe("Recipe_NaquadahAssaultRifle", assault, 1, "Les balles sont accélérées par une micro-charge de naquadah.",
                35000, 5, 3, null, 5, "Research_NaquadahWeapons"));
            recipes.Add(Recipe("Recipe_NaquadahRifle", rifle, 1, "Plus simple que le fusil d'assaut, avec la même technologie.",
                25000, 4, 2, null, 4, "Research_NaquadahWeapons"));
            recipes.Add(Recipe("Recipe_NaquadahSidearm", sidearm, 1, "Une arme de poing qui frappe enfin aussi fort qu'un fusil.",
                15000, 3, 1, null, 3, "Research_NaquadahWeapons"));
            recipes.Add(Recipe("Recipe_EliteStaff", eliteStaff, 1, "Une lance jaffa démontée, rééquilibrée et chargée en naquadah raffiné.",
                25000, 6, 3, staff, 5, "Research_NaquadahWeapons"));
            recipes.Add(Recipe("Recipe_KullDisruptor", disruptor, 1, "Son onde coupe l'énergie qui anime les super-soldats. Contre les autres ennemis, un fusil ordinaire vaut mieux.",
                40000, 8, 4, null, 6, "Research_SuperSoldier"));
            recipes.Add(Recipe("Recipe_ReinforcedArmor", reinforced, 1, "La meilleure protection que la base sache fabriquer.",
                45000, 4, 14, null, 6, "Research_SuperSoldier"));

            // --- Véhicule (étape 106) ---
            SoldierClassData malp = AssetDatabase.LoadAssetAtPath<SoldierClassData>("Assets/Data/Classes/Class_Malp.asset");
            if (malp != null)
            {
                recipes.Add(Recipe("Recipe_Malp", malp, 1, "Le véhicule qui part en éclaireur, blindé et armé de deux mitrailleuses. Il prend la place d'un soldat.",
                    60000, 4, 10, null, 6, "Research_TriniumAlloys"));
            }

            // --- Chasseur F-302 (étape 138) ---
            ResearchData fighterResearch = Load<ResearchData>(ResearchFolder, "Research_F302");
            recipes.Add(GetOrCreate<WorkshopRecipe>(RecipesFolder, "Recipe_F302", recipe =>
            {
                recipe.ConfigureFighter("Il attend au hangar et décolle quand un al'kesh approche de la Terre. Plusieurs chasseurs combattent ensemble et se partagent les coups.");
                recipe.ConfigureCost(70000, 5, 12, null, 7, fighterResearch);
            }));

            // --- Le Prométhée (étape 164), en trois étapes : seule la suivante est montrée ---
            recipes.Add(ShipStage(CampaignPrometheus.Hull, "Cent mètres de trinium, assemblés dans un hangar souterrain. La première coque terrienne faite pour les étoiles.",
                120000, 0, 20, 10, "Research_F302", "Research_TriniumAlloys"));
            recipes.Add(ShipStage(CampaignPrometheus.Engines, "Une hyperpropulsion copiée sur celle d'un ha'tak, et un réacteur au naquadah pour la nourrir.",
                100000, 20, 8, 8, "Research_NaquadahGenerator"));
            recipes.Add(ShipStage(CampaignPrometheus.Weapons, "Canons électromagnétiques, missiles au naquadah et boucliers. À refaire après chaque bataille.",
                140000, 14, 14, 10, "Research_NaquadahExplosives"));

            // --- Accessoires vendus sur Terre ---
            GearData sight = GetOrCreate<GearData>(ItemsFolder, "Gear_LaserSight", asset =>
                asset.Configure("Viseur laser", new SkillModifier(PerkType.Aim, 8)));
            GearData magazine = GetOrCreate<GearData>(ItemsFolder, "Gear_ExtraMagazine", asset =>
                asset.Configure("Grand chargeur", new SkillModifier(PerkType.Ammo, 2)));

            bool catalogChanged = catalog.AddArmorIfMissing(vest, 0, 0);
            catalogChanged |= catalog.AddArmorIfMissing(reinforced, 0, 0);
            catalogChanged |= catalog.AddArmorIfMissing(scoutSuit, 0, 0);
            catalogChanged |= catalog.AddArmorIfMissing(assaultSuit, 0, 0);
            foreach (WeaponData weapon in new[] { assault, rifle, sidearm, eliteStaff, disruptor, naquadahP90, naquadahSniper, naquadahShotgun, naquadahMachineGun })
            {
                catalogChanged |= catalog.AddWeaponIfMissing(weapon, 0, 0);
            }
            catalogChanged |= catalog.AddWeaponIfMissing(p90, 35000, 1);
            catalogChanged |= catalog.AddWeaponIfMissing(sniper, 60000, 0);
            catalogChanged |= catalog.AddWeaponIfMissing(shotgun, 30000, 0);
            catalogChanged |= catalog.AddWeaponIfMissing(machineGun, 50000, 0);
            catalogChanged |= catalog.AddItemIfMissing(sight, 35000, 0);
            catalogChanged |= catalog.AddItemIfMissing(magazine, 20000, 0);
            catalogChanged |= catalog.AddItemIfMissing(smoke, 4000, 2);
            catalogChanged |= catalog.AddItemIfMissing(scanner, 8000, 0);
            catalogChanged |= catalog.AddItemIfMissing(medkit, 6000, 1);
            catalogChanged |= catalog.AddItemIfMissing(charge, 8000, 1);
            catalogChanged |= catalog.AddItemIfMissing(incendiary, 7000, 1);
            catalogChanged |= catalog.AddItemIfMissing(rocket, 18000, 0);
            foreach (ItemData item in new ItemData[] { plates, naquadahGrenade, stunGrenade, decoy, veil, piercing, fragment, antidote, lining })
            {
                catalogChanged |= catalog.AddItemIfMissing(item, 0, 0);
            }
            if (catalogChanged)
            {
                EditorUtility.SetDirty(catalog);
                settings.ResetArmoryRules();
                Debug.Log(LogPrefix + "Nouveaux articles ajoutés au catalogue de l'armurerie.");
            }

            var known = new List<WorkshopRecipe>(settings.WorkshopRecipes);
            known.RemoveAll(recipe => recipe == null);
            int before = known.Count;
            foreach (WorkshopRecipe recipe in recipes)
            {
                if (!known.Contains(recipe))
                {
                    known.Add(recipe);
                }
            }
            if (known.Count != before || settings.WorkshopRecipes.Length != known.Count)
            {
                settings.SetWorkshopRecipes(known.ToArray());
                EditorUtility.SetDirty(settings);
                Debug.Log(LogPrefix + $"{known.Count - before} fabrication(s) ajoutée(s) aux réglages de campagne.");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Une arme de l'étape 132 (P90, précision, pompe, mitrailleuse). closeBonus : à 6 cases ou moins, 4 pour le fusil à pompe.</summary>
        private static WeaponData Weapon(string fileName, string displayName, WeaponCategory category, int minDamage, int maxDamage, float range, int magazine,
            int critical, int criticalBonus, int aim, int closeBonus, int shotCost, int movement, float sight)
        {
            return GetOrCreate<WeaponData>(WeaponsFolder, fileName, asset =>
            {
                asset.Configure(displayName, minDamage, maxDamage, range);
                asset.ConfigureTraits(magazine, critical, false, aim, closeBonus, category == WeaponCategory.Shotgun ? 4f : 6f, criticalBonus);
                asset.SetCategory(category);
                asset.ConfigureHandling(shotCost, movement, sight);
                asset.SetDestroysArmor(category == WeaponCategory.MachineGun);
            });
        }

        private static WorkshopRecipe Recipe(string fileName, ScriptableObject product, int quantity, string description, long cost, int naquadah, int trinium,
            WeaponData usedWeapon, int days, string research)
        {
            ResearchData required = Load<ResearchData>(ResearchFolder, research);
            return GetOrCreate<WorkshopRecipe>(RecipesFolder, fileName, recipe =>
            {
                recipe.ConfigureProduct(product, quantity, description);
                recipe.ConfigureCost(cost, naquadah, trinium, usedWeapon, days, required);
            });
        }

        /// <summary>Une étape du Prométhée (étape 164).</summary>
        private static WorkshopRecipe ShipStage(int stage, string description, long cost, int naquadah, int trinium, int days, params string[] research)
        {
            ResearchData[] required = Array.ConvertAll(research, file => Load<ResearchData>(ResearchFolder, file));
            return GetOrCreate<WorkshopRecipe>(RecipesFolder, "Recipe_Prometheus" + stage, recipe =>
            {
                recipe.ConfigureShipStage(stage, description);
                recipe.ConfigureCost(cost, naquadah, trinium, null, days, required);
            });
        }

        private static T Load<T>(string folder, string fileName) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(folder + "/" + fileName + ".asset");
            if (asset == null)
            {
                throw new InvalidOperationException("Fichier introuvable : " + folder + "/" + fileName + ".asset");
            }
            return asset;
        }

        private static T GetOrCreate<T>(string folder, string fileName, Action<T> configure) where T : ScriptableObject
        {
            string path = folder + "/" + fileName + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }
            asset = ScriptableObject.CreateInstance<T>();
            configure(asset);
            AssetDatabase.CreateAsset(asset, path);
            Debug.Log(LogPrefix + "Fichier créé : " + path);
            return asset;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        // ------------------------------------------------------------------
        // Fenêtre
        // ------------------------------------------------------------------

        /// <summary>Fenêtre ATELIER, cachée au départ : fabrications à gauche, produit choisi à droite, file des commandes dessous.</summary>
        internal static WorkshopHud BuildWindow(Transform root, int uiLayer, Font font, CampaignSettings settings, BaseClock clock, Button openButton,
            ProjectWindowBuilder.WindowColors colors)
        {
            const float contentTop = 100f;
            const float detailHeight = 440f;
            const float gap = 16f;
            ProjectWindowBuilder.Parts parts = ProjectWindowBuilder.Build(root, uiLayer, font, "Workshop", "ATELIER", "FABRIQUER", Array.Empty<string>(),
                contentTop, detailHeight, colors);

            float queueTop = contentTop + detailHeight + gap;
            float queueHeight = ProjectWindowBuilder.ContentTop + ProjectWindowBuilder.ContentHeight - queueTop;
            RectTransform queue = CombatTestSceneBuilder.CreateUiPanel("WorkshopQueuePanel", parts.Box, uiLayer, new Vector2(1f, 1f),
                new Vector2(-ProjectWindowBuilder.SideMargin, -queueTop),
                new Vector2(ProjectWindowBuilder.BoxWidth - 2f * ProjectWindowBuilder.SideMargin - ProjectWindowBuilder.ListWidth - 20f, queueHeight),
                ProjectWindowBuilder.InsetColor);
            Text queueTitle = CombatTestSceneBuilder.CreateUiText("WorkshopQueueTitle", queue, uiLayer, font, 22, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(queueTitle.rectTransform, new Vector2(24f, 0f), new Vector2(-24f, -12f));
            RectTransform content = CampaignScenesBuilder.CreateScrollList("WorkshopQueueScroll", queue, uiLayer, new Vector2(8f, 8f), new Vector2(-8f, -46f));
            PersonnelRow row = CampaignScenesBuilder.CreatePersonnelRow("WorkshopQueueRow", content, uiLayer, font, ProjectWindowBuilder.RowColor,
                "ANNULER", colors.Secondary, null, Color.clear, 50f, 21);

            WorkshopHud hud = root.gameObject.AddComponent<WorkshopHud>();
            hud.Configure(settings, clock, openButton, parts.Window, parts.Close, parts.Info);
            hud.ConfigureDetails(parts.Content, parts.Row, parts.Name, parts.Details, parts.Message, parts.Start);
            hud.ConfigureQueue(queueTitle, content, row);
            return hud;
        }
    }
}
