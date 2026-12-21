using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Cercle lumineux posé au sol sous le soldat sélectionné.
    /// Il écoute UnitSelectionController, suit le soldat (même s'il se déplace) et pulse doucement.
    /// Il devient gris quand le soldat n'a plus de points d'action.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SelectionIndicator : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Sélection à suivre. Si vide, celle de la scène est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [Tooltip("Rendu du cercle. Si vide, le rendu de cet objet ou de ses enfants.")]
        [SerializeField] private Renderer ringRenderer;
        [Tooltip("Couleur du cercle quand le soldat n'a plus de points d'action.")]
        [SerializeField] private Color exhaustedColor = new Color(0.45f, 0.45f, 0.45f);
        [Tooltip("Hauteur au-dessus du sol, pour que le cercle ne soit pas caché par la surface.")]
        [SerializeField, Min(0f)] private float heightOffset = GroundOverlay.MarkerHeight;
        [Tooltip("Pulsations par seconde (multipliées par 2π).")]
        [SerializeField, Min(0f)] private float pulseSpeed = 3f;
        [Tooltip("Amplitude de la pulsation, en proportion de la taille du cercle.")]
        [SerializeField, Range(0f, 0.5f)] private float pulseAmplitude = 0.06f;

        private Unit target;
        private UnitActionPoints targetPoints;
        private Vector3 baseScale;
        private MaterialPropertyBlock propertyBlock;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitSelectionController selectionToFollow)
        {
            selection = selectionToFollow;
        }

        private void Awake()
        {
            baseScale = transform.localScale;

            if (ringRenderer == null)
            {
                ringRenderer = GetComponentInChildren<Renderer>();
            }
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }
        }

        private void OnEnable()
        {
            if (selection != null)
            {
                selection.SelectionChanged += SetTarget;
                SetTarget(selection.SelectedUnit);
            }
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= SetTarget;
            }
            WatchActionPoints(null);
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                SetVisible(false);
                return;
            }

            transform.position = target.transform.position + Vector3.up * heightOffset;

            float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed * 2f * Mathf.PI) * pulseAmplitude;
            transform.localScale = baseScale * pulse;
        }

        private void SetTarget(Unit unit)
        {
            target = unit;
            WatchActionPoints(unit != null ? unit.GetComponent<UnitActionPoints>() : null);
            SetVisible(target != null);
            UpdateColor();
        }

        /// <summary>Écoute les points d'action du soldat suivi (et plus ceux du précédent).</summary>
        private void WatchActionPoints(UnitActionPoints points)
        {
            if (targetPoints == points)
            {
                return;
            }
            if (targetPoints != null)
            {
                targetPoints.Changed -= OnActionPointsChanged;
            }

            targetPoints = points;
            if (targetPoints != null)
            {
                targetPoints.Changed += OnActionPointsChanged;
            }
        }

        private void OnActionPointsChanged(UnitActionPoints points)
        {
            UpdateColor();
        }

        /// <summary>
        /// Gris si le soldat n'a plus de points ; sinon la couleur du matériau (cyan).
        /// La couleur passe par un MaterialPropertyBlock : le matériau partagé n'est pas modifié.
        /// </summary>
        private void UpdateColor()
        {
            if (ringRenderer == null)
            {
                return;
            }

            bool exhausted = targetPoints != null && targetPoints.Current <= 0;
            if (!exhausted)
            {
                ringRenderer.SetPropertyBlock(null);
                return;
            }

            propertyBlock ??= new MaterialPropertyBlock();
            propertyBlock.SetColor(BaseColorId, exhaustedColor);
            ringRenderer.SetPropertyBlock(propertyBlock);
        }

        private void SetVisible(bool visible)
        {
            if (ringRenderer != null && ringRenderer.enabled != visible)
            {
                ringRenderer.enabled = visible;
            }
        }
    }
}
