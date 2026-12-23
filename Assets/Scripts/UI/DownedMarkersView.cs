using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Repères des soldats à terre (étape 33), placé sur le Canvas de l'interface :
    /// un anneau rouge qui pulse sur le sol de leur case, et au-dessus du corps « À TERRE » avec le nombre de tours
    /// avant la mort (toujours lisible, par-dessus le décor). Le dernier tour pulse plus vite.
    /// Les anneaux et les textes sont créés à la demande puis réutilisés ; la liste n'est recalculée que lorsqu'un
    /// soldat tombe, est secouru, meurt, ou que son compte à rebours change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DownedMarkersView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Modèle de texte (objet désactivé, enfant du Canvas).")]
        [SerializeField] private Text labelTemplate;
        [Tooltip("Matériau non éclairé (URP Unlit) de l'anneau ; sa couleur est changée sans copier le matériau.")]
        [SerializeField] private Material ringMaterial;
        [Tooltip("Hauteur du texte au-dessus du sol de la case, en mètres.")]
        [SerializeField, Min(0f)] private float labelHeight = 1.1f;
        [Tooltip("Rayons de l'anneau (intérieur, extérieur), en mètres. Une case mesure 1 m.")]
        [SerializeField] private Vector2 ringRadii = new Vector2(0.40f, 0.48f);
        [SerializeField] private Color color = new Color(1f, 0.18f, 0.12f);
        [Tooltip("Pulsations par seconde (et au dernier tour).")]
        [SerializeField, Min(0f)] private float pulseSpeed = 1.2f;
        [SerializeField, Min(0f)] private float lastTurnPulseSpeed = 2.6f;

        private readonly List<UnitDowned> soldiers = new List<UnitDowned>();
        private readonly List<UnitDowned> shown = new List<UnitDowned>();
        private readonly List<Text> labels = new List<Text>();
        private readonly List<MeshRenderer> rings = new List<MeshRenderer>();
        private Transform ringRoot;
        private Mesh ringMesh;
        private MaterialPropertyBlock propertyBlock;
        private Camera mainCamera;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Text template, Material material)
        {
            labelTemplate = template;
            ringMaterial = material;
        }

        /// <summary>Texte au-dessus d'un soldat à terre : « À TERRE\n2 tours » (comme sa vignette).</summary>
        public static string FormatLabel(int turnsLeft)
        {
            return SquadListTile.FormatDowned(turnsLeft);
        }

        private void Awake()
        {
            if (labelTemplate != null)
            {
                labelTemplate.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            soldiers.AddRange(FindObjectsByType<UnitDowned>());
            foreach (UnitDowned soldier in soldiers)
            {
                soldier.Changed += OnChanged;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            foreach (UnitDowned soldier in soldiers)
            {
                if (soldier != null)
                {
                    soldier.Changed -= OnChanged;
                }
            }
            if (ringMesh != null)
            {
                Destroy(ringMesh);
            }
            if (ringRoot != null)
            {
                Destroy(ringRoot.gameObject);
            }
        }

        private void OnChanged(UnitDowned changed)
        {
            Refresh();
        }

        /// <summary>Un repère par soldat qui attend des secours ; les autres sont cachés.</summary>
        private void Refresh()
        {
            shown.Clear();
            foreach (UnitDowned soldier in soldiers)
            {
                if (soldier != null && soldier.CanBeRescued)
                {
                    shown.Add(soldier);
                }
            }

            while (labels.Count < shown.Count && labelTemplate != null)
            {
                Text label = Instantiate(labelTemplate, labelTemplate.transform.parent);
                label.name = "DownedLabel_" + (labels.Count + 1);
                label.transform.SetSiblingIndex(labelTemplate.transform.GetSiblingIndex()); // sous les fenêtres
                labels.Add(label);
            }
            while (rings.Count < shown.Count)
            {
                rings.Add(CreateRing(rings.Count + 1));
            }

            for (int i = 0; i < labels.Count; i++)
            {
                bool active = i < shown.Count;
                labels[i].gameObject.SetActive(active);
                if (active)
                {
                    labels[i].text = FormatLabel(shown[i].TurnsLeft);
                }
            }
            for (int i = 0; i < rings.Count; i++)
            {
                rings[i].gameObject.SetActive(i < shown.Count);
            }
            LateUpdate(); // placés tout de suite
        }

        private void LateUpdate()
        {
            if (shown.Count == 0)
            {
                return;
            }
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            propertyBlock ??= new MaterialPropertyBlock();
            for (int i = 0; i < shown.Count; i++)
            {
                UnitDowned soldier = shown[i];
                if (soldier == null)
                {
                    continue;
                }
                float speed = soldier.TurnsLeft <= 1 ? lastTurnPulseSpeed : pulseSpeed;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * speed * 2f * Mathf.PI); // 0 à 1
                Vector3 feet = soldier.transform.position;

                if (i < rings.Count)
                {
                    Transform ring = rings[i].transform;
                    ring.position = feet + Vector3.up * 0.04f;
                    ring.localScale = Vector3.one * (1f + 0.08f * pulse);
                    propertyBlock.SetColor(BaseColorId, Color.Lerp(color * 0.55f, color, pulse));
                    rings[i].SetPropertyBlock(propertyBlock);
                }

                if (i < labels.Count && mainCamera != null)
                {
                    Text label = labels[i];
                    Vector3 screen = mainCamera.WorldToScreenPoint(feet + Vector3.up * labelHeight);
                    bool inFront = screen.z > 0f;
                    label.enabled = inFront;
                    if (inFront)
                    {
                        label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
                        Color textColor = Color.Lerp(color, Color.white, 0.35f * pulse);
                        label.color = textColor;
                    }
                }
            }
        }

        /// <summary>Anneau plat posé sur le sol, visible des deux côtés, sans ombre ni collider.</summary>
        private MeshRenderer CreateRing(int number)
        {
            if (ringRoot == null)
            {
                ringRoot = new GameObject("DownedRings").transform;
            }
            ringMesh ??= BuildRingMesh(ringRadii.x, ringRadii.y, 40);

            var ring = new GameObject("DownedRing_" + number);
            ring.layer = ringRoot.gameObject.layer;
            ring.transform.SetParent(ringRoot, false);
            ring.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var ringRenderer = ring.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = ringMaterial;
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
            return ringRenderer;
        }

        /// <summary>Couronne horizontale entre deux rayons ; chaque face est doublée (dessus et dessous).</summary>
        public static Mesh BuildRingMesh(float innerRadius, float outerRadius, int segments)
        {
            segments = Mathf.Max(3, segments);
            var vertices = new Vector3[segments * 2];
            var triangles = new int[segments * 12];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * 2f * Mathf.PI / segments;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices[i * 2] = direction * innerRadius;
                vertices[i * 2 + 1] = direction * outerRadius;

                int inner = i * 2;
                int outer = i * 2 + 1;
                int nextInner = (i + 1) % segments * 2;
                int nextOuter = nextInner + 1;
                int t = i * 12;
                // Dessus.
                triangles[t] = inner; triangles[t + 1] = nextOuter; triangles[t + 2] = outer;
                triangles[t + 3] = inner; triangles[t + 4] = nextInner; triangles[t + 5] = nextOuter;
                // Dessous.
                triangles[t + 6] = inner; triangles[t + 7] = outer; triangles[t + 8] = nextOuter;
                triangles[t + 9] = inner; triangles[t + 10] = nextOuter; triangles[t + 11] = nextInner;
            }
            var mesh = new Mesh { name = "DownedRing" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
