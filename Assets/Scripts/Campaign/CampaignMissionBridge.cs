using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Lien entre la campagne et la scène de combat, placé sur l'objet "Campaign" de la scène.
    /// Au chargement (avant tous les autres scripts) : les soldats de la scène prennent le nom et la classe
    /// des soldats envoyés en mission ; les positions de départ en trop sont retirées.
    /// À la fin de la mission : le bilan (victoire, morts) est appliqué à la campagne et sauvegardé tout de suite,
    /// puis ReturnToBase charge la scène de la base.
    /// Hors campagne (scène lancée directement dans l'éditeur), il ne fait rien.
    /// </summary>
    [DefaultExecutionOrder(-1000)] // avant UnitSelectionController, UnitClass et MissionController
    [DisallowMultipleComponent]
    public sealed class CampaignMissionBridge : MonoBehaviour
    {
        private const string LogPrefix = "[CampaignMissionBridge] ";

        [SerializeField] private CampaignSettings settings;
        [Tooltip("Objet parent des soldats (\"Squad\"), dans l'ordre des positions de départ.")]
        [SerializeField] private Transform squadRoot;
        [SerializeField] private MissionController mission;
        [SerializeField] private TurnManager turnManager;

        /// <summary>Soldat de la campagne joué par chaque personnage de la scène.</summary>
        private readonly Dictionary<Unit, int> soldierIds = new Dictionary<Unit, int>();
        private readonly List<int> sentIds = new List<int>();

        /// <summary>Soldats de la scène sans soldat de la campagne (désactivés).</summary>
        private readonly HashSet<Unit> excludedUnits = new HashSet<Unit>();
        private bool prepared;

        /// <summary>Vrai si cette mission fait partie d'une campagne (l'écran de fin propose alors le retour à la base).</summary>
        public bool IsCampaignMission { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, Transform squad, MissionController missionController, TurnManager turns)
        {
            settings = campaignSettings;
            squadRoot = squad;
            mission = missionController;
            turnManager = turns;
        }

        private void Awake()
        {
            PrepareSquad();
        }

        /// <summary>Vrai si ce personnage n'a pas de soldat de la campagne (il reste désactivé).</summary>
        public bool IsExcluded(Unit unit)
        {
            return unit != null && excludedUnits.Contains(unit);
        }

        /// <summary>
        /// Donne aux personnages de « Squad » le nom, la classe, l'équipement, les compétences et le grade des soldats envoyés,
        /// avant leur démarrage ; désactive les positions en trop. Une seule fois : appelé par MissionMapBuilder (étape 40,
        /// soldats créés au lancement), sinon par Awake.
        /// </summary>
        public void PrepareSquad()
        {
            if (prepared)
            {
                return;
            }
            prepared = true;
            IsCampaignMission = CampaignSession.IsMissionInProgress && settings != null && squadRoot != null;
            if (!IsCampaignMission)
            {
                return;
            }

            // Les personnages sont désactivés AVANT leur propre Awake : les autres systèmes ne les voient jamais.
            var units = new List<Unit>();
            squadRoot.GetComponentsInChildren(true, units);
            IReadOnlyList<int> squad = CampaignSession.PendingSquad;
            for (int i = 0; i < units.Count; i++)
            {
                SoldierRecord record = i < squad.Count ? CampaignSession.Current.FindSoldier(squad[i]) : null;
                if (record == null)
                {
                    units[i].gameObject.SetActive(false);
                    excludedUnits.Add(units[i]);
                    continue;
                }

                // Au combat, on s'appelle par son surnom (étape 61).
                units[i].SetDisplayName(string.IsNullOrEmpty(record.nickname) ? record.name : record.nickname);
                SoldierClassData classData = settings.FindClass(record.classId);
                if (classData != null && units[i].TryGetComponent(out UnitClass unitClass))
                {
                    unitClass.Configure(classData);
                }
                else if (classData == null)
                {
                    Debug.LogWarning(LogPrefix + $"Classe « {record.classId} » inconnue pour {record.name} : la classe de la scène est gardée.", this);
                }
                // Sauvegarde d'avant l'étape 37 chargée directement en mission : compétences réservées converties.
                CampaignProgression.MigratePlaceholderSkills(record, settings.ProgressionRules);
                ApplyEquipment(units[i], record);
                ApplySkills(units[i], record);
                ApplyRank(units[i], record);
                ApplyFatigue(units[i], record);
                if (record.trauma != SoldierTrauma.None || record.hardened) // étape 96
                {
                    UnitTrauma trauma = units[i].TryGetComponent(out UnitTrauma existing) ? existing : units[i].gameObject.AddComponent<UnitTrauma>();
                    trauma.Configure(record.trauma, record.hardened, CampaignSession.Current.missionPlan?.timeOfDay == TimeOfDay.Night);
                }
                soldierIds[units[i]] = record.id;
                sentIds.Add(record.id);
            }
            foreach (KeyValuePair<Unit, int> pair in soldierIds)
            {
                ApplyBond(pair.Key, pair.Value);
            }
            Debug.Log(LogPrefix + $"Mission de campagne : {sentIds.Count} soldats envoyés.", this);
        }

        /// <summary>Fiche du M.A.L.P. armé (étape 106 ; null : aucun dans ce projet).</summary>
        public SoldierClassData VehicleData => settings != null ? settings.VehicleData : null;

        /// <summary>Étape 106 : le véhicule profite des recherches de la base, comme les soldats.</summary>
        internal void PrepareVehicle(Unit unit)
        {
            if (!IsCampaignMission || unit == null)
            {
                return;
            }
            var modifiers = new List<SkillModifier>();
            CampaignResearch.CollectSquadModifiers(CampaignSession.Current, settings.TechnologyRules, modifiers);
            UnitPerks perks = unit.TryGetComponent(out UnitPerks existing) ? existing : unit.gameObject.AddComponent<UnitPerks>();
            perks.Configure(modifiers, new List<string>(), string.Empty);
            if (unit.TryGetComponent(out UnitClass unitClass))
            {
                unitClass.SetRankBonus(UnitPerks.Get(unit, PerkType.Health), UnitPerks.Get(unit, PerkType.Aim));
            }
        }

        /// <summary>Essai hors campagne (étape 91) : un pouvoir des Anciens différent pour chacun des premiers soldats.</summary>
        internal void GiveAncientPowers()
        {
            AncientRules ancients = settings != null ? settings.StoryRules?.Ancients : null;
            if (ancients == null || squadRoot == null)
            {
                return;
            }
            UnitSkills[] soldiers = squadRoot.GetComponentsInChildren<UnitSkills>(true);
            for (int i = 0; i < soldiers.Length && i < ancients.Powers.Count; i++)
            {
                soldiers[i].SetAncientSkill(ancients.Powers[i]);
            }
        }

        /// <summary>Binôme (étape 64) : relie ce soldat à son partenaire, s'il est dans la même mission. Un seul sens.</summary>
        private void ApplyBond(Unit unit, int soldierId, Unit knownPartner = null)
        {
            BondRules rules = settings.StoryRules?.Bonds;
            SoldierBond bond = rules != null ? CampaignBonds.FindPair(CampaignSession.Current, soldierId) : null;
            BondLevel level = bond != null ? rules.Find(rules.GetLevel(bond.points)) : null;
            Unit partner = level != null ? knownPartner != null ? knownPartner : FindUnit(bond.GetOther(soldierId)) : null;
            if (partner == null)
            {
                return;
            }
            UnitBond link = unit.TryGetComponent(out UnitBond existing) ? existing : unit.gameObject.AddComponent<UnitBond>();
            link.Configure(partner, level.name, level.aim, level.defense, rules.Radius, rules.FallenAim, rules.FallenTurns);
        }

        /// <summary>Personnage joué par ce soldat ; null s'il n'est pas dans l'équipe.</summary>
        internal Unit FindUnit(int soldierId)
        {
            foreach (KeyValuePair<Unit, int> pair in soldierIds)
            {
                if (pair.Value == soldierId)
                {
                    return pair.Key;
                }
            }
            return null;
        }

        /// <summary>
        /// Prisonnier qui est un soldat de la base (étape 63) : son grade et ses compétences, avec l'arme de poing qu'on lui apporte.
        /// Appelé par MissionMapBuilder, avant son démarrage.
        /// </summary>
        public void PrepareCaptive(Unit unit, SoldierRecord record)
        {
            if (settings == null || unit == null || record == null)
            {
                return;
            }
            ApplySkills(unit, record);
            ApplyRank(unit, record);
            SoldierRecord partner = CampaignBonds.FindPartner(CampaignSession.Current, record.id);
            Unit partnerUnit = partner != null ? FindUnit(partner.id) : null;
            if (partnerUnit != null)
            {
                // Son binôme est venu le chercher : le lien agit dès qu'il est libre (étape 64).
                ApplyBond(unit, record.id);
                ApplyBond(partnerUnit, partner.id, unit);
            }
        }

        /// <summary>
        /// Équipement choisi à la préparation de l'équipe (étape 31) : arme (celle de la classe si elle est introuvable),
        /// arme de poing et armure (aucune si vide), objet (grenade, ou rien).
        /// </summary>
        private void ApplyEquipment(Unit unit, SoldierRecord record)
        {
            ArmoryCatalog catalog = settings.ArmoryCatalog;
            if (catalog == null)
            {
                return; // pas de catalogue : équipement de la classe
            }
            if (unit.TryGetComponent(out UnitClass unitClass))
            {
                unitClass.SetEquipment(catalog.FindWeapon(record.weaponId), catalog.FindArmor(record.armorId), catalog.FindWeapon(record.sidearmId));
            }
            if (unit.TryGetComponent(out UnitGrenades grenades))
            {
                grenades.SetLoadout(catalog.FindItem(record.itemId) as GrenadeData); // un accessoire n'est pas une grenade (étape 47)
            }
            UnitWeaponModule.Mount(unit.gameObject, catalog.FindItem(record.moduleId) as WeaponModuleData); // étape 100
        }

        /// <summary>
        /// Compétences choisies dans l'arbre (étape 37) : effets permanents (UnitPerks, lus par le tir, l'armure, les munitions…)
        /// et compétence active de la spécialisation (touche 8). Pouvoir des Anciens, s'il en a éveillé un (étape 91).
        /// </summary>
        private void ApplySkills(Unit unit, SoldierRecord record)
        {
            ProgressionRules rules = settings.ProgressionRules;
            var modifiers = new List<SkillModifier>();
            var nodes = new List<SkillTreeNode>();
            CampaignProgression.CollectModifiers(record, rules, modifiers);
            CampaignTalents.CollectModifiers(record, modifiers); // étape 113
            CampaignMedals.CollectModifiers(record, modifiers); // étape 144
            CampaignHosts.CollectModifiers(record, modifiers); // étape 162
            CampaignResearch.CollectSquadModifiers(CampaignSession.Current, settings.TechnologyRules, modifiers); // étape 46 : recherche et entraînement
            var gear = settings.ArmoryCatalog != null ? settings.ArmoryCatalog.FindItem(record.itemId) as GearData : null;
            if (gear != null)
            {
                modifiers.AddRange(gear.Modifiers); // accessoire porté (étape 47)
            }
            ArmorData armor = settings.ArmoryCatalog != null ? settings.ArmoryCatalog.FindArmor(record.armorId) : null;
            if (armor != null)
            {
                modifiers.AddRange(armor.Modifiers); // tenue spéciale (étape 163)
            }
            CampaignFinale.CollectModifiers(CampaignSession.Current?.missionPlan, modifiers); // étape 165
            AncientRules ancients = settings.StoryRules?.Ancients; // étape 91
            SkillData ancientPower = CampaignAncients.GetPower(record, ancients);
            CampaignAncients.CollectModifiers(ancientPower, CampaignAncients.GetLevel(record, ancients), modifiers);
            CampaignProgression.GetAcquiredNodes(record, rules, nodes);
            var names = new List<string>(nodes.Count);
            foreach (SkillTreeNode node in nodes)
            {
                names.Add(node.displayName);
            }
            if (CampaignHosts.IsHost(record))
            {
                names.Add("Hôte de la Tok'ra");
            }
            UnitPerks perks = unit.TryGetComponent(out UnitPerks existing) ? existing : unit.gameObject.AddComponent<UnitPerks>();
            perks.Configure(modifiers, names, CampaignProgression.GetSpecializationName(record, rules));
            string worn = gear != null ? "<b>" + gear.DisplayName + "</b> : " + gear.FormatStats() : string.Empty;
            if (armor != null && armor.IsSpecial)
            {
                worn = "<b>" + armor.DisplayName + "</b> : " + SkillTreeText.FormatSummary(armor.Modifiers) + (worn.Length > 0 ? "\n" + worn : string.Empty);
            }
            perks.SetGear(worn);

            if (unit.TryGetComponent(out UnitSkills skills))
            {
                skills.SetSpecialSkill(CampaignProgression.GetSpecialSkill(record, rules));
                skills.SetAncientSkill(ancientPower);
            }
        }

        /// <summary>
        /// Grade du soldat (étape 34) : points de vie et précision en plus selon sa classe (et selon les compétences de l'arbre,
        /// étape 37), abréviation devant son nom et insigne sur sa vignette.
        /// </summary>
        private void ApplyRank(Unit unit, SoldierRecord record)
        {
            ProgressionRules rules = settings.ProgressionRules;
            if (unit.TryGetComponent(out UnitClass unitClass))
            {
                int health = CampaignProgression.GetHealthBonus(record, rules) + UnitPerks.Get(unit, PerkType.Health);
                int aim = CampaignProgression.GetAimBonus(record, rules) + UnitPerks.Get(unit, PerkType.Aim);
                unitClass.SetRankBonus(health, aim);
            }
            RankTitle title = CampaignProgression.GetRankTitle(record, record.rank, rules);
            UnitRank rank = unit.TryGetComponent(out UnitRank existing) ? existing : unit.gameObject.AddComponent<UnitRank>();
            rank.Configure(record.rank, CampaignProgression.UsesJaffaRanks(record, rules), title.name, title.abbreviation);
        }

        /// <summary>Fatigue des missions enchaînées (étape 86) : rien pour un soldat reposé.</summary>
        private void ApplyFatigue(Unit unit, SoldierRecord record)
        {
            FatigueRules rules = settings.MedicalRules.Fatigue;
            FatigueLevel level = CampaignFatigue.GetLevel(record, rules);
            if (level == FatigueLevel.Rested)
            {
                return;
            }
            UnitFatigue fatigue = unit.TryGetComponent(out UnitFatigue existing) ? existing : unit.gameObject.AddComponent<UnitFatigue>();
            fatigue.Configure(level, rules.GetAimPenalty(level), rules.GetShakenBonus(level), level == FatigueLevel.Exhausted ? "Épuisé" : "Fatigué");
        }

        private void OnEnable()
        {
            if (mission != null)
            {
                mission.MissionEnded += OnMissionEnded;
            }
        }

        private void OnDisable()
        {
            if (mission != null)
            {
                mission.MissionEnded -= OnMissionEnded;
            }
        }

        /// <summary>Hors du combat : mort, ou capturé (étape 80).</summary>
        private static bool IsDefeated(Unit unit, out Health health)
        {
            return unit.TryGetComponent(out health) && unit.Team == UnitTeam.Enemy && (health.IsDead || unit.IsDetained);
        }

        /// <summary>
        /// Ennemis capturés (étape 80) : tous si la zone est sécurisée ; sinon, un prisonnier suit le soldat qui l'a pris, et rentre avec lui.
        /// </summary>
        private void CollectCapturedEnemies(MissionReport report)
        {
            foreach (Unit unit in FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                if (unit.Team != UnitTeam.Enemy || !unit.IsDetained || unit.IsHacked || !(mission.IsZoneSecured || (unit.Captor != null && unit.Captor.IsEvacuated)))
                {
                    continue;
                }
                report.leaderCaptured |= unit.IsPrimaryTarget; // étape 81
                EnemyTypeData type = UnitEnemyType.GetData(unit);
                if (type != null)
                {
                    report.capturedEnemies.Add(new EnemyPrisoner { typeKey = type.Key, typeName = type.DisplayName });
                }
            }
        }

        /// <summary>
        /// Ennemis éliminés par chaque soldat : l'auteur du dernier coup reçu par chaque ennemi mort (Health.LastAttacker).
        /// Compté à la fin de la mission, une seule fois (les ennemis disparus sont inclus).
        /// </summary>
        private Dictionary<Unit, int> CountKills(HashSet<Unit> championWinners)
        {
            var kills = new Dictionary<Unit, int>();
            var swarm = new Dictionary<Unit, int>(); // étape 85 : deux petits Réplicateurs comptent pour un ennemi
            Unit[] units = FindObjectsByType<Unit>(FindObjectsInactive.Include);
            foreach (Unit unit in units)
            {
                if (!IsDefeated(unit, out Health health))
                {
                    continue;
                }
                Unit killer = unit.IsDetained ? unit.Captor : health.LastAttacker; // une capture compte pour celui qui la fait
                if (killer != null && killer.IsHacked)
                {
                    killer = killer.Captor; // étape 94 : le tir d'un canon piraté compte pour le Scientifique
                }
                if (killer != null && soldierIds.ContainsKey(killer))
                {
                    Dictionary<Unit, int> counts = UnitEnemyType.IsSwarm(unit) ? swarm : kills;
                    counts.TryGetValue(killer, out int count);
                    counts[killer] = count + 1;
                    if (CampaignMedals.IsChampion(UnitEnemyType.GetData(unit)?.Key))
                    {
                        championWinners.Add(killer); // étape 144
                    }
                }
            }
            foreach (KeyValuePair<Unit, int> pair in swarm)
            {
                kills.TryGetValue(pair.Key, out int count);
                kills[pair.Key] = count + (pair.Value + 1) / 2;
            }
            return kills;
        }

        /// <summary>
        /// Armes récupérées après une victoire (étape 38) : une par ennemi éliminé dont le type en laisse une
        /// (EnemyTypeData.RecoveredWeapon : lance jaffa, zat'nik'tel), et les matériaux de chaque ennemi (étape 46).
        /// </summary>
        private static void CollectRecoveredItems(MissionReport report)
        {
            foreach (Unit unit in FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                if (!IsDefeated(unit, out _))
                {
                    continue;
                }
                EnemyTypeData type = UnitEnemyType.GetData(unit);
                if (type == null)
                {
                    continue;
                }
                report.naquadah += type.Naquadah;
                report.trinium += type.Trinium;
                DefeatedEnemy.Add(report.defeatedEnemies, type.Key, 1);
                if (type.RecoveredWeapon != null)
                {
                    report.AddRecovered(ArmoryCatalog.GetId(type.RecoveredWeapon), type.RecoveredWeapon.DisplayName);
                }
            }
        }

        /// <summary>Prisonnier sauvé (étape 40d) : rentré par la porte, ou encore en vie quand la zone est sécurisée.</summary>
        private static void CollectRescuedPrisoner(MissionReport report)
        {
            CaptiveObjective rescue = FindAnyObjectByType<CaptiveObjective>();
            report.captiveKilled = rescue != null && rescue.IsKilled; // étape 63
            if (!report.victory || rescue == null || rescue.Identity == null || rescue.IsLost)
            {
                return;
            }
            report.rescued = new RescuedPrisoner
            {
                soldierId = rescue.Identity.SoldierId,
                name = rescue.Identity.Name,
                classId = rescue.Identity.ClassId,
                nationality = rescue.Identity.Nationality,
                formerGod = rescue.Identity.FormerGod
            };
        }

        /// <summary>Étape 83 : ce que le guerrier allié est devenu, et le soldat ramené par les Asgard.</summary>
        private void CollectAllies(MissionReport report)
        {
            var map = FindAnyObjectByType<MissionMapBuilder>();
            if (map != null && map.Ally != null)
            {
                report.allyName = map.Ally.DisplayName;
                report.allyLost = map.Ally.IsEliminated;
            }
            foreach (Unit unit in FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                report.beamedName = unit.IsBeamedHome ? unit.DisplayName : report.beamedName;
            }
        }

        /// <summary>Étape 106 : le véhicule est rentré, détruit, ou laissé derrière une équipe qui s'est repliée.</summary>
        private void CollectVehicle(MissionReport report)
        {
            var map = FindAnyObjectByType<MissionMapBuilder>();
            Unit vehicle = map != null ? map.Vehicle : null;
            if (vehicle == null || !vehicle.TryGetComponent(out Health health))
            {
                return;
            }
            bool isHome = vehicle.IsEvacuated || mission.IsZoneSecured || (report.missionType == MissionType.BaseDefense && report.victory);
            report.vehicleSent = true;
            report.vehicleLost = vehicle.IsEliminated || health.IsDead || !isHome;
            report.vehicleWreck = report.vehicleLost && mission.IsZoneSecured;
            report.vehicleDamage = report.vehicleLost ? 0 : Mathf.Max(0, health.Max - health.Current);
        }

        /// <summary>Étape 89 : ce que l'Ashrak est devenu. Capturé, il doit encore arriver à la base.</summary>
        private void CollectAshrak(MissionReport report)
        {
            UnitCloak ashrak = FindAnyObjectByType<UnitCloak>(FindObjectsInactive.Include);
            if (ashrak == null)
            {
                return;
            }
            bool captured = report.capturedEnemies.Exists(prisoner => prisoner.typeKey == AshrakSpawn.Key);
            bool killed = !ashrak.Unit.IsDetained && ashrak.TryGetComponent(out Health health) && health.IsDead;
            report.ashrak = captured ? AshrakOutcome.Captured : killed ? AshrakOutcome.Killed : AshrakOutcome.Escaped;
        }

        /// <summary>Retour à la base (bouton de l'écran de fin de mission).</summary>
        public void ReturnToBase()
        {
            if (settings == null)
            {
                return;
            }
            if (CampaignSession.IsSimulation)
            {
                CampaignSession.End(); // étape 155 : pas de base, le menu principal montre le résultat
                SceneManager.LoadScene(settings.MainMenuScene);
                return;
            }
            SceneManager.LoadScene(settings.BaseScene);
        }

        /// <summary>Étape 140 : le F-302 appelé pendant la mission.</summary>
        private static void NoteAirSupport(MissionReport report)
        {
            var support = FindAnyObjectByType<AirSupportController>();
            report.airSupportUsed = support != null && support.IsUsed;
        }

        /// <summary>Étape 99 : épave du planeur abattu, ramassée quand la zone est sécurisée.</summary>
        private static void CollectWreck(MissionReport report)
        {
            var glider = FindAnyObjectByType<GliderController>();
            if (glider != null && glider.IsShotDown)
            {
                report.gliderWreck = true;
                report.naquadah += glider.Wreck.x;
                report.trinium += glider.Wreck.y;
            }
        }

        /// <summary>Étape 100 : pièce d'arme trouvée sur un officier ou dans une cache, si la zone est sécurisée.</summary>
        private void CollectModule(MissionReport report)
        {
            if (!report.victory || !mission.IsZoneSecured || CampaignSession.Current?.missionPlan == null)
            {
                return;
            }
            string id = CampaignModules.Draw(CampaignSession.Current, report, settings.ModuleRules, CampaignSession.Current.missionPlan.seed);
            if (id.Length > 0)
            {
                report.AddRecovered(id, CampaignArmory.GetItemName(settings.ArmoryRules, id));
            }
        }

        /// <summary>Étape 71 : caches prises, sauf si personne n'est rentré ; toutes celles qui restent si la zone est sécurisée.</summary>
        private void CollectCaches(MissionReport report)
        {
            var caches = FindAnyObjectByType<CacheController>();
            if (caches != null && report.endReason != MissionEndReason.SquadLost)
            {
                (report.cacheNaquadah, report.cacheTrinium) = caches.GetHaul(report.victory && mission.IsZoneSecured);
            }
        }

        /// <summary>Étape 155 : aucune campagne ne reçoit de bilan ; le résultat tient en une phrase, lue au menu principal.</summary>
        private void FinishSimulation(bool victory)
        {
            int enemies = 0, beaten = 0, lost = 0;
            foreach (Unit unit in FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                if (unit.Team == UnitTeam.Enemy && !excludedUnits.Contains(unit))
                {
                    enemies++;
                    beaten += IsDefeated(unit, out _) || unit.IsDetained ? 1 : 0;
                }
            }
            foreach (Unit soldier in soldierIds.Keys)
            {
                lost += soldier == null || soldier.IsEliminated ? 1 : 0;
            }
            TrainingSimulation.Finish(victory, turnManager != null ? turnManager.TurnNumber : 0, beaten, enemies, lost);
        }

        private void OnMissionEnded(MissionOutcome outcome)
        {
            if (!IsCampaignMission)
            {
                return;
            }
            if (CampaignSession.IsSimulation)
            {
                FinishSimulation(outcome == MissionOutcome.Victory);
                return;
            }

            var report = new MissionReport
            {
                victory = outcome == MissionOutcome.Victory,
                turns = turnManager != null ? turnManager.TurnNumber : 0,
                destination = CampaignSession.PendingDestination,
                missionType = mission.Type,
                endReason = mission.EndReason,
                condition = MissionConditions.Current,
                feats = TacticalFeats.Active != null ? TacticalFeats.Active.Done : TacticalFeat.None, // étape 114
                baseGeneratorLost = mission.Type == MissionType.BaseDefense && mission.IsObjectiveFailed
            };
            report.sentSoldierIds.AddRange(sentIds);
            if (report.victory && mission.IsZoneSecured)
            {
                CollectRecoveredItems(report); // rentrés par la porte sous le feu : personne n'a rien ramassé
                CollectWreck(report);
            }
            NoteAirSupport(report);
            CollectRescuedPrisoner(report);
            if (FindAnyObjectByType<EvacuationObjective>() is EvacuationObjective evacuation)
            {
                report.villagersTotal = evacuation.RealTotal; // étape 105
                report.villagersSaved = evacuation.GetFinalSaved(report.victory && mission.IsZoneSecured);
            }
            if (FindAnyObjectByType<StudyObjective>() is StudyObjective study)
            {
                report.slabsRead = study.GetFinalRead(report.victory && mission.IsZoneSecured); // étape 125
            }
            if (FindAnyObjectByType<EscortObjective>() is EscortObjective escort && escort.Envoy != null)
            {
                report.envoy = escort.Kind; // étape 154
                report.envoyName = escort.Envoy.DisplayName;
            }
            CollectCaches(report);
            if (report.endReason != MissionEndReason.SquadLost && FindAnyObjectByType<LootController>() is LootController loot)
            {
                loot.Report(report, report.victory && mission.IsZoneSecured); // étape 167
            }
            if (InhabitantController.Active != null)
            {
                report.inhabitants = InhabitantController.Active.CreateReport(report.victory && mission.IsZoneSecured, report.endReason != MissionEndReason.SquadLost); // étape 149
            }
            CollectModule(report);
            CollectCapturedEnemies(report);
            CollectAllies(report);
            CollectVehicle(report);
            CollectAshrak(report);
            var championWinners = new HashSet<Unit>();
            Dictionary<Unit, int> kills = CountKills(championWinners);
            foreach (KeyValuePair<Unit, int> pair in soldierIds)
            {
                var result = new SoldierMissionResult { soldierId = pair.Value };
                report.soldierResults.Add(result);
                if (pair.Key == null)
                {
                    report.deadSoldierIds.Add(pair.Value);
                    continue;
                }
                kills.TryGetValue(pair.Key, out result.kills);
                result.combat = CombatStats.Active != null ? CombatStats.Active.Find(pair.Key)?.Clone() ?? new CombatRecord() : new CombatRecord(); // étape 156
                result.downed = pair.Key.TryGetComponent(out UnitDowned downed) && downed.WasDowned;
                result.savedComrade = downed != null && downed.HasSavedComrade;
                result.defeatedChampion = championWinners.Contains(pair.Key);
                if (pair.Key.IsEliminated)
                {
                    // Laissé à terre, vivant : l'ennemi peut l'emmener (étape 63 ; CampaignCaptivity.ChooseCaptives décide).
                    (downed != null && downed.WasLeftBehind ? report.capturedSoldierIds : report.deadSoldierIds).Add(pair.Value);
                    continue;
                }
                if (pair.Key.TryGetComponent(out Health health))
                {
                    // Revenu à terre (victoire) : tous ses points de vie sont à soigner.
                    result.maxHealth = health.Max;
                    result.missingHealth = Mathf.Max(0, health.Max - health.Current);
                }
                if (pair.Key.TryGetComponent(out UnitGrenades grenades) && grenades.HasThrown && !grenades.Data.IsReusable)
                {
                    report.grenadeUserIds.Add(pair.Value);
                }
            }

            if (!CampaignSession.CompleteMission(report, settings.MissionDurationDays, settings.FundingRules, settings.MedicalRules,
                settings.ProgressionRules, settings.DiscoveryRules, settings.RewardRules, settings.TechnologyRules, settings.StoryRules))
            {
                return;
            }

            // Sauvegarde automatique « Retour de mission » (étape 36) ; en Ironman, quitter maintenant ne permet pas d'annuler les pertes.
            if (!CampaignSession.Checkpoint(SaveTrigger.MissionEnd, settings, (report.victory ? "Victoire" : report.endReason == MissionEndReason.Withdrawn ? "Repli" : "Défaite")
                + (string.IsNullOrEmpty(report.destination) ? string.Empty : " (" + report.destination + ")")))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde du retour de mission a échoué.", this);
            }
            Debug.Log(LogPrefix + CampaignRules.FormatMissionReport(CampaignSession.Current, report), this);
        }
    }
}
