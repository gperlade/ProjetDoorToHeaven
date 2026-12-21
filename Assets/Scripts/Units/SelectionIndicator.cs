using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Cercle lumineux posé au sol sous le soldat sélectionné.
    /// Il écoute UnitSelectionController, suit le soldat (même s'il se déplace) et pulse doucement.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SelectionIndicator : MonoBehaviour
    {
        [Tooltip("Sélection à suivre. Si vide, celle de la scène est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [Tooltip("Rendu du cercle. Si vide, le rendu de cet objet ou de ses enfants.")]
        [SerializeField] private Renderer ringRenderer;
        [Tooltip("Hauteur au-dessus du sol, pour que le cercle ne soit pas caché par la surface.")]
        [SerializeField, Min(0f)] private float heightOffset = 0.03f;
        [Tooltip("Pulsations par seconde (multipliées par 2π).")]
        [SerializeField, Min(0f)] private float pulseSpeed = 3f;
        [Tooltip("Amplitude de la pulsation, en proportion de la taille du cercle.")]
        [SerializeField, Range(0f, 0.5f)] private float pulseAmplitude = 0.06f;

        private Unit target;
        private Vector3 baseScale;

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

            SetTarget(selection != null ? selection.SelectedUnit : null);
        }

        private void OnEnable()
        {
            if (selection != null)
            {
                selection.SelectionChanged += SetTarget;
            }
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= SetTarget;
            }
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
            SetVisible(target != null);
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
