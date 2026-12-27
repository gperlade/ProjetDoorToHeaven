using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Ennemis en vue (étape 153) : hors visée, la rangée du ciblage rapide montre tous les ennemis que voit l'escouade, avec la chance de
    /// toucher du soldat sélectionné depuis sa case. Un clic le vise, ou le montre s'il est hors d'atteinte. Ceux qui sortent de l'image ont une
    /// flèche au bord de l'écran, comme les camarades à terre. Pendant une visée, TargetIconsHud reprend la rangée. Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemiesInViewHud : MonoBehaviour
    {
        /// <summary>Ce que le soldat sélectionné peut faire contre cet ennemi, d'où il est.</summary>
        internal enum Reach
        {
            Shootable,
            /// <summary>Arme à énergie contre un Réplicateur.</summary>
            Useless,
            Hidden,
            TooFar
        }

        internal readonly struct Entry
        {
            public Entry(Unit enemy, Reach reach, int hitChance, bool isFlanked, int distance)
            {
                Enemy = enemy;
                Reach = reach;
                HitChance = hitChance;
                IsFlanked = isFlanked;
                Distance = distance;
            }

            public Unit Enemy { get; }
            public Reach Reach { get; }
            public int HitChance { get; }
            public bool IsFlanked { get; }
            /// <summary>En cases, à vol d'oiseau.</summary>
            public int Distance { get; }
        }

        /// <summary>Au-delà, la rangée toucherait le panneau du soldat et FIN DE TOUR.</summary>
        internal const int MaxIcons = 10;
        private const float RefreshDelay = 0.3f;
        private const float DimmedAlpha = 0.6f;
        private const int ArrowFontSize = 20;
        private const float MarkerHeight = 2.75f; // au-dessus de la barre de vie
        private const float GroupDistance = 46f;
        private const string FlankColor = "#FFD24A", MutedColor = "#B4BCC4";
        private static readonly Color EnemyArrowColor = new Color(1f, 0.42f, 0.34f);
        private static readonly Color DownedArrowColor = new Color(1f, 0.7f, 0.3f);
        private static readonly Color PointedColor = new Color(1f, 0.85f, 0.3f);
        /// <summary>Marges des flèches (gauche, bas, droite, haut), pour l'écran de référence : hors des vignettes et de la barre d'actions.</summary>
        private static readonly Vector4 ArrowMargins = new Vector4(190f, 270f, 70f, 170f);

        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<TargetIcon> icons = new List<TargetIcon>();
        private readonly List<HoverTip> tips = new List<HoverTip>();
        private readonly List<Text> arrows = new List<Text>();
        private readonly List<string> arrowNames = new List<string>();
        private readonly List<Unit> seen = new List<Unit>();
        private readonly List<Unit> shootable = new List<Unit>();
        private readonly ShotPrediction prediction = new ShotPrediction();
        private TargetingController targeting;
        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private TurnManager turns;
        private MissionController mission;
        private CameraController cameraController;
        private TargetIcon iconTemplate;
        private Text arrowTemplate;
        private Canvas canvas;
        private Camera mainCamera;
        private float nextRefresh;
        private int shownArrows;

        internal IReadOnlyList<Entry> Entries => entries;
        internal IReadOnlyList<TargetIcon> Icons => icons;
        internal IReadOnlyList<Text> Arrows => arrows;
        internal int ShownArrows => shownArrows;

        public static EnemiesInViewHud Create(Text marker, TargetingController targetingController, UnitSelectionController unitSelection, TurnManager turnManager,
            MissionController missionController)
        {
            var icons = FindAnyObjectByType<TargetIconsHud>();
            if (icons == null || icons.Template == null)
            {
                return null;
            }
            var root = new GameObject("EnemiesInView", typeof(RectTransform)) { layer = marker.gameObject.layer };
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // les flèches passent sous les panneaux
            var hud = root.AddComponent<EnemiesInViewHud>();
            hud.arrowTemplate = marker;
            hud.iconTemplate = icons.Template;
            hud.targeting = targetingController;
            hud.selection = unitSelection;
            hud.modeState = unitSelection.GetComponent<TacticalModeState>();
            hud.turns = turnManager;
            hud.mission = missionController;
            hud.canvas = marker.canvas;
            unitSelection.SelectionChanged += hud.OnSelectionChanged;
            return hud;
        }

        /// <summary>Sous l'icône : « 65 % » (en jaune si l'ennemi est pris de flanc), « caché » ou « loin » en gris.</summary>
        internal static string Format(Entry entry)
        {
            switch (entry.Reach)
            {
                case Reach.Shootable: return entry.IsFlanked ? $"<color={FlankColor}>{entry.HitChance} %</color>" : entry.HitChance + " %";
                case Reach.Useless: return $"<color={MutedColor}>0 dégât</color>";
                case Reach.Hidden: return $"<color={MutedColor}>caché</color>";
                default: return $"<color={MutedColor}>loin</color>";
            }
        }

        /// <summary>D'abord ceux que le soldat peut toucher, de la meilleure à la moins bonne chance, puis du plus proche au plus loin.</summary>
        internal static int Compare(Entry first, Entry second)
        {
            int order = first.Reach.CompareTo(second.Reach);
            order = order != 0 ? order : second.HitChance.CompareTo(first.HitChance);
            return order != 0 ? order : first.Distance.CompareTo(second.Distance);
        }

        /// <summary>
        /// Faux si le point est dans l'image. Sinon, sa place au bord de la zone réservée aux flèches, et la flèche qui montre de quel côté il est.
        /// screen : Camera.WorldToScreenPoint ; derrière la caméra (z négatif), la projection est inversée.
        /// </summary>
        internal static bool TryPlaceAtEdge(Vector3 screen, Vector2 screenSize, Rect area, out Vector2 position, out char arrow)
        {
            position = screen;
            arrow = '▼';
            bool isBehind = screen.z <= 0f;
            if (!isBehind && screen.x >= 0f && screen.y >= 0f && screen.x <= screenSize.x && screen.y <= screenSize.y)
            {
                return false;
            }
            Vector2 direction = (Vector2)screen - screenSize * 0.5f;
            direction = isBehind ? -direction : direction;
            if (direction.sqrMagnitude < 0.01f)
            {
                direction = Vector2.down;
            }
            float horizontal = Mathf.Abs(direction.x) / Mathf.Max(1f, area.width * 0.5f), vertical = Mathf.Abs(direction.y) / Mathf.Max(1f, area.height * 0.5f);
            position = area.center + direction / Mathf.Max(horizontal, vertical);
            arrow = horizontal > vertical ? (direction.x > 0f ? '►' : '◄') : (direction.y > 0f ? '▲' : '▼');
            return true;
        }

        /// <summary>La flèche est toujours du côté du bord : « ◄ A », « A ► », ou au-dessus et au-dessous du nom.</summary>
        internal static string FormatArrow(string names, char arrow)
        {
            switch (arrow)
            {
                case '◄': return "◄ " + names;
                case '►': return names + " ►";
                case '▲': return "▲\n" + names;
                default: return names + "\n▼";
            }
        }

        private void OnDestroy()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= OnSelectionChanged;
            }
            foreach (TargetIcon icon in icons)
            {
                if (icon != null)
                {
                    Destroy(icon.gameObject); // dans la rangée du ciblage rapide, pas sous cet objet
                }
            }
        }

        private void OnSelectionChanged(Unit unit) => nextRefresh = 0f;

        private bool IsPlaying => (turns == null || turns.IsPlayerTurn) && (mission == null || mission.Outcome == MissionOutcome.InProgress);

        // La liste change pour trop de raisons (pas, porte, fumée, mort, brouillard) pour les suivre une à une : elle est relue trois fois par seconde.
        private void Update()
        {
            bool showsRow = IsPlaying && !targeting.IsAiming && modeState.Current == TacticalMode.Move;
            if (!showsRow)
            {
                if (entries.Count > 0)
                {
                    entries.Clear();
                    ShowIcons();
                }
                nextRefresh = 0f;
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        internal void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshDelay;
            entries.Clear();
            Unit soldier = selection.SelectedUnit;
            soldier = soldier != null && soldier.Team == UnitTeam.Player ? soldier : null;
            TacticalGrid grid = targeting.CollectTargets(soldier, seen, shootable);
            Combatant combatant = soldier != null ? soldier.GetComponent<Combatant>() : null;
            foreach (Unit enemy in seen)
            {
                entries.Add(CreateEntry(grid, soldier, combatant, enemy));
            }
            entries.Sort(Compare);
            ShowIcons();
        }

        private Entry CreateEntry(TacticalGrid grid, Unit soldier, Combatant combatant, Unit enemy)
        {
            if (soldier == null || combatant == null || combatant.Weapon == null || !soldier.IsPlacedOnGrid)
            {
                return new Entry(enemy, Reach.Hidden, 0, false, 0);
            }
            Vector3 offset = grid.GetFlatCellCenter(enemy.GridPosition) - grid.GetFlatCellCenter(soldier.GridPosition);
            offset.y = 0f;
            float distance = offset.magnitude / grid.CellSize;
            if (!shootable.Contains(enemy))
            {
                return new Entry(enemy, distance > combatant.ShotRangeInCells ? Reach.TooFar : Reach.Hidden, 0, false, Mathf.RoundToInt(distance));
            }
            prediction.Compute(grid, soldier, combatant, enemy);
            return new Entry(enemy, prediction.IsAbsorbed ? Reach.Useless : Reach.Shootable, prediction.HitChance, prediction.IsTargetFlanked, Mathf.RoundToInt(distance));
        }

        private void ShowIcons()
        {
            int count = Mathf.Min(entries.Count, MaxIcons);
            for (int i = 0; i < Mathf.Max(count, icons.Count); i++)
            {
                TargetIcon icon = i < count ? GetIcon(i) : icons[i];
                if (icon.gameObject.activeSelf != i < count)
                {
                    icon.gameObject.SetActive(i < count);
                }
                if (i < count)
                {
                    icon.SetContent(TargetIconsHud.FormatTargetLetter(entries[i].Enemy.DisplayName), Format(entries[i]));
                    icon.SetAlpha(entries[i].Reach == Reach.Shootable ? 1f : DimmedAlpha);
                }
            }
        }

        private TargetIcon GetIcon(int index)
        {
            if (index < icons.Count)
            {
                return icons[index];
            }
            TargetIcon icon = Instantiate(iconTemplate, iconTemplate.transform.parent);
            icon.name = "EnemyInView_" + (index + 1);
            icon.SetSelected(false);
            icon.Button.onClick.AddListener(() => OnClicked(index));
            tips.Add(HoverTip.Attach(icon.Button, () => index < entries.Count && entries[index].Enemy != null ? ActionHints.FormatEnemy(entries[index]) : string.Empty));
            icons.Add(icon);
            return icon;
        }

        /// <summary>Vise l'ennemi si le soldat peut tirer sur lui maintenant ; sinon, la caméra va le montrer.</summary>
        private void OnClicked(int index)
        {
            Unit enemy = index < entries.Count ? entries[index].Enemy : null;
            // Sinon la touche Entrée cliquerait à nouveau sur l'icône au lieu de tirer.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            if (enemy == null || (entries[index].Reach == Reach.Shootable && targeting.TryStartAiming() && targeting.SelectTarget(enemy)))
            {
                return;
            }
            cameraController = cameraController != null ? cameraController : FindAnyObjectByType<CameraController>();
            if (cameraController != null)
            {
                cameraController.FocusOn(enemy.transform.position);
            }
        }

        // ------------------------------------------------------------------
        // Flèches au bord de l'écran
        // ------------------------------------------------------------------

        private void LateUpdate()
        {
            mainCamera = mainCamera != null ? mainCamera : Camera.main;
            shownArrows = 0;
            arrowNames.Clear();
            if (mainCamera != null && IsPlaying && !targeting.IsAiming)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].Enemy != null)
                    {
                        bool isPointed = i < tips.Count && tips[i].IsHovered;
                        PlaceArrow(entries[i].Enemy, TargetIconsHud.FormatTargetLetter(entries[i].Enemy.DisplayName), isPointed ? PointedColor : EnemyArrowColor, isPointed);
                    }
                }
                foreach (Unit soldier in selection.Units)
                {
                    if (soldier != null && soldier.IsDowned && !soldier.IsEliminated)
                    {
                        PlaceArrow(soldier, SquadTileStatus.FormatName(soldier.DisplayName) + " à terre", DownedArrowColor, false);
                    }
                }
            }
            for (int i = 0; i < arrows.Count; i++)
            {
                bool isShown = i < shownArrows;
                if (arrows[i].gameObject.activeSelf != isShown)
                {
                    arrows[i].gameObject.SetActive(isShown);
                }
            }
        }

        /// <summary>Une flèche si le personnage est hors de l'image ; s'il y est, rien, sauf pour celui dont on survole l'icône.</summary>
        private void PlaceArrow(Unit unit, string text, Color color, bool isPointed)
        {
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            Vector4 margins = ArrowMargins * scale;
            var area = Rect.MinMaxRect(margins.x, margins.y, Mathf.Max(margins.x + 1f, Screen.width - margins.z), Mathf.Max(margins.y + 1f, Screen.height - margins.w));
            Vector3 screen = mainCamera.WorldToScreenPoint(unit.transform.position + Vector3.up * MarkerHeight);
            if (!TryPlaceAtEdge(screen, new Vector2(Screen.width, Screen.height), area, out Vector2 position, out char arrow) && !isPointed)
            {
                return;
            }
            // Deux ennemis dans la même direction : une seule flèche, « ◄ A B ».
            for (int i = 0; i < shownArrows && !isPointed; i++)
            {
                if (arrows[i].color == color && Vector2.Distance(arrows[i].rectTransform.position, position) < GroupDistance * scale)
                {
                    arrowNames[i] += " " + text;
                    arrows[i].text = FormatArrow(arrowNames[i], arrow);
                    return;
                }
            }
            Text label = GetArrow(shownArrows++);
            arrowNames.Add(text);
            label.text = FormatArrow(text, arrow);
            label.color = color;
            label.rectTransform.position = new Vector3(position.x, position.y, 0f);
        }

        private Text GetArrow(int index)
        {
            while (arrows.Count <= index)
            {
                Text label = Instantiate(arrowTemplate, transform);
                label.name = "EnemyArrow_" + (arrows.Count + 1);
                label.fontSize = ArrowFontSize;
                label.raycastTarget = false;
                arrows.Add(label);
            }
            return arrows[index];
        }
    }
}
