using System.Collections;
using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Porte posée sur le bord d'une case (étape 40b). Fermée, elle arrête la vue (ses colliders sont sur le calque
    /// des obstacles) ; un personnage la franchit quand même : elle s'ouvre toute seule à son passage
    /// (UnitMovement l'ouvre en entrant dans le passage), puis reste ouverte.
    /// À l'ouverture, ses colliders sont coupés et la grille relit les côtés des deux cases : plus de couverture,
    /// et la vue passe.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EdgeBarrier))]
    public sealed class GridDoor : MonoBehaviour, IGridDoor
    {
        [Tooltip("Pivot qui tourne à l'ouverture (le battant de la porte, accroché à sa charnière).")]
        [SerializeField] private Transform leaf;
        [Tooltip("Angle d'ouverture, en degrés.")]
        [SerializeField] private float openAngle = 100f;
        [Tooltip("Durée de l'ouverture, en secondes.")]
        [SerializeField, Min(0.01f)] private float openDuration = 0.45f;

        private GridManager gridManager;

        public bool IsOpen { get; private set; }

        /// <summary>Prévient qu'une porte de la carte vient de s'ouvrir (son, étape 54).</summary>
        public static event System.Action<GridDoor> Opened;

        /// <summary>Réglage appliqué par le constructeur de cartes.</summary>
        public void Configure(Transform doorLeaf, float angle)
        {
            leaf = doorLeaf;
            openAngle = angle;
        }

        public void Open()
        {
            Open(true);
        }

        /// <summary>Déjà ouverte quand la mission a été sauvegardée (étape 55) : le battant ne tourne pas à l'écran.</summary>
        internal void OpenAtOnce()
        {
            Open(false);
        }

        private void Open(bool animated)
        {
            if (IsOpen)
            {
                return;
            }
            IsOpen = true;
            Opened?.Invoke(this);

            // Plus rien n'arrête la vue ni ne protège : les colliders sont coupés tout de suite.
            foreach (Collider doorCollider in GetComponentsInChildren<Collider>())
            {
                doorCollider.enabled = false;
            }

            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (gridManager != null)
            {
                gridManager.RescanEdgesAround(transform.position, transform.forward);
            }

            if (leaf != null && animated && isActiveAndEnabled && Application.isPlaying)
            {
                StartCoroutine(Swing());
            }
            else if (leaf != null)
            {
                leaf.localRotation = Quaternion.Euler(0f, openAngle, 0f) * leaf.localRotation;
            }
        }

        private IEnumerator Swing()
        {
            Quaternion closed = leaf.localRotation;
            Quaternion open = Quaternion.Euler(0f, openAngle, 0f) * closed;
            for (float time = 0f; time < openDuration; time += Time.deltaTime)
            {
                float t = time / openDuration;
                leaf.localRotation = Quaternion.Slerp(closed, open, t * t * (3f - 2f * t));
                yield return null;
            }
            leaf.localRotation = open;
        }
    }
}
