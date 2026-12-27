using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Barre de vie au-dessus d'un personnage, placée sur le personnage (à côté de Health).
    /// Un segment par point de vie : plein (couleur du camp) ou vide (gris foncé).
    /// La barre est toujours tournée vers la caméra. Elle est mise à jour seulement quand
    /// le personnage subit des dégâts, ou pendant qu'une attaque prévue la fait clignoter (étape 131).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public sealed class HealthBar : MonoBehaviour
    {
        private const string LogPrefix = "[HealthBar] ";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Matériau non éclairé (URP Unlit) des segments ; leur couleur est changée sans copier le matériau.")]
        [SerializeField] private Material segmentMaterial;
        [Tooltip("Hauteur de la barre au-dessus des pieds du personnage, en mètres.")]
        [SerializeField, Min(0f)] private float height = 2.25f;
        [Tooltip("Largeur totale de la barre, en mètres.")]
        [SerializeField, Min(0.1f)] private float width = 0.8f;
        [SerializeField, Min(0.01f)] private float segmentHeight = 0.09f;
        [Tooltip("Espace entre deux segments, en mètres.")]
        [SerializeField, Min(0f)] private float segmentGap = 0.03f;
        [SerializeField] private Color playerColor = new Color(0.30f, 0.90f, 0.45f);
        [SerializeField] private Color enemyColor = new Color(1.00f, 0.25f, 0.20f);
        [SerializeField] private Color emptyColor = new Color(0.12f, 0.12f, 0.12f);

        private Health health;
        private Unit unit;
        private Transform barRoot;
        private Renderer[] segments;
        private MaterialPropertyBlock propertyBlock;
        private Color filledColor;
        private Transform cameraTransform;

        // Étape 131 : points de vie que l'attaque visée ferait perdre, à coup sûr et peut-être.
        private const float ForecastPulse = 5f;
        private static readonly Color SureColor = new Color(1f, 0.88f, 0.25f);
        private static readonly Color PossibleColor = new Color(0.72f, 0.52f, 0.12f);
        private int sureLoss;
        private int possibleLoss;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des prefabs).</summary>
        public void Configure(Material material)
        {
            segmentMaterial = material;
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            unit = GetComponent<Unit>();
            filledColor = unit != null && unit.Team == UnitTeam.Enemy ? enemyColor : playerColor;

            if (segmentMaterial == null)
            {
                Debug.LogWarning(LogPrefix + "Aucun matériau pour la barre de vie de " + name + ".", this);
            }
            CreateSegments();
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Healed += OnDamaged;
            health.Revived += OnRevived;
            if (unit != null)
            {
                unit.Eliminated += OnEliminated;
            }
            Refresh();
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Healed -= OnDamaged;
            health.Revived -= OnRevived;
            if (unit != null)
            {
                unit.Eliminated -= OnEliminated;
            }
        }

        /// <summary>Objet qui porte les segments : la caméra d'action le cache le temps d'un plan (étape 110).</summary>
        internal Transform Root => barRoot;

        /// <summary>Canon piraté (étape 94) : il reste debout, mais ce n'est plus une cible.</summary>
        private void OnEliminated(Unit eliminated)
        {
            if (eliminated.IsHacked)
            {
                barRoot.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (cameraTransform == null)
            {
                Camera mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    return;
                }
                cameraTransform = mainCamera.transform;
            }

            // Même orientation que la caméra : la barre lui fait toujours face.
            barRoot.SetPositionAndRotation(transform.position + Vector3.up * height, cameraTransform.rotation);
            if (possibleLoss > 0)
            {
                Refresh(); // clignote tant que l'attaque est visée
            }
        }

        private void OnDamaged(Health damaged, int amount)
        {
            Refresh();
        }

        /// <summary>Dégâts prévus : de sure à possible points de vie en moins si l'attaque touche (0 et 0 : plus rien n'est visé).</summary>
        public void ShowForecast(int sure, int possible)
        {
            sureLoss = Mathf.Max(0, sure);
            possibleLoss = Mathf.Max(sureLoss, possible);
            Refresh();
        }

        /// <summary>Points annoncés comme perdus en ce moment, à coup sûr et au plus (pour les tests).</summary>
        internal Vector2Int Forecast => new Vector2Int(sureLoss, possibleLoss);

        /// <summary>Soldat à terre secouru (étape 33) : la barre réapparaît.</summary>
        private void OnRevived(Health revived)
        {
            Refresh();
        }

        /// <summary>Crée un petit rectangle (quad) par point de vie, alignés de gauche à droite.</summary>
        private void CreateSegments()
        {
            barRoot = new GameObject("HealthBar").transform;
            barRoot.SetParent(transform, false);

            int count = health.Max;
            float segmentWidth = Mathf.Max(0.01f, (width - segmentGap * (count - 1)) / count);
            segments = new Renderer[count];

            for (int i = 0; i < count; i++)
            {
                GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Quad);
                segment.name = "Segment_" + (i + 1);
                Destroy(segment.GetComponent<Collider>()); // la barre ne doit pas gêner les clics
                segment.layer = gameObject.layer;
                segment.transform.SetParent(barRoot, false);
                segment.transform.localPosition = new Vector3(-width / 2f + segmentWidth / 2f + i * (segmentWidth + segmentGap), 0f, 0f);
                segment.transform.localScale = new Vector3(segmentWidth, segmentHeight, 1f);

                var segmentRenderer = segment.GetComponent<Renderer>();
                segmentRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                segmentRenderer.receiveShadows = false;
                if (segmentMaterial != null)
                {
                    segmentRenderer.sharedMaterial = segmentMaterial;
                }
                segments[i] = segmentRenderer;
            }
        }

        private void Refresh()
        {
            if (segments == null)
            {
                return;
            }

            propertyBlock ??= new MaterialPropertyBlock();
            float pulse = possibleLoss > 0 ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * ForecastPulse) : 0f;
            for (int i = 0; i < segments.Length; i++)
            {
                Color color = i >= health.Current ? emptyColor
                    : i >= health.Current - sureLoss ? Color.Lerp(SureColor, filledColor, 0.6f * pulse)
                    : i >= health.Current - possibleLoss ? Color.Lerp(PossibleColor, filledColor, 0.6f * pulse) : filledColor;
                propertyBlock.SetColor(BaseColorId, color);
                segments[i].SetPropertyBlock(propertyBlock);
            }
            barRoot.gameObject.SetActive(!health.IsDead);
        }
    }
}
