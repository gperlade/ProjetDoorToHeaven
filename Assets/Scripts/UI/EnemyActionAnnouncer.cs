using System.Collections;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Annonce des tirs pendant le tour ennemi, placée sur le Canvas de l'interface, dans un bandeau sous « TOUR ENNEMI » :
    /// tirs des gardes (« Garde A tire sur Bravo (55 %) ») et tirs de réaction des soldats en vigilance
    /// (« Bravo : tir de réaction sur Garde A (40 %) ») , rechargements (« Garde A recharge ») et grenades (« Garde A lance une grenade »). L'annonce reste affichée jusqu'à la suivante,
    /// et disparaît à la fin du tour ennemi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyActionAnnouncer : MonoBehaviour
    {
        [Tooltip("Déroulé du tour ennemi à écouter. Si vide, il est recherché.")]
        [SerializeField] private EnemyTurnController enemyTurn;
        [Tooltip("Tirs de réaction à écouter (facultatif). Si vide, ils sont recherchés.")]
        [SerializeField] private ReactionFireController reactionFire;
        [Tooltip("Réaction des gardes à l'alerte (annonce « ENNEMIS REPÉRÉS »). Si vide, elle est recherchée.")]
        [SerializeField] private EnemyAlertReaction alertReaction;
        [Tooltip("Gestionnaire des tours (pour cacher l'annonce hors du tour ennemi). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Bandeau de l'annonce (caché hors annonce).")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text label;

        private EnemySkillController enemySkills;
        private ReinforcementController reinforcements;
        private GliderController glider;
        private AirSupportController airSupport;
        private readonly EnemyTurnRecap recap = new EnemyTurnRecap(); // étape 172

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(EnemyTurnController enemyTurnController, TurnManager turns, GameObject panelRoot, Text text,
            ReactionFireController reactionFireController = null, EnemyAlertReaction enemyAlertReaction = null)
        {
            alertReaction = enemyAlertReaction;
            reactionFire = reactionFireController;
            enemyTurn = enemyTurnController;
            turnManager = turns;
            panel = panelRoot;
            label = text;
        }

        private void Awake()
        {
            if (enemyTurn == null)
            {
                enemyTurn = FindAnyObjectByType<EnemyTurnController>();
            }
            enemySkills = FindAnyObjectByType<EnemySkillController>(); // étape 42 (facultatif)
            reinforcements = FindAnyObjectByType<ReinforcementController>(); // étape 43 (facultatif)
            glider = FindAnyObjectByType<GliderController>(); // étape 68 (facultatif)
            airSupport = FindAnyObjectByType<AirSupportController>(); // étape 140 (facultatif)
            if (reactionFire == null)
            {
                reactionFire = FindAnyObjectByType<ReactionFireController>();
            }
            if (alertReaction == null)
            {
                alertReaction = FindAnyObjectByType<EnemyAlertReaction>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (label != null)
            {
                RuntimeUi.Stretch(label.rectTransform, new Vector2(14f, 2f), new Vector2(-14f, -2f));
                RuntimeUi.ShrinkToFit(label, 18); // étape 158 : « LA PORTE S'ACTIVE : intrusion au prochain tour… » sortait du bandeau
            }
            Hide();
        }

        private void OnEnable()
        {
            EvacuationObjective.InfiltratorUnmasked += OnInfiltratorUnmasked;
            if (enemyTurn != null)
            {
                enemyTurn.ShotAnnounced += OnShotAnnounced;
                enemyTurn.ReloadAnnounced += OnReloadAnnounced;
                enemyTurn.GrenadeAnnounced += OnGrenadeAnnounced;
                enemyTurn.MeleeAnnounced += OnMeleeAnnounced;
                enemyTurn.RadioAlertAnnounced += OnRadioAlertAnnounced;
                enemyTurn.SwarmAlertAnnounced += OnSwarmAlertAnnounced;
                enemyTurn.HunterAnnounced += OnHunterAnnounced;
                enemyTurn.HuntAnnounced += OnHuntAnnounced; // étape 109
                enemyTurn.DecoyShotAnnounced += OnDecoyShotAnnounced;
                enemyTurn.ExplosiveShotAnnounced += OnExplosiveShotAnnounced;
                enemyTurn.HackedShotAnnounced += OnHackedShotAnnounced;
                enemyTurn.ControlledShotAnnounced += OnControlledShotAnnounced;
                enemyTurn.AimAnnounced += OnAimAnnounced; // étape 137
                enemyTurn.AimLostAnnounced += OnAimLostAnnounced;
                enemyTurn.StanceAnnounced += OnStanceAnnounced;
                enemyTurn.ObjectiveStrikeAnnounced += OnObjectiveStrikeAnnounced;
                enemyTurn.VillagerTakenAnnounced += OnVillagerTakenAnnounced;
            }
            if (enemySkills != null)
            {
                enemySkills.SkillAnnounced += OnSkillAnnounced;
            }
            if (reinforcements != null)
            {
                reinforcements.Announced += OnReinforcementsAnnounced;
                reinforcements.SpawnerLost += OnSpawnerLost;
            }
            if (glider != null)
            {
                glider.Announced += OnGliderAnnounced;
                glider.FiredUpon += OnGliderFiredUpon;
            }
            if (airSupport != null)
            {
                airSupport.Announced += OnAirSupportAnnounced; // étape 140
            }
            CacheController.Evacuated += OnCacheEvacuated;
            LootController.Dropped += OnLootDropped;
            LootController.Lost += OnLootLost;
            IrisConsole.Closed += OnIrisClosed;
            GateVortex.Swept += OnVortexSwept;
            EmergencyBeam.Used += OnBeamUsed;
            if (reactionFire != null)
            {
                reactionFire.ReactionShotAnnounced += OnReactionShotAnnounced;
                reactionFire.ReactionEnded += OnReactionEnded;
            }
            if (alertReaction != null)
            {
                alertReaction.ReactionAnnounced += OnAlertReactionAnnounced;
                alertReaction.ReactionEnded += Hide;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            EvacuationObjective.InfiltratorUnmasked -= OnInfiltratorUnmasked;
            recap.Clear();
            if (enemyTurn != null)
            {
                enemyTurn.ShotAnnounced -= OnShotAnnounced;
                enemyTurn.ReloadAnnounced -= OnReloadAnnounced;
                enemyTurn.GrenadeAnnounced -= OnGrenadeAnnounced;
                enemyTurn.MeleeAnnounced -= OnMeleeAnnounced;
                enemyTurn.RadioAlertAnnounced -= OnRadioAlertAnnounced;
                enemyTurn.SwarmAlertAnnounced -= OnSwarmAlertAnnounced;
                enemyTurn.HunterAnnounced -= OnHunterAnnounced;
                enemyTurn.HuntAnnounced -= OnHuntAnnounced;
                enemyTurn.DecoyShotAnnounced -= OnDecoyShotAnnounced;
                enemyTurn.ExplosiveShotAnnounced -= OnExplosiveShotAnnounced;
                enemyTurn.HackedShotAnnounced -= OnHackedShotAnnounced;
                enemyTurn.ControlledShotAnnounced -= OnControlledShotAnnounced;
                enemyTurn.AimAnnounced -= OnAimAnnounced;
                enemyTurn.AimLostAnnounced -= OnAimLostAnnounced;
                enemyTurn.StanceAnnounced -= OnStanceAnnounced;
                enemyTurn.ObjectiveStrikeAnnounced -= OnObjectiveStrikeAnnounced;
                enemyTurn.VillagerTakenAnnounced -= OnVillagerTakenAnnounced;
            }
            if (enemySkills != null)
            {
                enemySkills.SkillAnnounced -= OnSkillAnnounced;
            }
            if (reinforcements != null)
            {
                reinforcements.Announced -= OnReinforcementsAnnounced;
                reinforcements.SpawnerLost -= OnSpawnerLost;
            }
            if (glider != null)
            {
                glider.Announced -= OnGliderAnnounced;
                glider.FiredUpon -= OnGliderFiredUpon;
            }
            if (airSupport != null)
            {
                airSupport.Announced -= OnAirSupportAnnounced;
            }
            CacheController.Evacuated -= OnCacheEvacuated;
            LootController.Dropped -= OnLootDropped;
            LootController.Lost -= OnLootLost;
            IrisConsole.Closed -= OnIrisClosed;
            GateVortex.Swept -= OnVortexSwept;
            EmergencyBeam.Used -= OnBeamUsed;
            if (reactionFire != null)
            {
                reactionFire.ReactionShotAnnounced -= OnReactionShotAnnounced;
                reactionFire.ReactionEnded -= OnReactionEnded;
            }
            if (alertReaction != null)
            {
                alertReaction.ReactionAnnounced -= OnAlertReactionAnnounced;
                alertReaction.ReactionEnded -= Hide;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        /// <summary>Texte de l'annonce d'un tir de garde : « Garde A tire sur Bravo (55 %) ».</summary>
        public static string FormatEnemyShot(string shooterName, string targetName, int hitChance)
        {
            return $"{shooterName} tire sur {targetName} ({hitChance} %)";
        }

        /// <summary>Texte de l'annonce d'une grenade de garde : « Garde A lance une grenade (2 soldats visés) ».</summary>
        public static string FormatGrenade(string throwerName, int soldiersInBlast)
        {
            return soldiersInBlast > 1
                ? $"{throwerName} lance une grenade ({soldiersInBlast} soldats visés)"
                : $"{throwerName} lance une grenade";
        }

        /// <summary>Texte de l'annonce d'un coup au corps à corps : « Unas D frappe Bravo (Griffes) » (étape 38).</summary>
        public static string FormatMelee(string attackerName, string targetName, string attackName)
        {
            return string.IsNullOrEmpty(attackName)
                ? $"{attackerName} frappe {targetName}"
                : $"{attackerName} frappe {targetName} ({attackName})";
        }

        private void OnMeleeAnnounced(Unit attacker, Unit target, string attackName)
        {
            if (attacker != null && target != null)
            {
                Show(FormatMelee(attacker.DisplayName, target.DisplayName, attackName));
            }
        }

        /// <summary>Texte d'un tir sur un leurre (étape 90) : « Jaffa A tire sur le leurre ».</summary>
        public static string FormatDecoyShot(string shooterName) => $"{shooterName} tire sur le leurre";

        private void OnDecoyShotAnnounced(Unit shooter) => Show(FormatDecoyShot(shooter.DisplayName));

        /// <summary>Texte d'un tir sur une couverture explosive (étape 102) : « Jaffa A vise : conteneur de naquadah ».</summary>
        public static string FormatExplosiveShot(string shooterName, string coverName)
        {
            return $"{shooterName} vise : {(coverName.Length > 0 ? char.ToLowerInvariant(coverName[0]) + coverName.Substring(1) : coverName)}";
        }

        private void OnExplosiveShotAnnounced(Unit shooter, ExplosiveCover cover, int soldiersHit) => Show(FormatExplosiveShot(shooter.DisplayName, cover.DisplayName));

        /// <summary>Texte du tir d'un canon piraté (étape 94) : « Canon piraté : tir sur Jaffa A (65 %) ».</summary>
        public static string FormatHackedShot(string targetName, int hitChance) => $"Canon piraté : tir sur {targetName} ({hitChance} %)";

        private void OnHackedShotAnnounced(Unit cannon, Unit target, int hitChance) => Show(FormatHackedShot(target.DisplayName, hitChance));

        /// <summary>Tireur d'élite (étape 137) : « Tireur d'élite A vise Bravo : il tirera au prochain tour ».</summary>
        public static string FormatAim(string shooterName, string targetName) => $"{shooterName} vise {targetName} : il tirera au prochain tour";

        /// <summary>« Tireur d'élite A a perdu Bravo de vue ».</summary>
        public static string FormatAimLost(string shooterName, string targetName) => $"{shooterName} a perdu {targetName} de vue";

        private void OnAimAnnounced(Unit shooter, Unit target) => Show(FormatAim(shooter.DisplayName, target.DisplayName));

        private void OnAimLostAnnounced(Unit shooter, Unit target) => Show(FormatAimLost(shooter.DisplayName, target.DisplayName));

        /// <summary>Texte du tir d'un soldat contrôlé (étape 119) : « Bravo, sous Nish'ta, tire sur Alpha (65 %) ».</summary>
        public static string FormatControlledShot(string soldierName, string targetName, int hitChance)
        {
            return $"{soldierName}, sous Nish'ta, tire sur {targetName} ({hitChance} %)";
        }

        private void OnControlledShotAnnounced(Unit soldier, Unit target, int hitChance)
        {
            Show(FormatControlledShot(soldier.DisplayName, target.DisplayName, hitChance));
        }

        /// <summary>Texte de l'entrée en chasse de l'Ashrak (étape 89) : « UN ASHRAK EST ICI, INVISIBLE — il vient pour Bravo ».</summary>
        public static string FormatHunter(string preyName)
        {
            return "UN ASHRAK EST ICI, INVISIBLE" + (string.IsNullOrEmpty(preyName) ? string.Empty : $" — il vient pour {preyName}");
        }

        private void OnHunterAnnounced(Unit hunter)
        {
            Show(FormatHunter(hunter.TryGetComponent(out UnitCloak cloak) && cloak.Prey != null ? cloak.Prey.DisplayName : string.Empty));
        }

        /// <summary>Texte d'un coup sur l'objectif défendu (étape 49) : « Guerrier jaffa A frappe le générateur (−3) ».</summary>
        public static string FormatObjectiveStrike(string attackerName, int damage)
        {
            return $"{attackerName} frappe le générateur (−{damage})";
        }

        private void OnObjectiveStrikeAnnounced(Unit attacker, int damage)
        {
            if (attacker != null)
            {
                Show(FormatObjectiveStrike(attacker.DisplayName, damage));
            }
        }

        /// <summary>Rafle dans un village (étape 105) : « Guerrier jaffa A emmène un villageois ».</summary>
        public static string FormatVillagerTaken(string enemyName) => $"{enemyName} emmène un villageois";

        private void OnVillagerTakenAnnounced(Unit enemy) => Show(FormatVillagerTaken(enemy.DisplayName));

        /// <summary>Vortex de la porte (étape 142) : « LE VORTEX EMPORTE Jaffa A et Jaffa B ».</summary>
        private void OnVortexSwept(System.Collections.Generic.IReadOnlyList<Unit> victims) => Show("LE VORTEX EMPORTE " + GateVortex.FormatNames(victims));

        /// <summary>Texte de l'annonce d'un rechargement : « Garde A recharge ».</summary>
        public static string FormatReload(string unitName)
        {
            return $"{unitName} recharge";
        }

        /// <summary>Texte de l'annonce d'un tir de réaction : « Bravo : tir de réaction sur Garde A (40 %) ».</summary>
        public static string FormatReactionShot(string soldierName, string guardName, int hitChance)
        {
            return $"{soldierName} : tir de réaction sur {guardName} ({hitChance} %)";
        }

        private void OnShotAnnounced(Unit shooter, Unit target, int hitChance)
        {
            if (shooter != null && target != null)
            {
                Show(FormatEnemyShot(shooter.DisplayName, target.DisplayName, hitChance));
            }
        }

        private void OnGrenadeAnnounced(Unit thrower, int soldiersInBlast)
        {
            if (thrower != null)
            {
                Show(FormatGrenade(thrower.DisplayName, soldiersInBlast));
            }
        }

        private void OnReloadAnnounced(Unit unit)
        {
            if (unit != null)
            {
                Show(FormatReload(unit.DisplayName));
            }
        }

        /// <summary>Texte d'une compétence ennemie (étape 42) : « Officier jaffa C : Désignation sur Bravo ».</summary>
        public static string FormatSkill(string userName, string targetName, string skillName)
        {
            return string.IsNullOrEmpty(targetName) ? userName + " : " + skillName : userName + " : " + skillName + " sur " + targetName;
        }

        /// <summary>Texte d'une posture ennemie (étape 42) : « Garde A se met en vigilance », « Garde A se met à l'abri ».</summary>
        public static string FormatStance(string unitName, EnemyActionKind stance)
        {
            return unitName + (stance == EnemyActionKind.Hunker ? " se met à l'abri" : " se met en vigilance");
        }

        private void OnSkillAnnounced(Unit user, Unit target, SkillData skill)
        {
            if (user != null && skill != null)
            {
                string chance = skill.Kind == SkillKind.Nishta && target != null ? $" ({NishtaRules.GetChance(target)} %)" : string.Empty; // étape 119
                Show(FormatSkill(user.DisplayName, target != null ? target.DisplayName : string.Empty, skill.DisplayName) + chance);
            }
        }

        private void OnStanceAnnounced(Unit unit, EnemyActionKind stance)
        {
            if (unit != null)
            {
                Show(FormatStance(unit.DisplayName, stance));
            }
        }

        /// <summary>Tir de réaction d'un ennemi pendant le tour du joueur (étape 42) : l'annonce disparaît une fois le tir résolu.</summary>
        private void OnReactionEnded()
        {
            if (turnManager == null || turnManager.Phase == TurnPhase.Player)
            {
                Hide();
            }
        }

        /// <summary>Annonce d'un groupe qui passe en alerte pendant le tour du joueur.</summary>
        public const string AlertReactionText = "ENNEMIS REPÉRÉS";

        /// <summary>Annonce d'une sentinelle qui passe en alerte (étape 41) : le joueur a la fin de son tour pour réagir.</summary>
        public const string SentinelAlertText = "SENTINELLES : empêchez-les de donner l'alerte ce tour-ci";

        /// <summary>Annonce de l'alerte radio, au début du tour ennemi.</summary>
        public const string RadioAlertText = "ALERTE RADIO : tous les ennemis sont prévenus";
        /// <summary>Texte affiché quand les derniers ennemis cherchent l'escouade (étape 109).</summary>
        public const string HuntText = "DERNIERS ENNEMIS : ils viennent vers vous";

        /// <summary>Pensée commune des Réplicateurs (public pour les tests, étape 85).</summary>
        public const string SwarmAlertText = "PENSÉE COMMUNE : tout l'essaim sait où vous êtes";

        /// <summary>Annonce des anneaux qui s'allument (étape 43) : le joueur a un tour pour réagir.</summary>
        public const string RingsWarningText = "ANNEAUX DE TRANSPORT : renforts ennemis au prochain tour";

        /// <summary>Annonce de l'arrivée d'une vague de renforts.</summary>
        public const string RingsArrivalText = "RENFORTS ENNEMIS";

        /// <summary>Défense de la base (étape 56) : les chevrons s'allument, puis la vague passe la porte.</summary>
        public const string GateWarningText = "LA PORTE S'ACTIVE : intrusion au prochain tour, éloignez-vous de l'anneau";
        public const string GateArrivalText = "INTRUSION : ils passent la porte";

        /// <summary>Planeur de la mort (étape 68) : bande marquée, puis passage.</summary>
        public const string GliderWarningText = "PLANEUR DE LA MORT : il mitraillera la zone rouge au prochain tour";
        public const string GliderStrikeText = "Le planeur ouvre le feu";

        /// <summary>Appui aérien de la base (étape 140).</summary>
        public const string AirSupportCalledText = "F-302 EN ROUTE : il mitraillera la bande dorée à la fin du tour";
        public const string AirSupportStrikeText = "Le F-302 ouvre le feu";

        private void OnAirSupportAnnounced(bool isCall) => Show(isCall ? AirSupportCalledText : AirSupportStrikeText);

        /// <summary>Iris fermé sur une vague (étape 72).</summary>
        public const string IrisText = "L'iris se ferme : la vague ennemie s'écrase dessus";

        private void OnIrisClosed(IrisConsole console) => Show(IrisText);

        /// <summary>Rayon des Asgard (étape 83) : « Bravo est ramené à l'infirmerie par les Asgard ».</summary>
        public static string FormatBeam(string soldierName) => $"{soldierName} est ramené à l'infirmerie par les Asgard";

        private void OnBeamUsed(Unit unit) => Show(FormatBeam(unit.DisplayName));

        /// <summary>Cache ennemie évacuée (étape 71).</summary>
        public const string CacheLostText = "L'ennemi évacue une de ses caches";

        private void OnCacheEvacuated(MissionCache cache) => Show(CacheLostText);

        /// <summary>Butin d'un ennemi (étape 167).</summary>
        private void OnLootDropped(LootDrop drop, int turns) => Show(LootRules.FormatDropped(drop.Loot.Kind, turns));

        private void OnLootLost(LootDrop drop) => Show(LootRules.LostText);

        /// <summary>Tirs des soldats en vigilance sur le planeur (étape 99).</summary>
        public static string FormatGliderVolley(int damage, int hull)
        {
            return hull <= 0 ? "PLANEUR ABATTU" : damage > 0 ? $"Le planeur est touché : {damage} dégâts, coque {hull}" : "Les tirs manquent le planeur";
        }

        private void OnGliderFiredUpon(int damage, int hull) => Show(FormatGliderVolley(damage, hull));

        private void OnGliderAnnounced(bool isWarning) => Show(isWarning ? GliderWarningText : GliderStrikeText);

        /// <summary>Réplicateurs (étape 85) : la Mère assemble une série, puis elle est prête ; ou bien la Mère vient d'être détruite.</summary>
        public const string CopiesWarningText = "LA MÈRE ASSEMBLE DES BLOCS : de nouveaux Réplicateurs au prochain tour";
        public const string CopiesArrivalText = "DE NOUVEAUX RÉPLICATEURS SONT PRÊTS";
        public const string MotherLostText = "LA MÈRE EST DÉTRUITE : elle ne fabriquera plus rien";

        private void OnSpawnerLost() => Show(MotherLostText);

        private void OnReinforcementsAnnounced(bool isWarning)
        {
            if (reinforcements != null && reinforcements.UsesSpawner)
            {
                Show(isWarning ? CopiesWarningText : CopiesArrivalText);
                return;
            }
            if (reinforcements != null && reinforcements.UsesGate)
            {
                Show(isWarning ? GateWarningText : GateArrivalText);
                return;
            }
            Show(isWarning ? RingsWarningText : RingsArrivalText);
        }

        private void OnAlertReactionAnnounced(int groupId)
        {
            bool isSentinel = alertReaction != null && alertReaction.TryGetComponent(out EnemyAwareness awareness)
                && awareness.GetBehavior(groupId) == EnemyGroupBehavior.Sentinel;
            Show(isSentinel ? SentinelAlertText : AlertReactionText);
        }

        private void OnHuntAnnounced()
        {
            Show(HuntText);
        }

        private void OnRadioAlertAnnounced()
        {
            Show(RadioAlertText);
        }

        private void OnSwarmAlertAnnounced()
        {
            Show(SwarmAlertText);
        }

        private void OnReactionShotAnnounced(Unit soldier, Unit guard, int hitChance)
        {
            if (soldier != null && guard != null)
            {
                Show(FormatReactionShot(soldier.DisplayName, guard.DisplayName, hitChance));
            }
        }

        public const string InfiltratorText = "UN GOA'ULD PARMI EUX !";
        /// <summary>Durée d'une annonce faite pendant le tour du joueur, où aucune autre ne la remplace.</summary>
        private const float BriefDuration = 4f;
        /// <summary>Bilan du tour ennemi (étape 172) : le temps de le lire en reprenant la main.</summary>
        internal float RecapDuration { get; set; } = 7f;

        private void OnInfiltratorUnmasked(Unit enemy) => Show(InfiltratorText);

        /// <summary>Numéro de l'annonce affichée : une ancienne ne doit pas effacer une plus récente, même quand les deux disent la même chose.</summary>
        private int shown;

        private IEnumerator HideLater(int number, float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            if (number == shown)
            {
                Hide();
            }
        }

        private void Show(string text)
        {
            CombatLog.Add(text); // étape 128
            Display(text, BriefDuration);
        }

        /// <summary>Pendant le tour ennemi, l'annonce reste jusqu'à la suivante ; pendant le nôtre, elle s'efface toute seule.</summary>
        private void Display(string text, float duration)
        {
            if (panel == null || label == null)
            {
                return;
            }

            shown++;
            label.text = text;
            panel.SetActive(true);
            if (isActiveAndEnabled && (turnManager == null || turnManager.Phase != TurnPhase.Enemy))
            {
                StartCoroutine(HideLater(shown, duration));
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Enemy)
            {
                recap.Begin(FindObjectsByType<Unit>());
                return;
            }
            Hide();
            string text = phase == TurnPhase.Player ? recap.End() : string.Empty; // étape 172 ; le journal du combat a déjà le détail
            if (text.Length > 0)
            {
                Display(text, RecapDuration);
            }
        }

        private void Hide()
        {
            if (panel != null)
            {
                panel.SetActive(false);
            }
        }
    }
}
