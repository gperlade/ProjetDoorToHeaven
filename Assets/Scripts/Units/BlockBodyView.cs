using System.Collections.Generic;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Corps provisoire fait de blocs, construit par le programme en attendant un vrai modèle : Réplicateurs (étape 85), canon de défense
    /// (étape 94), M.A.L.P. armé (étape 106). Présentation seulement : il remplace le modèle humanoïde de l'ennemi, et tombe en morceaux quand il est détruit.
    /// </summary>
    [DisallowMultipleComponent]
    public abstract class BlockBodyView : MonoBehaviour
    {
        /// <summary>Durée de la chute des blocs, plus courte que le délai avant la disparition de l'ennemi.</summary>
        private const float ScatterDuration = 0.9f;
        private const float Gravity = 9.8f;

        protected static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private static Mesh cube;
        private static Material metal; // le même pour tous

        // Morceaux en train de tomber.
        private readonly List<Transform> pieces = new List<Transform>();
        private readonly List<Vector3> speeds = new List<Vector3>();
        private float fallTime = -1f;

        protected Unit Unit { get; private set; }

        /// <summary>Parent de tous les blocs.</summary>
        protected Transform Body { get; private set; }

        /// <summary>Remplace le modèle humanoïde par un corps de blocs. Sans effet s'il en a déjà un. type : null pour une machine de l'équipe.</summary>
        protected static void Attach<T>(GameObject enemy, EnemyTypeData type) where T : BlockBodyView
        {
            if (enemy.TryGetComponent(out BlockBodyView _))
            {
                return;
            }
            Animator animator = enemy.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.gameObject != enemy)
            {
                Renderer skin = animator.GetComponentInChildren<Renderer>(true);
                CreateMetal(skin != null ? skin.sharedMaterial : null);
                animator.gameObject.SetActive(false); // avant le démarrage de UnitAnimator, qui ne trouve alors aucun modèle
            }
            T view = enemy.AddComponent<T>();
            view.Unit = enemy.GetComponent<Unit>();
            view.Body = new GameObject("Blocks").transform;
            view.Body.SetParent(enemy.transform, false);
            view.Body.localScale = Vector3.one * (type != null ? type.ModelScale : 1f);
            view.Build(type);
        }

        /// <summary>Crée les blocs, sous Body.</summary>
        protected abstract void Build(EnemyTypeData type);

        /// <summary>Mouvements du corps, tant qu'il n'est pas détruit.</summary>
        protected abstract void Animate();

        /// <summary>source : un matériau du projet, dont on garde le shader (il est donc toujours dans le jeu compilé).</summary>
        private static void CreateMetal(Material source)
        {
            if (metal != null || source == null)
            {
                return;
            }
            metal = new Material(source.shader) { name = "BlockMetal" };
            if (metal.HasProperty(MetallicId) && metal.HasProperty(SmoothnessId))
            {
                metal.SetFloat(MetallicId, 0.75f);
                metal.SetFloat(SmoothnessId, 0.55f);
            }
        }

        protected static MaterialPropertyBlock Paint(Color color)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetColor(BaseColorId, color);
            return properties;
        }

        /// <summary>Un bloc de métal, sans collider : les clics et les tirs utilisent celui du personnage.</summary>
        protected static Transform AddBlock(Transform parent, Vector3 position, Vector3 size, MaterialPropertyBlock paint, Material material = null)
        {
            if (cube == null)
            {
                cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            }
            var block = new GameObject("Block");
            block.AddComponent<MeshFilter>().sharedMesh = cube;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            var blockRenderer = block.AddComponent<MeshRenderer>();
            Material chosen = material != null ? material : metal;
            if (chosen != null)
            {
                blockRenderer.sharedMaterial = chosen;
            }
            if (paint != null)
            {
                blockRenderer.SetPropertyBlock(paint);
            }
            return block.transform;
        }

        protected virtual void Start()
        {
            if (Unit != null)
            {
                Unit.Eliminated += OnEliminated;
            }
        }

        protected virtual void OnDestroy()
        {
            if (Unit != null)
            {
                Unit.Eliminated -= OnEliminated;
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
            }
            else
            {
                Animate();
            }
        }

        /// <summary>Détruit : les blocs se séparent et tombent.</summary>
        protected virtual void OnEliminated(Unit eliminated)
        {
            if (fallTime >= 0f || Body == null)
            {
                return;
            }
            fallTime = 0f;
            bool visible = UnitVisibility.IsVisibleToPlayer(eliminated);
            foreach (MeshRenderer block in Body.GetComponentsInChildren<MeshRenderer>(true))
            {
                Transform piece = block.transform;
                Vector3 away = piece.position - Body.position;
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
