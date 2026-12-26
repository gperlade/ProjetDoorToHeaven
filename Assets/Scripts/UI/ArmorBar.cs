using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Barre d'armure, juste au-dessus de la barre de vie (GameDesign, « Armures ») : un segment bleu par point d'armure.
    /// Le dernier point restant se vide d'un tiers à chaque dégât d'usure d'une arme classique ; un point détruit
    /// laisse un segment vide (gris foncé). Rien n'est affiché pour un personnage sans armure.
    /// La barre est toujours tournée vers la caméra, et n'est mise à jour que quand l'armure change.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitArmor))]
    public sealed class ArmorBar : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private const float HiddenScale = 0.0001f; // un segment vidé est réduit à rien, sans désactiver son rendu (brouillard de guerre)

        [Tooltip("Matériau non éclairé (URP Unlit) des segments ; leur couleur est changée sans copier le matériau.")]
        [SerializeField] private Material segmentMaterial;
        [Tooltip("Hauteur de la barre au-dessus des pieds du personnage, en mètres (juste au-dessus de la barre de vie).")]
        [SerializeField, Min(0f)] private float height = 2.38f;
        [SerializeField, Min(0.1f)] private float width = 0.8f;
        [SerializeField, Min(0.01f)] private float segmentHeight = 0.07f;
        [SerializeField, Min(0f)] private float segmentGap = 0.03f;
        [SerializeField] private Color armorColor = new Color(0.35f, 0.65f, 1f);
        [SerializeField] private Color emptyColor = new Color(0.10f, 0.12f, 0.16f);

        private UnitArmor armor;
        private Unit unit;
        private Health health; // facultatif : la barre disparaît à la mort, comme la barre de vie
        private Transform barRoot;
        private Transform[] fills;
        private float segmentWidth;
        private Transform cameraTransform;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des prefabs).</summary>
        public void Configure(Material material)
        {
            segmentMaterial = material;
        }

        /// <summary>
        /// Remplissage du segment n° index (de gauche à droite), de 0 à 1 (public pour les tests) : plein pour les points
        /// intacts, (3 − usure) / 3 pour le dernier point restant, vide pour les points détruits.
        /// </summary>
        public static float GetSegmentFill(int index, int currentArmor, int wear)
        {
            if (index < currentArmor - 1)
            {
                return 1f;
            }
            if (index == currentArmor - 1)
            {
                int perPoint = ArmorRules.ClassicDamagePerArmorPoint;
                return (float)(perPoint - Mathf.Clamp(wear, 0, perPoint - 1)) / perPoint;
            }
            return 0f;
        }

        /// <summary>Objet qui porte les segments (null sans armure) : la caméra d'action le cache le temps d'un plan (étape 110).</summary>
        internal Transform Root => barRoot;

        private void Awake()
        {
            armor = GetComponent<UnitArmor>();
            unit = GetComponent<Unit>();
            health = GetComponent<Health>();
            // Créée dès l'Awake pour les gardes (armure du prefab) : le brouillard de guerre peut ainsi la cacher avec le reste.
            Rebuild();
        }

        private void OnEnable()
        {
            armor.Changed += OnArmorChanged;
            if (health != null)
            {
                health.Died += OnDied;
                health.Revived += OnRevived;
            }
            if (unit != null)
            {
                unit.Eliminated += OnEliminated;
            }
            Refresh();
        }

        private void OnDisable()
        {
            armor.Changed -= OnArmorChanged;
            if (health != null)
            {
                health.Died -= OnDied;
                health.Revived -= OnRevived;
            }
            if (unit != null)
            {
                unit.Eliminated -= OnEliminated;
            }
        }

        /// <summary>Canon piraté (étape 94) : il reste debout, mais ce n'est plus une cible.</summary>
        private void OnEliminated(Unit eliminated)
        {
            if (eliminated.IsHacked)
            {
                OnDied(health);
            }
        }

        private void LateUpdate()
        {
            if (barRoot == null)
            {
                return;
            }
            if (cameraTransform == null)
            {
                Camera mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    return;
                }
                cameraTransform = mainCamera.transform;
            }
            barRoot.SetPositionAndRotation(transform.position + Vector3.up * height, cameraTransform.rotation);
        }

        private void OnDied(Health dead)
        {
            if (barRoot != null)
            {
                barRoot.gameObject.SetActive(false);
            }
        }

        /// <summary>Soldat à terre secouru (étape 33) : la barre réapparaît.</summary>
        private void OnRevived(Health revived)
        {
            if (barRoot != null)
            {
                barRoot.gameObject.SetActive(true);
            }
            Refresh();
        }

        private void OnArmorChanged(UnitArmor changed)
        {
            // Nouvelle armure (classe du soldat) : le nombre de segments peut changer.
            if (fills == null ? changed.Max > 0 : fills.Length != changed.Max)
            {
                Rebuild();
            }
            Refresh();
        }

        /// <summary>Crée (ou recrée) un segment par point d'armure : un fond gris foncé et un remplissage bleu devant.</summary>
        private void Rebuild()
        {
            if (barRoot != null)
            {
                Destroy(barRoot.gameObject);
                barRoot = null;
                fills = null;
            }

            int count = armor.Max;
            if (count <= 0)
            {
                return;
            }

            barRoot = new GameObject("ArmorBar").transform;
            barRoot.SetParent(transform, false);
            segmentWidth = Mathf.Max(0.01f, (width - segmentGap * (count - 1)) / count);
            fills = new Transform[count];
            var propertyBlock = new MaterialPropertyBlock();

            for (int i = 0; i < count; i++)
            {
                float centerX = -width / 2f + segmentWidth / 2f + i * (segmentWidth + segmentGap);
                CreateQuad("ArmorSegment_" + (i + 1), new Vector3(centerX, 0f, 0f), new Vector3(segmentWidth, segmentHeight, 1f), emptyColor, propertyBlock);
                // Remplissage légèrement devant le fond (la barre regarde dans le même sens que la caméra).
                fills[i] = CreateQuad("ArmorFill_" + (i + 1), new Vector3(centerX, 0f, -0.002f), new Vector3(segmentWidth, segmentHeight, 1f), armorColor, propertyBlock);
            }
        }

        private Transform CreateQuad(string objectName, Vector3 localPosition, Vector3 localScale, Color color, MaterialPropertyBlock propertyBlock)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objectName;
            Destroy(quad.GetComponent<Collider>()); // la barre ne doit pas gêner les clics
            quad.layer = gameObject.layer;
            quad.transform.SetParent(barRoot, false);
            quad.transform.localPosition = localPosition;
            quad.transform.localScale = localScale;

            var quadRenderer = quad.GetComponent<Renderer>();
            quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quadRenderer.receiveShadows = false;
            if (segmentMaterial != null)
            {
                quadRenderer.sharedMaterial = segmentMaterial;
            }
            propertyBlock.SetColor(BaseColorId, color);
            quadRenderer.SetPropertyBlock(propertyBlock);
            return quad.transform;
        }

        /// <summary>Remplit chaque segment depuis la gauche selon l'armure restante.</summary>
        private void Refresh()
        {
            if (fills == null)
            {
                return;
            }

            barRoot.gameObject.SetActive(health == null || !health.IsDead);
            float left = -width / 2f;
            for (int i = 0; i < fills.Length; i++)
            {
                float fill = GetSegmentFill(i, armor.Current, armor.Wear);
                float segmentLeft = left + i * (segmentWidth + segmentGap);
                float fillWidth = Mathf.Max(HiddenScale, segmentWidth * fill);
                fills[i].localPosition = new Vector3(segmentLeft + fillWidth / 2f, 0f, -0.002f);
                fills[i].localScale = new Vector3(fillWidth, fill > 0f ? segmentHeight : HiddenScale, 1f);
            }
        }
    }
}
