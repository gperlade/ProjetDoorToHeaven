using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Textes flottants des tirs (« −4 », « CRITIQUE −6 » en orange, « Raté »), placé sur le Canvas de l'interface.
    /// Chaque texte apparaît au-dessus de la cible, monte puis s'efface. Les textes sont des copies
    /// d'un modèle désactivé, réutilisées d'un tir à l'autre.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FloatingTextView : MonoBehaviour
    {
        private sealed class Entry
        {
            public Text Label;
            public Vector3 WorldPosition;
            public float Age;
            public Color Color;
        }

        [Tooltip("Contrôleur des tirs à écouter. Si vide, celui de la scène est recherché.")]
        [SerializeField] private ShotController shots;
        [Tooltip("Modèle de texte (objet désactivé, enfant du Canvas).")]
        [SerializeField] private Text template;
        [Tooltip("Hauteur de départ au-dessus des pieds de la cible, en mètres.")]
        [SerializeField, Min(0f)] private float startHeight = 2.6f;
        [Tooltip("Vitesse de montée, en mètres par seconde.")]
        [SerializeField, Min(0f)] private float riseSpeed = 0.6f;
        [Tooltip("Durée d'affichage, en secondes.")]
        [SerializeField, Min(0.1f)] private float duration = 1.4f;
        [SerializeField] private Color damageColor = new Color(1f, 0.35f, 0.25f);
        [SerializeField] private Color missColor = new Color(0.85f, 0.85f, 0.85f);
        [Tooltip("Couleur d'un coup critique.")]
        [SerializeField] private Color criticalColor = new Color(1f, 0.62f, 0.12f);

        private readonly List<Entry> active = new List<Entry>();
        private readonly Stack<Text> pool = new Stack<Text>();
        private Camera mainCamera;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(ShotController shotController, Text textTemplate)
        {
            shots = shotController;
            template = textTemplate;
        }

        private void Awake()
        {
            if (shots == null)
            {
                shots = FindAnyObjectByType<ShotController>();
            }
            if (template != null)
            {
                template.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
            }
        }

        private void OnDisable()
        {
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
            }
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            if (template == null)
            {
                return;
            }

            Text label = pool.Count > 0 ? pool.Pop() : Instantiate(template, template.transform.parent);
            label.horizontalOverflow = HorizontalWrapMode.Overflow; // « CRITIQUE −6 » est plus large que le modèle
            label.text = result.IsCritical ? "CRITIQUE −" + result.Damage : result.IsHit ? "−" + result.Damage : "Raté";
            var entry = new Entry
            {
                Label = label,
                WorldPosition = target.transform.position,
                Age = 0f,
                Color = result.IsCritical ? criticalColor : result.IsHit ? damageColor : missColor
            };
            label.color = entry.Color;
            label.gameObject.SetActive(true);
            active.Add(entry);
        }

        private void LateUpdate()
        {
            if (active.Count == 0)
            {
                return;
            }
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    return;
                }
            }

            for (int i = active.Count - 1; i >= 0; i--)
            {
                Entry entry = active[i];
                entry.Age += Time.deltaTime;
                if (entry.Age >= duration)
                {
                    entry.Label.gameObject.SetActive(false);
                    pool.Push(entry.Label);
                    active.RemoveAt(i);
                    continue;
                }

                // Position à l'écran du point qui monte au-dessus de la cible.
                Vector3 world = entry.WorldPosition + Vector3.up * (startHeight + riseSpeed * entry.Age);
                Vector3 screen = mainCamera.WorldToScreenPoint(world);
                bool inFront = screen.z > 0f;
                entry.Label.enabled = inFront;
                if (inFront)
                {
                    entry.Label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
                }

                float progress = entry.Age / duration;
                Color color = entry.Color;
                color.a = 1f - progress * progress; // reste net, puis s'efface vers la fin
                entry.Label.color = color;
            }
        }
    }
}
