using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Panneau OBJECTIF (étape 40d), placé sur le Canvas "TacticalHud" : type de mission, consigne du moment, tours restants
    /// (en rouge pour les deux derniers) et état de la porte ; repères au-dessus de l'objectif et de la sortie, gardés au bord de l'écran
    /// quand ils sont hors champ. Mis à jour aux changements de tour et d'état.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObjectiveHud : MonoBehaviour
    {
        /// <summary>Tours restants à partir desquels le compte s'affiche en rouge.</summary>
        public const int UrgentTurns = 2;

        [SerializeField] private MissionMapBuilder map;
        [SerializeField] private MissionController mission;
        [SerializeField] private ExtractionController extraction;
        [SerializeField] private TurnManager turnManager;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text bodyLabel;
        [Tooltip("Repères (textes du Canvas) de l'objectif et de la sortie.")]
        [SerializeField] private Text objectiveMarker;
        [SerializeField] private Text exitMarker;
        [Tooltip("Marge des repères au bord de l'écran, en pixels.")]
        [SerializeField, Min(0f)] private float screenMargin = 70f;

        /// <summary>Planeur annoncé (étape 68), et de quoi l'abattre (étape 99).</summary>
        public static string FormatGlider(int hull)
        {
            return $"<color=#FF6A55><b>Planeur en approche (coque {hull}) : quittez la zone rouge, ou tirez-lui dessus en vigilance à ciel ouvert</b></color>";
        }

        public const string CopiesText = "<color=#FF6A55><b>La Mère assemble des Réplicateurs : prêts à la fin de ce tour</b></color>";
        /// <summary>Rappel pendant le tour d'avertissement des anneaux de transport (étape 43).</summary>
        public const string ReinforcementsText = "<color=#FF6A55><b>Anneaux allumés : renforts à la fin de ce tour</b></color>";
        /// <summary>Même rappel dans la base attaquée (étape 56) : les chevrons sont allumés.</summary>
        public const string GateIntrusionText = "<color=#FF6A55><b>La porte s'active : intrusion à la fin de ce tour</b></color>";

        /// <summary>L'iris peut arrêter la vague annoncée (étape 72).</summary>
        public const string IrisText = "<color=#E8D27A>Iris prêt : console de la salle de contrôle</color>";

        private MissionObjective objective;
        private ReinforcementController reinforcements;
        private GliderController glider;
        private CacheController caches; // étape 71
        private InhabitantController inhabitants; // étape 149
        private IrisConsole iris; // étape 72
        private readonly List<Text> cacheMarkers = new List<Text>();
        private readonly List<string> cacheTexts = new List<string>();

        private const int CacheMarkerSize = 17;
        private static readonly Color NaquadahMarkerColor = new Color(1f, 0.62f, 0.25f);
        private static readonly Color TriniumMarkerColor = new Color(0.55f, 0.85f, 1f);

        private Camera mainCamera;
        private float panelHeight; // hauteur réglée dans la scène

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(MissionMapBuilder mapBuilder, MissionController missionController, ExtractionController extractionController,
            TurnManager turns, Text title, Text body, Text objectiveLabel, Text exitLabel)
        {
            map = mapBuilder;
            mission = missionController;
            extraction = extractionController;
            turnManager = turns;
            titleLabel = title;
            bodyLabel = body;
            objectiveMarker = objectiveLabel;
            exitMarker = exitLabel;
        }

        /// <summary>« Tours restants : 5 », « DERNIER TOUR » (rouge), vide sans limite.</summary>
        public static string FormatTurnsLeft(int turnsLeft)
        {
            if (turnsLeft <= 0)
            {
                return string.Empty;
            }
            string text = turnsLeft == 1 ? "DERNIER TOUR" : $"Tours restants : {turnsLeft}";
            return turnsLeft <= UrgentTurns ? $"<color=#FF6A55><b>{text}</b></color>" : $"<b>{text}</b>";
        }

        /// <summary>État de la porte : comment rentrer.</summary>
        public static string FormatGate(bool hasGate, bool open)
        {
            if (!hasGate)
            {
                return string.Empty;
            }
            return open ? "<color=#7FC4FF>Porte ouverte : la zone bleue permet de rentrer.</color>"
                : "<color=#9AA4AE>Porte fermée : le DHD la rouvre pour rentrer.</color>";
        }

        private void Awake()
        {
            SetActive(objectiveMarker, false);
            SetActive(exitMarker, false);
        }

        // Start : la carte et l'objectif ont été créés dans l'Awake de MissionMapBuilder.
        private void Start()
        {
            if (map == null)
            {
                map = FindAnyObjectByType<MissionMapBuilder>();
            }
            objective = map != null ? map.Objective : null;
            reinforcements = FindAnyObjectByType<ReinforcementController>();
            glider = FindAnyObjectByType<GliderController>();
            if (glider != null)
            {
                glider.Announced += OnGliderAnnounced;
            }
            iris = map != null ? map.Iris : null;
            IrisConsole.Closed += OnIrisClosed;
            if (reinforcements != null)
            {
                reinforcements.SpawnerLost += Refresh; // étape 85
            }
            caches = map != null ? map.Caches : null;
            if (caches != null)
            {
                caches.Changed += Refresh;
                CreateCacheMarkers();
            }
            inhabitants = map != null ? map.Inhabitants : null;
            if (inhabitants != null)
            {
                inhabitants.Changed += Refresh;
                if (objectiveMarker != null)
                {
                    InhabitantLabels.Create(objectiveMarker, inhabitants, mission);
                }
            }
            // Étape 77 : toit ou intérieur du bâtiment survolé.
            RoofVisibilityController roofs = FindAnyObjectByType<RoofVisibilityController>();
            if (roofs != null && objectiveMarker != null)
            {
                FloorHintHud.Create(objectiveMarker, roofs);
            }
            if (FieldDevices.Active != null && objectiveMarker != null)
            {
                FieldDeviceLabels.Create(objectiveMarker, FieldDevices.Active); // étape 90
            }
            if (objectiveMarker != null)
            {
                VeilView.Create(objectiveMarker); // étape 118
                NishtaView.Create(objectiveMarker); // étape 119
                SurrenderLabel.Create(objectiveMarker, FindAnyObjectByType<InteractController>()); // étape 139
            }
            if (map != null && map.Rings != null && objectiveMarker != null)
            {
                RingPadLabels.Create(objectiveMarker, map.Rings); // étape 97
            }
            if (map != null && map.Loot != null && objectiveMarker != null)
            {
                LootLabels.Create(objectiveMarker, map.Loot, mission); // étape 167
            }
            if (objective is EvacuationObjective evacuation && objectiveMarker != null)
            {
                VillagerLabels.Create(objectiveMarker, evacuation); // étape 105
            }
            if (objective is StudyObjective study && objectiveMarker != null)
            {
                SlabLabels.Create(objectiveMarker, study, mission); // étape 125
            }
            // Étape 101 : trajet proposé devant un ennemi en vigilance.
            var reactions = FindAnyObjectByType<ReactionFireController>();
            var moves = FindAnyObjectByType<UnitMoveController>();
            var unitSelection = FindAnyObjectByType<UnitSelectionController>();
            if (reactions != null && moves != null && unitSelection != null && objectiveMarker != null)
            {
                ReactionWarningHud.Create(objectiveMarker, reactions, moves, unitSelection);
            }
            // Étape 142 : cases balayées par le vortex de la porte.
            if (map != null && map.Vortex != null && extraction != null && unitSelection != null && objectiveMarker != null)
            {
                var returnZone = FindAnyObjectByType<ExtractionZoneView>();
                GateVortexView.Create(objectiveMarker, map.Vortex, extraction, extraction.ArrivalZone, unitSelection,
                    returnZone != null ? returnZone.GetComponent<MeshRenderer>().sharedMaterial : null);
            }
            // Étape 137 : soldat visé par un tireur d'élite.
            var enemyTurn = FindAnyObjectByType<EnemyTurnController>();
            if (enemyTurn != null && moves != null && unitSelection != null && objectiveMarker != null)
            {
                PreparedShotView.Create(objectiveMarker, enemyTurn, moves, unitSelection);
            }
            // Étape 133 : chances de tir depuis la case survolée.
            var sightPreview = FindAnyObjectByType<LineOfSightPreviewView>();
            if (sightPreview != null && moves != null && objectiveMarker != null)
            {
                MoveShotPreviewHud.Create(objectiveMarker, sightPreview, moves);
                // Étape 173 : soldats à découvert, sur leurs vignettes.
                var gridManager = FindAnyObjectByType<GridManager>();
                if (gridManager != null)
                {
                    SquadExposure.Create(gridManager, sightPreview.Enemies, sightPreview.SightBlockingLayers);
                }
            }
            // Étape 153 : ennemis en vue, et flèches vers ceux qui sont hors de l'image.
            var targeting = FindAnyObjectByType<TargetingController>();
            if (targeting != null && unitSelection != null && objectiveMarker != null)
            {
                EnemiesInViewHud.Create(objectiveMarker, targeting, unitSelection, turnManager, mission);
            }
            // Étape 79 : approche discrète.
            if (SquadConcealment.Active != null && SquadConcealment.Active.IsConcealed && objectiveMarker != null)
            {
                ConcealmentHud.Create(objectiveMarker, SquadConcealment.Active, FindAnyObjectByType<UnitMoveController>(), turnManager);
            }
            if (objective != null)
            {
                objective.Changed += Refresh;
            }
            if (extraction != null)
            {
                extraction.GateOpened += Refresh;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (glider != null)
            {
                glider.Announced -= OnGliderAnnounced;
            }
            IrisConsole.Closed -= OnIrisClosed;
            if (reinforcements != null)
            {
                reinforcements.SpawnerLost -= Refresh;
            }
            if (caches != null)
            {
                caches.Changed -= Refresh;
            }
            if (inhabitants != null)
            {
                inhabitants.Changed -= Refresh;
            }
            if (objective != null)
            {
                objective.Changed -= Refresh;
            }
            if (extraction != null)
            {
                extraction.GateOpened -= Refresh;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        /// <summary>Étape 71 : un repère par coffre, copie plus petite de celui de l'objectif.</summary>
        private void CreateCacheMarkers()
        {
            foreach (MissionCache cache in caches.Caches)
            {
                if (objectiveMarker == null)
                {
                    return;
                }
                Text marker = Instantiate(objectiveMarker, objectiveMarker.transform.parent);
                marker.name = "CacheMarker_" + (cacheMarkers.Count + 1);
                marker.transform.SetSiblingIndex(objectiveMarker.transform.GetSiblingIndex()); // sous les panneaux, comme l'original
                marker.fontSize = CacheMarkerSize;
                marker.color = cache.Naquadah > 0 ? NaquadahMarkerColor : TriniumMarkerColor;
                cacheMarkers.Add(marker);
                cacheTexts.Add(string.Empty);
            }
        }

        private void OnPhaseChanged(TurnPhase phase) => Refresh();

        private void OnIrisClosed(IrisConsole console) => Refresh();

        private void OnGliderAnnounced(bool isWarning) => Refresh();

        private void Refresh()
        {
            MissionType type = mission != null ? mission.Type : MissionType.Elimination;
            if (titleLabel != null)
            {
                titleLabel.text = MissionTypeRules.GetName(type).ToUpperInvariant();
            }
            if (bodyLabel == null)
            {
                return;
            }
            string text = objective != null ? objective.Describe() : MissionTypeRules.GetBriefing(type);
            string turns = objective != null ? FormatTurnsLeft(objective.TurnsLeft) : string.Empty;
            string gate = extraction != null ? FormatGate(extraction.HasGate, extraction.IsGateOpen) : string.Empty;
            string warning = reinforcements != null && reinforcements.IsIncoming ? "\n" + (reinforcements.UsesGate ? GateIntrusionText : reinforcements.UsesSpawner ? CopiesText : ReinforcementsText) : string.Empty;
            if (iris != null && iris.IsUsable)
            {
                warning += "\n" + IrisText;
            }
            if (objective is DefenseObjective defense && (defense.IsBase || !defense.IsOver) && reinforcements != null)
            {
                warning = "\n" + DefenseRules.FormatWaves(reinforcements.WavesLeft) + warning; // étape 49
            }
            warning += glider != null && glider.IsIncoming ? "\n" + FormatGlider(glider.Hull) : string.Empty;
            for (int i = 0; i < cacheTexts.Count; i++)
            {
                cacheTexts[i] = caches.Caches[i].GetMarkerText(turnManager != null ? turnManager.TurnNumber : 1);
            }
            string cacheText = caches != null ? CacheRules.FormatHud(caches.Remaining, caches.NextTurnsLeft) : string.Empty;
            string people = inhabitants != null ? inhabitants.FormatHud() : string.Empty;
            cacheText += people.Length > 0 ? (cacheText.Length > 0 ? "\n" : string.Empty) + people : string.Empty;
            string condition = MissionConditionRules.Format(MissionConditions.Current); // étape 93
            if (condition.Length > 0)
            {
                text += $"\n<color={Campaign.CampaignProbe.ConditionColor}>{condition}</color>";
            }
            bodyLabel.text = text + warning + (turns.Length > 0 ? "\n" + turns : string.Empty) + (cacheText.Length > 0 ? "\n" + cacheText : string.Empty) + (gate.Length > 0 ? "\n" + gate : string.Empty);
            FitPanel();
        }

        /// <summary>Le panneau s'allonge vers le bas quand plusieurs avertissements se suivent, sans jamais être plus petit qu'au départ.</summary>
        private void FitPanel()
        {
            var panel = bodyLabel.rectTransform.parent as RectTransform;
            if (panel == null)
            {
                return;
            }
            if (panelHeight <= 0f)
            {
                panelHeight = panel.rect.height;
            }
            // offsetMin.y et offsetMax.y : marges du texte dans le panneau.
            float needed = bodyLabel.preferredHeight + bodyLabel.rectTransform.offsetMin.y - bodyLabel.rectTransform.offsetMax.y;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(panelHeight, needed));
        }

        private void LateUpdate()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            bool playing = mission == null || mission.Outcome == MissionOutcome.InProgress;
            string objectiveText = playing && objective != null ? objective.MarkerText : string.Empty;
            Place(objectiveMarker, objectiveText, objective != null ? objective.MarkerPosition : Vector3.zero);

            for (int i = 0; i < cacheMarkers.Count; i++)
            {
                Place(cacheMarkers[i], playing ? cacheTexts[i] : string.Empty, caches.Caches[i].MarkerPosition);
            }

            // La sortie n'est signalée que lorsqu'il est temps de rentrer, ou une fois la porte ouverte.
            bool showExit = playing && extraction != null && extraction.HasGate
                && (extraction.IsGateOpen || (objective != null && objective.ShouldLeave));
            string exitText = !showExit ? string.Empty : extraction.IsGateOpen ? "PORTE" : "DHD";
            Vector3 exitPosition = !showExit ? Vector3.zero
                : extraction.IsGateOpen ? extraction.GatePosition + Vector3.up * 6.5f : extraction.DialPosition + Vector3.up * 1.8f;
            Place(exitMarker, exitText, exitPosition);
        }

        /// <summary>Texte au-dessus d'un point de la scène ; hors champ, il reste au bord de l'écran, du bon côté.</summary>
        private void Place(Text marker, string text, Vector3 worldPosition)
        {
            bool visible = marker != null && mainCamera != null && !string.IsNullOrEmpty(text);
            SetActive(marker, visible);
            if (!visible)
            {
                return;
            }
            Vector3 screen = mainCamera.WorldToScreenPoint(worldPosition);
            Vector2 clamped = ClampToScreen(screen, Screen.width, Screen.height, screenMargin);
            marker.rectTransform.position = new Vector3(clamped.x, clamped.y, 0f);
            string shown = text + "\n▼";
            if (marker.text != shown)
            {
                marker.text = shown;
            }
        }

        /// <summary>
        /// Ramène un point projeté dans l'écran, avec une marge. Derrière la caméra (z négatif), la projection est inversée :
        /// le point est retourné puis poussé au bord bas de l'écran.
        /// </summary>
        public static Vector2 ClampToScreen(Vector3 screen, float width, float height, float margin)
        {
            if (screen.z < 0f)
            {
                screen.x = width - screen.x;
                screen.y = 0f;
            }
            return new Vector2(Mathf.Clamp(screen.x, margin, Mathf.Max(margin, width - margin)),
                Mathf.Clamp(screen.y, margin, Mathf.Max(margin, height - margin)));
        }

        private static void SetActive(Text target, bool active)
        {
            if (target != null && target.gameObject.activeSelf != active)
            {
                target.gameObject.SetActive(active);
            }
        }
    }
}
