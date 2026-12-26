using System.Collections;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Anneaux de transport (étape 43) : cercles lumineux au sol pendant le tour d'avertissement, puis cinq anneaux qui montent, un
    /// éclair, et redescendent quand la vague arrive. Effet provisoire fait de traits (LineRenderer), sans modèle 3D.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TransportRingsView : MonoBehaviour
    {
        private const int RingCount = 5;
        private const int Segments = 40;

        [Tooltip("Matériau des anneaux (URP Unlit).")]
        [SerializeField] private Material ringMaterial;
        [Tooltip("Rayon des anneaux, en mètres (3 cases de large).")]
        [SerializeField, Min(0.5f)] private float radius = 1.45f;
        [Tooltip("Écart de hauteur entre deux anneaux empilés, en mètres.")]
        [SerializeField, Min(0.1f)] private float spacing = 0.45f;
        [Tooltip("Durée de la montée des anneaux, puis de leur descente, en secondes.")]
        [SerializeField, Min(0.05f)] private float riseDuration = 0.6f;
        [Tooltip("Force de l'éclair.")]
        [SerializeField, Min(0f)] private float flashIntensity = 14f;

        private readonly LineRenderer[] rings = new LineRenderer[RingCount];
        private Light flash;
        private bool markerVisible;
        private bool isPad;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Material material)
        {
            ringMaterial = material;
        }

        /// <summary>Deux cercles qui pulsent au sol, tant que la vague n'est pas arrivée.</summary>
        public void ShowMarker(Vector3 center)
        {
            EnsureParts();
            transform.position = center;
            markerVisible = true;
            for (int i = 0; i < RingCount; i++)
            {
                rings[i].gameObject.SetActive(i < 2);
                Place(rings[i], 0.08f, i == 0 ? 1f : 0.55f, 0.09f);
            }
        }

        /// <summary>
        /// Montée des anneaux puis éclair. La coroutine se termine à l'éclair (les arrivants apparaissent) ; les anneaux
        /// redescendent ensuite d'eux-mêmes.
        /// </summary>
        public IEnumerator PlayArrival(Vector3 center)
        {
            EnsureParts();
            transform.position = center;
            markerVisible = false;
            for (int i = 0; i < RingCount; i++)
            {
                rings[i].gameObject.SetActive(true);
            }
            yield return Slide(0f, 1f);
            StartCoroutine(FlashThenLower());
            yield return null;
        }

        /// <summary>Étape 97 : une autre vue, avec les mêmes anneaux, pour une plateforme de la carte.</summary>
        public TransportRingsView CreateTwin(string viewName)
        {
            var twin = new GameObject(viewName).AddComponent<TransportRingsView>();
            twin.ringMaterial = ringMaterial != null ? new Material(ringMaterial) : null;
            return twin;
        }

        /// <summary>Plateforme au repos : des cercles fixes, dessinés au sol, tant que la mission dure.</summary>
        public void ShowPad(Vector3 center)
        {
            EnsureParts();
            transform.position = center;
            isPad = true;
            Hide();
        }

        /// <summary>Couleur de la plateforme : dorée, ou éteinte pendant que ses cristaux se rechargent.</summary>
        public void SetPadColor(Color color)
        {
            if (ringMaterial != null)
            {
                ringMaterial.color = color;
            }
        }

        /// <summary>Un éclair, puis les anneaux redescendent : le transport vient d'avoir lieu.</summary>
        public void PlayTransport()
        {
            StopAllCoroutines();
            for (int i = 0; i < RingCount; i++)
            {
                rings[i].gameObject.SetActive(true);
            }
            SetHeight(1f);
            StartCoroutine(FlashThenLower());
        }

        private void ApplyPad()
        {
            float[] scales = { 1f, 0.8f, 0.3f };
            for (int i = 0; i < scales.Length; i++)
            {
                rings[i].gameObject.SetActive(true);
                Place(rings[i], 0.06f, scales[i], i == 0 ? 0.12f : 0.05f);
            }
        }

        /// <summary>Cache tout ; une plateforme garde ses cercles au sol.</summary>
        public void Hide()
        {
            markerVisible = false;
            for (int i = 0; i < RingCount; i++)
            {
                if (rings[i] != null)
                {
                    rings[i].gameObject.SetActive(false);
                }
            }
            if (flash != null)
            {
                flash.enabled = false;
            }
            if (isPad)
            {
                ApplyPad();
            }
        }

        private IEnumerator FlashThenLower()
        {
            flash.enabled = true;
            for (float time = 0f; time < 0.35f; time += Time.deltaTime)
            {
                flash.intensity = flashIntensity * (1f - time / 0.35f);
                yield return null;
            }
            flash.enabled = false;
            yield return Slide(1f, 0f);
            Hide();
        }

        /// <summary>Hauteur des anneaux entre 0 (au sol) et 1 (empilés à hauteur d'homme) ; le plus haut part le premier.</summary>
        private IEnumerator Slide(float from, float to)
        {
            for (float time = 0f; time < riseDuration; time += Time.deltaTime)
            {
                SetHeight(Mathf.Lerp(from, to, time / riseDuration));
                yield return null;
            }
            SetHeight(to);
        }

        private void SetHeight(float progress)
        {
            float top = RingCount * spacing * progress;
            for (int i = 0; i < RingCount; i++)
            {
                Place(rings[i], 0.08f + Mathf.Max(0f, top - i * spacing), 1f, 0.14f);
            }
        }

        private void Update()
        {
            if (!markerVisible)
            {
                return;
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            Place(rings[0], 0.08f, 1f, Mathf.Lerp(0.05f, 0.14f, pulse));
            Place(rings[1], 0.08f, Mathf.Lerp(0.25f, 0.9f, pulse), 0.06f);
        }

        private static void Place(LineRenderer ring, float height, float scale, float width)
        {
            ring.transform.localPosition = new Vector3(0f, height, 0f);
            ring.transform.localScale = new Vector3(scale, 1f, scale);
            ring.widthMultiplier = width;
        }

        private void EnsureParts()
        {
            for (int i = 0; i < RingCount; i++)
            {
                if (rings[i] != null)
                {
                    continue;
                }
                var ring = new GameObject("Ring_" + (i + 1)).AddComponent<LineRenderer>();
                ring.transform.SetParent(transform, false);
                ring.useWorldSpace = false;
                ring.loop = true;
                ring.sharedMaterial = ringMaterial;
                ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ring.receiveShadows = false;
                ring.positionCount = Segments;
                for (int s = 0; s < Segments; s++)
                {
                    float angle = s * Mathf.PI * 2f / Segments;
                    ring.SetPosition(s, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
                }
                ring.gameObject.SetActive(false);
                rings[i] = ring;
            }
            if (flash == null)
            {
                flash = new GameObject("Flash").AddComponent<Light>();
                flash.transform.SetParent(transform, false);
                flash.transform.localPosition = Vector3.up * 1.5f;
                flash.type = LightType.Point;
                flash.range = 12f;
                flash.color = new Color(1f, 0.93f, 0.75f);
                flash.enabled = false;
            }
        }
    }
}
