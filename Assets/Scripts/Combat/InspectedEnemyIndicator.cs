using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Anneau rouge posé au sol sous le garde consulté (EnemyInspectionController), qui pulse doucement
    /// comme l'anneau du soldat sélectionné. Caché quand aucun garde n'est consulté.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InspectedEnemyIndicator : MonoBehaviour
    {
        [Tooltip("Sélection des gardes à suivre. Si vide, elle est recherchée.")]
        [SerializeField] private EnemyInspectionController inspection;
        [Tooltip("Hauteur au-dessus du sol, pour que l'anneau ne soit pas caché par la surface.")]
        [SerializeField, Min(0f)] private float heightOffset = GroundOverlay.MarkerHeight;
        [SerializeField, Min(0f)] private float pulseSpeed = 3f;
        [SerializeField, Range(0f, 0.5f)] private float pulseAmplitude = 0.06f;

        private Renderer[] renderers;
        private Unit target;
        private Vector3 baseScale;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(EnemyInspectionController inspectionToFollow)
        {
            inspection = inspectionToFollow;
        }

        private void Awake()
        {
            baseScale = transform.localScale;
            renderers = GetComponentsInChildren<Renderer>(true);
            if (inspection == null)
            {
                inspection = FindAnyObjectByType<EnemyInspectionController>();
            }
        }

        private void OnEnable()
        {
            if (inspection != null)
            {
                inspection.InspectedEnemyChanged += SetTarget;
                SetTarget(inspection.InspectedEnemy);
            }
            else
            {
                SetTarget(null);
            }
        }

        private void OnDisable()
        {
            if (inspection != null)
            {
                inspection.InspectedEnemyChanged -= SetTarget;
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            transform.position = target.transform.position + Vector3.up * heightOffset;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed * 2f * Mathf.PI) * pulseAmplitude;
            transform.localScale = baseScale * pulse;
        }

        private void SetTarget(Unit unit)
        {
            target = unit;
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].enabled = target != null;
            }
            if (target != null)
            {
                transform.position = target.transform.position + Vector3.up * heightOffset;
            }
        }
    }
}
