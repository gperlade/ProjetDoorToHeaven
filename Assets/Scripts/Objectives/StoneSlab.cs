using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Dalle gravée des Anciens (étape 125, image provisoire faite par le code) : une pierre plate et des lignes lumineuses, qui passent du bleu au
    /// vert à mesure qu'on la déchiffre. Sans collision : on marche dessus.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoneSlab : MonoBehaviour
    {
        private const int LineCount = 4;
        private static readonly Color StoneColor = new Color(0.42f, 0.43f, 0.41f);
        private static readonly Color UnreadColor = new Color(0.35f, 0.75f, 1f);
        private static readonly Color ReadColor = new Color(0.35f, 0.9f, 0.45f);

        private Material glyphs;
        private Material plain; // sans matériau de pierre

        /// <summary>stone : matériau des murs de pierre de la carte ; sans lui, une couleur unie.</summary>
        public static StoneSlab Create(Vector3 position, Transform parent, int number, Material stone)
        {
            var root = new GameObject("StoneSlab_" + number);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, number * 25f, 0f));
            var slab = root.AddComponent<StoneSlab>();
            slab.Build(number, stone);
            return slab;
        }

        /// <summary>progress : part déchiffrée, de 0 à 1.</summary>
        public void Show(float progress)
        {
            glyphs.color = Color.Lerp(UnreadColor, ReadColor, Mathf.Clamp01(progress));
        }

        private void Build(int number, Material stone)
        {
            if (stone == null)
            {
                stone = plain = new Material(Shader.Find("Sprites/Default")) { name = "Slab", color = StoneColor };
            }
            glyphs = new Material(Shader.Find("Sprites/Default")) { name = "SlabGlyphs" };
            Add("Stone", new Vector3(0f, 0.06f, 0f), new Vector3(0.95f, 0.12f, 0.75f), stone);
            var random = new System.Random(number * 31);
            for (int i = 0; i < LineCount; i++)
            {
                float length = 0.4f + 0.35f * (float)random.NextDouble();
                Add("Line", new Vector3(-0.4f + length / 2f, 0.125f, -0.25f + i * 0.165f), new Vector3(length, 0.012f, 0.06f), glyphs);
            }
            Show(0f);
        }

        private void Add(string partName, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void OnDestroy()
        {
            if (plain != null)
            {
                Destroy(plain);
            }
            Destroy(glyphs);
        }
    }
}
