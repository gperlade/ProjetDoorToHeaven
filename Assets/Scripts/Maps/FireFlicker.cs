using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Feu d'un brasero ou d'un foyer (étape 40b) : la lumière vacille et les flammes changent de hauteur.
    /// Effet visuel seulement : il ne touche ni au jeu ni au hasard des cartes et du combat.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FireFlicker : MonoBehaviour
    {
        [SerializeField] private Light fireLight;
        [SerializeField] private Transform flames;
        [SerializeField, Min(0.1f)] private float speed = 5f;

        private float baseIntensity;
        private Vector3 baseFlamesScale;
        private float offset;

        /// <summary>Réglage appliqué par l'outil d'éditeur qui crée les prefabs.</summary>
        public void Configure(Light lightToFlicker, Transform flameRoot)
        {
            fireLight = lightToFlicker;
            flames = flameRoot;
        }

        private void Awake()
        {
            baseIntensity = fireLight != null ? fireLight.intensity : 0f;
            baseFlamesScale = flames != null ? flames.localScale : Vector3.one;
            // Chaque feu a son propre rythme (d'après sa position : rien à tirer au hasard).
            Vector3 position = transform.position;
            offset = Mathf.Abs(position.x * 7.31f + position.z * 3.17f) % 100f;
        }

        private void Update()
        {
            float time = Time.time * speed + offset;
            if (fireLight != null)
            {
                fireLight.intensity = baseIntensity * (0.75f + 0.5f * Mathf.PerlinNoise(time, offset));
            }
            if (flames != null)
            {
                float height = 0.8f + 0.4f * Mathf.PerlinNoise(offset, time * 1.3f);
                flames.localScale = new Vector3(baseFlamesScale.x, baseFlamesScale.y * height, baseFlamesScale.z);
            }
        }
    }
}
