using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Caméra d'action (étape 110), comme dans XCOM : pendant un tir important, la vue passe derrière l'épaule du tireur, entre deux bandes noires,
    /// puis revient. Rien ne change dans le combat : le tir est déjà résolu. Un clic ou une touche passe le plan. L'interface est cachée et les
    /// clics n'atteignent pas la carte pendant ce temps. Créée par TacticalHud ; réglage dans les options, onglet CAMÉRA.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActionCameraHud : MonoBehaviour
    {
        /// <summary>Part de l'écran prise par chaque bande noire.</summary>
        private const float BarHeight = 0.1f;
        /// <summary>Largeur libre demandée entre la caméra et la cible, sur cette part du chemin : un tronc trop près boucherait l'image.</summary>
        private const float ClearRadius = 0.4f;
        private const float ClearPart = 0.6f;

        private readonly List<CanvasGroup> groups = new List<CanvasGroup>();
        private readonly List<Renderer> marks = new List<Renderer>();
        private ShotController shots;
        private CameraController view;
        private FloatingTextView floatingTexts;
        private RectTransform frame;
        private LayerMask blockers;
        private float endTime;

        public bool IsPlaying { get; private set; }

        public static ActionCameraHud Create(TacticalHud owner)
        {
            var shotController = FindAnyObjectByType<ShotController>();
            var cameraController = FindAnyObjectByType<CameraController>();
            if (shotController == null || cameraController == null)
            {
                return null;
            }
            var hud = owner.gameObject.AddComponent<ActionCameraHud>();
            hud.shots = shotController;
            hud.view = cameraController;
            hud.floatingTexts = FindAnyObjectByType<FloatingTextView>();
            hud.blockers = LayerMask.GetMask("Ground", "Obstacle");
            hud.BuildFrame(owner.GetComponentInParent<Canvas>().rootCanvas.transform);
            shotController.ShotResolved += hud.OnShotResolved;
            return hud;
        }

        /// <summary>Un cadre invisible qui arrête les clics, avec une bande noire en haut et en bas.</summary>
        private void BuildFrame(Transform root)
        {
            frame = RuntimeUi.CreatePanel("ActionCameraFrame", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.clear);
            RuntimeUi.Stretch(frame, Vector2.zero, Vector2.zero);
            AddBar("Top", 1f - BarHeight, 1f);
            AddBar("Bottom", 0f, BarHeight);
            frame.gameObject.SetActive(false);
        }

        private void AddBar(string barName, float bottom, float top)
        {
            RectTransform bar = RuntimeUi.CreatePanel("ActionCameraBar" + barName, frame, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.black);
            bar.anchorMin = new Vector2(0f, bottom);
            bar.anchorMax = new Vector2(1f, top);
            bar.offsetMin = bar.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
            }
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            bool isOut = target.IsEliminated || target.IsDowned || (target.TryGetComponent(out Health health) && health.IsDead);
            bool isVisible = UnitVisibility.IsVisibleToPlayer(shooter) && UnitVisibility.IsVisibleToPlayer(target);
            if (!ActionCameraRules.ShouldPlay((ActionCameraMode)GameOptionsStore.Current.actionCamera, isVisible, result.IsCritical, isOut))
            {
                return;
            }
            Vector3 from = shooter.transform.position, to = target.transform.position;
            // D'abord une place bien dégagée ; sinon, une place d'où l'on voit au moins la cible.
            if (ActionCameraRules.TryPlace(from, to, IsWide, out Vector3 position, out Quaternion rotation, out float fieldOfView)
                || ActionCameraRules.TryPlace(from, to, IsClear, out position, out rotation, out fieldOfView))
            {
                Play(position, rotation, fieldOfView);
                HideMarks(target);
            }
        }

        private bool IsWide(Vector3 from, Vector3 to)
        {
            Vector3 path = to - from;
            return IsClear(from, to) && !Physics.CheckSphere(from, ClearRadius, blockers, QueryTriggerInteraction.Ignore)
                && !Physics.SphereCast(from, ClearRadius, path.normalized, out _, path.magnitude * ClearPart, blockers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Cases accessibles, chemin, éventails et barres de vie : cachés pendant le plan, sauf la barre de la cible.</summary>
        private void HideMarks(Unit target)
        {
            ShowMarks(); // un autre tir pendant le plan : la cible a changé
            Collect<MovementRangeView>();
            Collect<PathPreview>();
            Collect<DetectionZoneView>();
            Collect<OverwatchConeView>();
            Collect<LineOfSightPreviewView>();
            foreach (HealthBar bar in FindObjectsByType<HealthBar>())
            {
                CollectBar(bar.gameObject == target.gameObject ? null : bar.Root);
            }
            foreach (ArmorBar bar in FindObjectsByType<ArmorBar>())
            {
                CollectBar(bar.gameObject == target.gameObject ? null : bar.Root);
            }
            foreach (Renderer mark in marks)
            {
                mark.forceRenderingOff = true; // « enabled » reste à ceux qui le règlent
            }
        }

        private void CollectBar(Transform root)
        {
            if (root != null)
            {
                marks.AddRange(root.GetComponentsInChildren<Renderer>(true));
            }
        }

        private void Collect<T>() where T : Component
        {
            T view = FindAnyObjectByType<T>();
            if (view != null)
            {
                marks.AddRange(view.GetComponentsInChildren<Renderer>(true));
            }
        }

        private void ShowMarks()
        {
            foreach (Renderer mark in marks)
            {
                if (mark != null)
                {
                    mark.forceRenderingOff = false;
                }
            }
            marks.Clear();
        }

        private bool IsClear(Vector3 from, Vector3 to)
        {
            return !Physics.Linecast(from, to, blockers, QueryTriggerInteraction.Ignore);
        }

        private void Play(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            view.BeginShot(position, rotation, fieldOfView);
            endTime = Time.unscaledTime + ActionCameraRules.Duration / Mathf.Max(1f, Time.timeScale);
            if (IsPlaying)
            {
                return; // un autre tir pendant le plan : la caméra change de place
            }
            IsPlaying = true;
            foreach (Transform child in frame.parent)
            {
                bool isFloating = floatingTexts != null && floatingTexts.Owns(child);
                if (child == frame || isFloating) // même un bandeau caché : il peut s'ouvrir pendant le plan
                {
                    continue;
                }
                if (!child.TryGetComponent(out CanvasGroup group))
                {
                    group = child.gameObject.AddComponent<CanvasGroup>();
                }
                group.alpha = 0f;
            }
            frame.SetAsLastSibling();
            frame.gameObject.SetActive(true);
        }

        /// <summary>Rend la vue tactique et l'interface.</summary>
        internal void Stop()
        {
            if (!IsPlaying)
            {
                return;
            }
            IsPlaying = false;
            view.EndShot();
            frame.gameObject.SetActive(false);
            // Toute l'interface, pas seulement ce qui a été caché : une étiquette copiée pendant le plan (« À TERRE », une chance de tir…)
            // garde la transparence de son modèle.
            frame.parent.GetComponentsInChildren(true, groups);
            foreach (CanvasGroup group in groups)
            {
                group.alpha = 1f;
            }
            groups.Clear();
            ShowMarks();
        }

        private void Update()
        {
            if (IsPlaying && (Time.unscaledTime >= endTime || Time.timeScale <= 0f || IsSkipped()))
            {
                Stop();
            }
        }

        private static bool IsSkipped()
        {
            return (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                || (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame);
        }
    }
}
