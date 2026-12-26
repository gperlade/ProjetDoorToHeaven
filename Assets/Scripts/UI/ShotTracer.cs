using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Trait lumineux d'un tir, qui s'affiche un court instant puis s'efface.
    /// Tir réussi : du tireur jusqu'à la cible. Tir raté : le trait passe à côté de la cible et continue.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LineRenderer))]
    public sealed class ShotTracer : MonoBehaviour
    {
        [Tooltip("Contrôleur des tirs à écouter. Si vide, celui de la scène est recherché.")]
        [SerializeField] private ShotController shots;
        [Tooltip("Hauteur de départ du trait (arme du tireur), en mètres au-dessus des pieds.")]
        [SerializeField, Min(0f)] private float muzzleHeight = 1.4f;
        [Tooltip("Hauteur visée sur la cible, en mètres au-dessus des pieds.")]
        [SerializeField, Min(0f)] private float targetHeight = 1.1f;
        [Tooltip("Écart du trait par rapport à la cible quand le tir est raté, en mètres.")]
        [SerializeField, Min(0f)] private float missOffset = 0.9f;
        [Tooltip("Durée d'affichage du trait, en secondes.")]
        [SerializeField, Min(0.01f)] private float duration = 0.3f;
        [Tooltip("Épaisseur du trait d'un coup critique, par rapport à un tir normal.")]
        [SerializeField, Min(1f)] private float criticalWidthScale = 2.2f;

        private LineRenderer line;
        private float baseWidth;
        private float timeLeft;
        private float startWidth;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(ShotController shotController)
        {
            shots = shotController;
        }

        private void Awake()
        {
            line = GetComponent<LineRenderer>();
            baseWidth = line.widthMultiplier;
            line.positionCount = 2;
            line.enabled = false;

            if (shots == null)
            {
                shots = FindAnyObjectByType<ShotController>();
            }
        }

        private void OnEnable()
        {
            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
                shots.CoverShot += OnCoverShot;
            }
        }

        private void OnDisable()
        {
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
                shots.CoverShot -= OnCoverShot;
            }
        }

        private void Update()
        {
            if (!line.enabled)
            {
                return;
            }

            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
            {
                line.enabled = false;
                return;
            }
            line.widthMultiplier = startWidth * (timeLeft / duration); // s'amincit en disparaissant
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            Vector3 start = shooter.transform.position + Vector3.up * muzzleHeight;
            Vector3 end = target.transform.position + Vector3.up * targetHeight;

            if (!result.IsHit)
            {
                // À côté de la cible, puis encore 3 m plus loin : la balle continue sa course.
                Vector3 direction = (end - start).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
                float sideSign = result.Roll % 2 == 0 ? 1f : -1f; // gauche ou droite, selon le tirage
                end += side * (missOffset * sideSign) + Vector3.up * 0.3f + direction * 3f;
            }

            Show(start, end, result.IsCritical ? baseWidth * criticalWidthScale : baseWidth);
        }

        /// <summary>Tir sur un fût ou un conteneur (étape 87).</summary>
        private void OnCoverShot(Unit shooter, Vector3 point)
        {
            Show(shooter.transform.position + Vector3.up * muzzleHeight, point, baseWidth);
        }

        private void Show(Vector3 start, Vector3 end, float width)
        {
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            startWidth = width;
            line.widthMultiplier = startWidth;
            line.enabled = true;
            timeLeft = duration;
        }
    }
}
