using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Tir préparé d'un tireur d'élite (étape 137) : trait rouge du tireur au soldat visé et « VISÉ · 75 % » au-dessus de lui, ou « HORS DE VUE DU
    /// TIREUR » dès qu'il est à l'abri. Au survol d'une case, un texte près de la souris dit si le soldat y serait toujours visé. Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PreparedShotView : MonoBehaviour
    {
        private const string DangerColor = "#FF6A55";
        private const string SafeColor = "#7DE38B";
        private const int FontSize = 18;
        private const float LabelHeight = 3.1f; // au-dessus de la barre de vie et de l'étiquette du Nish'ta
        private const float PointerGap = 58f; // au-dessus de l'avertissement des tirs de réaction
        private const float MuzzleHeight = 1.45f;
        private const float ChestHeight = 1.15f;
        private const float BeamWidth = 0.05f;
        private const float RefreshDelay = 0.15f;
        private static readonly Color BeamColor = new Color(1f, 0.12f, 0.08f, 1f);

        private sealed class Mark
        {
            public UnitPreparedShot Shot;
            public LineRenderer Beam;
            public Text Label;
            public int Chance;
        }

        private readonly List<Mark> marks = new List<Mark>();
        private EnemyTurnController enemyTurn;
        private UnitMoveController moves;
        private UnitSelectionController selection;
        private Text model;
        private Text pointerLabel;
        private Material material;
        private Camera mainCamera;
        private float nextRefresh;

        /// <summary>Texte au-dessus du soldat visé (vide : personne n'est visé).</summary>
        internal string LabelText => marks.Count > 0 ? marks[0].Label.text : string.Empty;
        internal bool IsBeamShown => marks.Count > 0 && marks[0].Beam != null && marks[0].Beam.enabled;
        internal string PointerText => pointerLabel.enabled ? pointerLabel.text : string.Empty;

        public static PreparedShotView Create(Text marker, EnemyTurnController enemyTurnController, UnitMoveController moveController,
            UnitSelectionController unitSelection)
        {
            var root = new GameObject("PreparedShots", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<PreparedShotView>();
            view.model = marker;
            view.enemyTurn = enemyTurnController;
            view.moves = moveController;
            view.selection = unitSelection;
            view.pointerLabel = view.CreateLabel("PreparedShotWarning");
            view.pointerLabel.enabled = false;
            view.CreateMaterial();
            moveController.PreviewChanged += view.RefreshPointer;
            view.Rebuild();
            return view;
        }

        /// <summary>« VISÉ · 75 % », ou « HORS DE VUE DU TIREUR » (−1).</summary>
        public static string FormatTarget(int chance)
        {
            return chance >= 0 ? $"<color={DangerColor}>VISÉ · {chance} %</color>" : $"<color={SafeColor}>HORS DE VUE DU TIREUR</color>";
        }

        /// <summary>Texte de la case survolée : « TOUJOURS VISÉ (45 %) », ou « HORS DE VUE DU TIREUR ».</summary>
        public static string FormatCell(int chance)
        {
            return chance >= 0 ? $"<color={DangerColor}>TOUJOURS VISÉ ({chance} %)</color>" : FormatTarget(chance);
        }

        private void OnEnable() => UnitPreparedShot.Changed += OnShotChanged;

        private void OnDisable() => UnitPreparedShot.Changed -= OnShotChanged;

        private void OnDestroy()
        {
            if (moves != null)
            {
                moves.PreviewChanged -= RefreshPointer;
            }
            foreach (Mark mark in marks)
            {
                if (mark.Beam != null)
                {
                    Destroy(mark.Beam.gameObject);
                }
            }
            Destroy(material);
        }

        private void OnShotChanged(UnitPreparedShot shot)
        {
            if (enemyTurn != null)
            {
                Rebuild();
            }
        }

        private void CreateMaterial()
        {
            var cells = FindAnyObjectByType<MovementRangeView>();
            if (cells != null && cells.TryGetComponent(out MeshRenderer cellRenderer) && cellRenderer.sharedMaterial != null)
            {
                material = new Material(cellRenderer.sharedMaterial) { name = "PreparedShotBeam", color = BeamColor };
            }
        }

        private Text CreateLabel(string labelName)
        {
            Text label = Instantiate(model, transform);
            label.name = labelName;
            label.gameObject.SetActive(true);
            label.fontSize = FontSize;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        private LineRenderer CreateBeam()
        {
            if (material == null)
            {
                return null; // l'étiquette suffit
            }
            var beam = new GameObject("PreparedShotBeam").AddComponent<LineRenderer>();
            beam.sharedMaterial = material;
            beam.positionCount = 2;
            beam.useWorldSpace = true;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.startWidth = beam.endWidth = BeamWidth;
            return beam;
        }

        private void Rebuild()
        {
            foreach (Mark mark in marks)
            {
                Destroy(mark.Label.gameObject);
                if (mark.Beam != null)
                {
                    Destroy(mark.Beam.gameObject);
                }
            }
            marks.Clear();
            foreach (UnitPreparedShot shot in UnitPreparedShot.Active)
            {
                marks.Add(new Mark { Shot = shot, Beam = CreateBeam(), Label = CreateLabel("PreparedShotLabel") });
            }
            Refresh();
            RefreshPointer();
        }

        /// <summary>Le tir partirait-il encore ? Refait régulièrement : le soldat bouge, un mur s'ouvre, de la fumée se lève…</summary>
        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshDelay;
            foreach (Mark mark in marks)
            {
                if (mark.Shot != null && mark.Shot.IsActive)
                {
                    mark.Chance = enemyTurn.GetPreparedShotChance(mark.Shot, mark.Shot.Target.GridPosition);
                    mark.Label.text = FormatTarget(mark.Chance);
                }
            }
        }

        private void RefreshPointer()
        {
            Unit soldier = selection != null ? selection.SelectedUnit : null;
            UnitPreparedShot shot = moves.PreviewPath.Count > 1 ? UnitPreparedShot.FindAgainst(soldier) : null;
            pointerLabel.enabled = shot != null;
            if (shot != null)
            {
                pointerLabel.text = FormatCell(enemyTurn.GetPreparedShotChance(shot, moves.PreviewPath[moves.PreviewPath.Count - 1]));
                PlacePointer();
            }
        }

        private void PlacePointer()
        {
            if (Mouse.current != null)
            {
                Vector2 pointer = Mouse.current.position.ReadValue();
                pointerLabel.transform.position = new Vector3(pointer.x, pointer.y + PointerGap, 0f);
            }
        }

        private void LateUpdate()
        {
            if (pointerLabel.enabled)
            {
                PlacePointer();
            }
            if (marks.Count == 0)
            {
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            float width = BeamWidth * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f));
            foreach (Mark mark in marks)
            {
                bool isActive = mark.Shot != null && mark.Shot.IsActive;
                Vector3 soldier = isActive ? mark.Shot.Target.transform.position : Vector3.zero;
                Vector3 screen = isActive && mainCamera != null ? mainCamera.WorldToScreenPoint(soldier + Vector3.up * LabelHeight) : Vector3.back;
                mark.Label.enabled = screen.z > 0f;
                mark.Label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
                if (mark.Beam != null)
                {
                    mark.Beam.enabled = isActive && mark.Chance >= 0;
                    if (mark.Beam.enabled)
                    {
                        mark.Beam.SetPosition(0, mark.Shot.Shooter.transform.position + Vector3.up * MuzzleHeight);
                        mark.Beam.SetPosition(1, soldier + Vector3.up * ChestHeight);
                        mark.Beam.startWidth = mark.Beam.endWidth = width;
                    }
                }
            }
        }
    }
}
