using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Chances de tir depuis la case survolée (étape 133) : avant de se déplacer, chaque ennemi que le soldat pourrait viser de là-bas porte sa
    /// chance d'être touché, en jaune s'il serait pris de flanc, en gris si le soldat n'aurait plus de quoi tirer en arrivant.
    /// Suit les traits de LineOfSightPreviewView. Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MoveShotPreviewHud : MonoBehaviour
    {
        /// <summary>Une étiquette : l'ennemi, sa chance d'être touché, et s'il serait pris de flanc.</summary>
        internal readonly struct Entry
        {
            public Entry(Unit enemy, int hitChance, bool isFlanked, bool isAbsorbed)
            {
                Enemy = enemy;
                HitChance = hitChance;
                IsFlanked = isFlanked;
                IsAbsorbed = isAbsorbed;
            }

            public Unit Enemy { get; }
            public int HitChance { get; }
            public bool IsFlanked { get; }
            /// <summary>Arme à énergie contre un Réplicateur : le tir ne ferait rien.</summary>
            public bool IsAbsorbed { get; }
        }

        private const int FontSize = 18;
        private const float LabelHeight = 2.75f; // au-dessus de la barre de vie
        private const string FlankColor = "#FFD24A";
        private const string MutedColor = "#9AA3AC";

        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<Text> labels = new List<Text>();
        private readonly ShotPrediction prediction = new ShotPrediction();
        private Text model;
        private LineOfSightPreviewView sight;
        private UnitMoveController moves;
        private DetectionZoneView zone;
        private Camera mainCamera;

        internal IReadOnlyList<Entry> Entries => entries;
        internal IReadOnlyList<Text> Labels => labels;
        /// <summary>Vrai si le soldat pourrait encore tirer en arrivant sur la case.</summary>
        internal bool CanShootThere { get; private set; }

        public static MoveShotPreviewHud Create(Text marker, LineOfSightPreviewView sightPreview, UnitMoveController moveController)
        {
            var root = new GameObject("MoveShotPreview", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var hud = root.AddComponent<MoveShotPreviewHud>();
            hud.model = marker;
            hud.sight = sightPreview;
            hud.moves = moveController;
            sightPreview.Changed += hud.Refresh;
            return hud;
        }

        /// <summary>« 65 % », « 65 % · flanc » en jaune, ou en gris s'il ne restera pas de quoi tirer.</summary>
        internal static string Format(Entry entry, bool canShoot)
        {
            string text = entry.IsAbsorbed ? "sans effet" : entry.IsFlanked ? $"{entry.HitChance} % · flanc" : $"{entry.HitChance} %";
            return !canShoot || entry.IsAbsorbed ? $"<color={MutedColor}>{text}</color>"
                : entry.IsFlanked ? $"<color={FlankColor}>{text}</color>" : text;
        }

        private void OnDestroy()
        {
            if (sight != null)
            {
                sight.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            entries.Clear();
            Unit soldier = sight.ShownUnit;
            TacticalGrid grid = moves.Grid;
            if (sight.VisibleEnemies.Count > 0 && soldier != null && grid != null && soldier.TryGetComponent(out Combatant combatant))
            {
                CanShootThere = CanShootAfterMove(soldier, combatant, sight.ShownCell);
                prediction.IgnoresAmbush = WouldBeNoticed();
                foreach (Unit enemy in sight.VisibleEnemies)
                {
                    prediction.ComputeFrom(grid, soldier, sight.ShownCell, combatant, enemy);
                    entries.Add(new Entry(enemy, prediction.HitChance, prediction.IsTargetFlanked, prediction.IsAbsorbed));
                }
            }
            for (int i = 0; i < Mathf.Max(entries.Count, labels.Count); i++)
            {
                Text label = GetLabel(i);
                label.enabled = i < entries.Count;
                if (label.enabled)
                {
                    label.text = Format(entries[i], CanShootThere);
                }
            }
            Place();
        }

        /// <summary>Vrai si le trajet passe sur une case remarquée (l'œil rouge) : l'approche discrète finit avant le tir.</summary>
        private bool WouldBeNoticed()
        {
            if (SquadConcealment.Active == null || !SquadConcealment.Active.IsConcealed)
            {
                return false;
            }
            if (zone == null)
            {
                zone = FindAnyObjectByType<DetectionZoneView>();
            }
            return zone != null && zone.IsNoticedOn(moves.PreviewPath);
        }

        /// <summary>Points d'action qui resteront, et munitions. L'Assaut éclair paie déjà le tir.</summary>
        private bool CanShootAfterMove(Unit soldier, Combatant combatant, GridPosition cell)
        {
            if (!UnitAmmo.HasAmmo(soldier))
            {
                return false;
            }
            if (moves.IsAssaultMove)
            {
                return true;
            }
            int cost = moves.CurrentArea != null ? moves.CurrentArea.GetActionCost(cell) : 0;
            return soldier.TryGetComponent(out UnitActionPoints points) && points.CanSpend(cost + combatant.ShotCost);
        }

        private Text GetLabel(int index)
        {
            while (labels.Count <= index)
            {
                Text label = Instantiate(model, transform);
                label.name = "MoveShotLabel_" + (labels.Count + 1);
                label.gameObject.SetActive(true);
                label.fontSize = FontSize;
                label.color = Color.white;
                label.raycastTarget = false;
                labels.Add(label);
            }
            return labels[index];
        }

        private void LateUpdate()
        {
            if (entries.Count > 0)
            {
                Place();
            }
        }

        private void Place()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            for (int i = 0; mainCamera != null && i < entries.Count; i++)
            {
                if (entries[i].Enemy == null)
                {
                    labels[i].enabled = false;
                    continue;
                }
                Vector3 screen = mainCamera.WorldToScreenPoint(entries[i].Enemy.transform.position + Vector3.up * LabelHeight);
                labels[i].enabled = screen.z > 0f;
                labels[i].rectTransform.position = new Vector3(screen.x, screen.y, 0f);
            }
        }
    }
}
