using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Corps provisoire d'un Réplicateur (étape 85) : une araignée de petits blocs de métal, construite par le programme en attendant un vrai
    /// modèle. Présentation seulement : elle tourne dans le sens de la marche, remue les pattes, et tombe en morceaux quand elle est détruite.
    /// Ajoutée par UnitEnemyType quand la fiche coche « Corps de blocs » ; le modèle humanoïde de l'ennemi est alors éteint.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReplicatorView : MonoBehaviour
    {
        private const int LegPairs = 4;
        private const float TurnSpeed = 540f;
        /// <summary>Durée de la chute des blocs, plus courte que le délai avant la disparition de l'ennemi.</summary>
        private const float ScatterDuration = 0.9f;
        private const float Gravity = 9.8f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private static Mesh cube;
        private static Material metal; // le même pour tous

        private readonly List<Transform> legs = new List<Transform>();
        private Transform body;
        private Unit unit;
        private Vector3 lastPosition;
        private Quaternion facing = Quaternion.identity;
        private float walk;

        // Morceaux en train de tomber.
        private readonly List<Transform> pieces = new List<Transform>();
        private readonly List<Vector3> speeds = new List<Vector3>();
        private float fallTime = -1f;

        /// <summary>Remplace le modèle humanoïde de cet ennemi. Sans effet s'il a déjà son corps de blocs.</summary>
        public static void Attach(GameObject enemy, EnemyTypeData type)
        {
            if (enemy.TryGetComponent(out ReplicatorView _))
            {
                return;
            }
            Material source = null;
            Animator animator = enemy.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.gameObject != enemy)
            {
                Renderer skin = animator.GetComponentInChildren<Renderer>(true);
                source = skin != null ? skin.sharedMaterial : null;
                animator.gameObject.SetActive(false); // avant le démarrage de UnitAnimator, qui ne trouve alors aucun modèle
            }
            enemy.AddComponent<ReplicatorView>().Build(type, source);
        }

        /// <summary>Corps, tête et pattes. source : un matériau du projet, dont on garde le shader (il est donc toujours dans le jeu compilé).</summary>
        private void Build(EnemyTypeData type, Material source)
        {
            unit = GetComponent<Unit>();
            body = new GameObject("Blocks").transform;
            body.SetParent(transform, false);
            body.localScale = Vector3.one * type.ModelScale;

            if (metal == null && source != null)
            {
                metal = new Material(source.shader) { name = "Replicator" };
                if (metal.HasProperty(MetallicId) && metal.HasProperty(SmoothnessId))
                {
                    metal.SetFloat(MetallicId, 0.75f);
                    metal.SetFloat(SmoothnessId, 0.55f);
                }
            }
            Material material = metal;
            var properties = new MaterialPropertyBlock();
            properties.SetColor(BaseColorId, type.Tint);
            var dark = new MaterialPropertyBlock();
            dark.SetColor(BaseColorId, type.Tint * 0.55f);

            AddBlock(body, new Vector3(0f, 0.30f, -0.12f), new Vector3(0.34f, 0.16f, 0.36f), material, properties);
            AddBlock(body, new Vector3(0f, 0.41f, -0.16f), new Vector3(0.22f, 0.10f, 0.22f), material, dark);
            AddBlock(body, new Vector3(0f, 0.28f, 0.14f), new Vector3(0.22f, 0.13f, 0.20f), material, properties);
            AddBlock(body, new Vector3(-0.07f, 0.30f, 0.27f), new Vector3(0.06f, 0.07f, 0.10f), material, dark);
            AddBlock(body, new Vector3(0.07f, 0.30f, 0.27f), new Vector3(0.06f, 0.07f, 0.10f), material, dark);
            for (int pair = 0; pair < LegPairs; pair++)
            {
                float along = 0.18f - 0.13f * pair;
                float spread = 25f - 22f * pair; // en éventail, de l'avant vers l'arrière
                AddLeg(new Vector3(0.14f, 0.30f, along), 90f - spread, material, properties, dark);
                AddLeg(new Vector3(-0.14f, 0.30f, along), -90f + spread, material, properties, dark);
            }
            facing = transform.rotation;
            lastPosition = transform.position;
        }

        /// <summary>Une patte : la cuisse monte, le tibia redescend jusqu'au sol.</summary>
        private void AddLeg(Vector3 hip, float yaw, Material material, MaterialPropertyBlock light, MaterialPropertyBlock dark)
        {
            Transform leg = new GameObject("Leg").transform;
            leg.SetParent(body, false);
            leg.localPosition = hip;
            leg.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Transform thigh = AddBlock(leg, new Vector3(0f, 0.07f, 0.13f), new Vector3(0.05f, 0.05f, 0.27f), material, light);
            thigh.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            Transform shin = AddBlock(leg, new Vector3(0f, -0.08f, 0.30f), new Vector3(0.04f, 0.42f, 0.04f), material, dark);
            shin.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            legs.Add(leg);
        }

        private static Transform AddBlock(Transform parent, Vector3 position, Vector3 size, Material material, MaterialPropertyBlock properties)
        {
            if (cube == null)
            {
                cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            }
            var block = new GameObject("Block"); // sans collider : les clics et les tirs utilisent celui du personnage
            block.AddComponent<MeshFilter>().sharedMesh = cube;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            var blockRenderer = block.AddComponent<MeshRenderer>();
            if (material != null)
            {
                blockRenderer.sharedMaterial = material;
            }
            blockRenderer.SetPropertyBlock(properties);
            return block.transform;
        }

        private void Start()
        {
            if (unit != null)
            {
                unit.Eliminated += OnEliminated;
            }
            lastPosition = transform.position;
        }

        private void OnDestroy()
        {
            if (unit != null)
            {
                unit.Eliminated -= OnEliminated;
            }
            foreach (Transform piece in pieces)
            {
                if (piece != null)
                {
                    Destroy(piece.gameObject);
                }
            }
        }

        private void OnDisable()
        {
            HidePieces(); // l'ennemi détruit vient de disparaître de la carte
        }

        private void LateUpdate()
        {
            if (fallTime >= 0f)
            {
                Scatter();
                return;
            }
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance > 0.0005f)
            {
                facing = Quaternion.LookRotation(delta);
                walk += distance * 14f;
                for (int i = 0; i < legs.Count; i++)
                {
                    // Une patte sur deux avance pendant que l'autre pose.
                    float phase = walk + (i % 4 < 2 ? 0f : Mathf.PI) + i * 0.4f;
                    Vector3 angles = legs[i].localEulerAngles;
                    legs[i].localRotation = Quaternion.Euler(-14f * Mathf.Max(0f, Mathf.Sin(phase)), angles.y, 0f);
                }
            }
            body.rotation = Quaternion.RotateTowards(body.rotation, facing, TurnSpeed * Time.deltaTime);
        }

        /// <summary>Détruit : les blocs se séparent et tombent.</summary>
        private void OnEliminated(Unit eliminated)
        {
            if (fallTime >= 0f || body == null)
            {
                return;
            }
            fallTime = 0f;
            bool visible = UnitVisibility.IsVisibleToPlayer(eliminated);
            foreach (MeshRenderer block in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                Transform piece = block.transform;
                Vector3 away = piece.position - body.position;
                piece.SetParent(null, true);
                block.enabled = visible;
                pieces.Add(piece);
                speeds.Add(new Vector3(away.x * 4f, 1.2f + 2f * Random.value, away.z * 4f));
            }
        }

        private void Scatter()
        {
            fallTime += Time.deltaTime;
            float ground = transform.position.y + 0.03f;
            for (int i = 0; i < pieces.Count; i++)
            {
                Transform piece = pieces[i];
                if (piece == null || (piece.position.y <= ground && speeds[i].y <= 0f))
                {
                    continue; // posé au sol
                }
                speeds[i] += Vector3.down * (Gravity * Time.deltaTime);
                Vector3 position = piece.position + speeds[i] * Time.deltaTime;
                position.y = Mathf.Max(ground, position.y);
                piece.position = position;
                piece.Rotate(speeds[i].z * 90f * Time.deltaTime, 0f, speeds[i].x * 90f * Time.deltaTime);
            }
            if (fallTime >= ScatterDuration + 1f)
            {
                HidePieces();
            }
        }

        private void HidePieces()
        {
            foreach (Transform piece in pieces)
            {
                if (piece != null)
                {
                    piece.gameObject.SetActive(false);
                }
            }
        }
    }
}
