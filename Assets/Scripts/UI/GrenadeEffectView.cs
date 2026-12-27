using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Effet visuel de la grenade (provisoire ; son : MissionSounds) : une petite sphère suit une trajectoire en arc
    /// jusqu'au point d'impact, puis une boule lumineuse grossit et s'efface à l'explosion.
    /// Les deux objets sont des enfants désactivés de cet objet, réutilisés à chaque lancer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GrenadeEffectView : MonoBehaviour
    {
        [Tooltip("Lanceur de grenades à suivre. Si vide, il est recherché.")]
        [SerializeField] private GrenadeThrower thrower;
        [Tooltip("Objet de la grenade en vol (enfant désactivé).")]
        [SerializeField] private Transform projectile;
        [Tooltip("Objet de l'explosion (enfant désactivé), une sphère de 1 m de diamètre.")]
        [SerializeField] private Transform blast;
        [Tooltip("Hauteur du sommet de la trajectoire au-dessus du plus haut des deux points, en mètres.")]
        [SerializeField, Min(0f)] private float arcHeight = 2.5f;
        [Tooltip("Diamètre final de l'explosion, en mètres (le carré de 3 × 3 cases en fait environ 3).")]
        [SerializeField, Min(0.1f)] private float blastDiameter = 3.4f;
        [Tooltip("Durée de l'explosion, en secondes.")]
        [SerializeField, Min(0.05f)] private float blastDuration = 0.45f;

        [Tooltip("Couleur de l'éclair d'une grenade étourdissante (étape 47).")]
        [SerializeField] private Color stunColor = new Color(0.35f, 0.9f, 2.4f, 0.6f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock stunProperties;
        private Vector3 flightStart;
        private Vector3 flightEnd;
        private float flightDuration;
        private float flightTime = -1f;
        private bool fliesStraight;

        /// <summary>Une explosion en cours. Plusieurs à la fois pendant une réaction en chaîne (étape 69).</summary>
        private sealed class Blast
        {
            public Transform Ball;
            public float Time = -1f;
            public float Diameter;
        }

        private readonly List<Blast> blasts = new List<Blast>();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GrenadeThrower grenadeThrower, Transform projectileObject, Transform blastObject)
        {
            thrower = grenadeThrower;
            projectile = projectileObject;
            blast = blastObject;
        }

        private void Awake()
        {
            if (thrower == null)
            {
                thrower = FindAnyObjectByType<GrenadeThrower>();
            }
            SetActive(projectile, false);
            SetActive(blast, false);
            FieldDeviceView.Create(transform.parent); // étape 90 : fumée, leurre, balise
        }

        private void OnEnable()
        {
            if (thrower != null)
            {
                thrower.ThrowStarted += OnThrowStarted;
                thrower.Exploded += OnExploded;
                thrower.DeviceLanded += OnDeviceLanded;
            }
        }

        private void OnDisable()
        {
            if (thrower != null)
            {
                thrower.ThrowStarted -= OnThrowStarted;
                thrower.Exploded -= OnExploded;
                thrower.DeviceLanded -= OnDeviceLanded;
            }
        }

        private void OnThrowStarted(Unit unit, Vector3 from, Vector3 to, float duration)
        {
            flightStart = from;
            flightEnd = to;
            flightDuration = Mathf.Max(0.01f, duration);
            flightTime = 0f;
            fliesStraight = unit != null && unit.TryGetComponent(out UnitGrenades grenades) && grenades.Data.FliesStraight; // étape 163
            SetActive(projectile, true);
            UpdateProjectile();
        }

        /// <summary>Objet posé (étape 90) : l'objet en vol disparaît, sans boule d'explosion.</summary>
        private void OnDeviceLanded(Vector3 point)
        {
            flightTime = -1f;
            SetActive(projectile, false);
        }

        private void OnExploded(GrenadeExplosion explosion)
        {
            flightTime = -1f;
            SetActive(projectile, false);
            if (blast != null)
            {
                Blast current = GetFreeBlast();
                if (current.Ball.TryGetComponent(out Renderer blastRenderer))
                {
                    // Bleu pour une grenade étourdissante, couleur du matériau sinon.
                    stunProperties ??= new MaterialPropertyBlock();
                    stunProperties.SetColor(BaseColorId, stunColor);
                    blastRenderer.SetPropertyBlock(explosion.IsStun ? stunProperties : null);
                }
                current.Ball.position = explosion.WorldCenter + Vector3.up * 0.5f;
                current.Time = 0f;
                current.Diameter = blastDiameter * (2 * explosion.Radius + 1) / 3f; // 3 × 3 cases : le diamètre réglé
                SetActive(current.Ball, true);
                UpdateBlast(current);
            }
        }

        /// <summary>Boule d'explosion libre ; copiée si les autres sont encore visibles.</summary>
        private Blast GetFreeBlast()
        {
            for (int i = 0; i < blasts.Count; i++)
            {
                if (blasts[i].Time < 0f)
                {
                    return blasts[i];
                }
            }
            var added = new Blast { Ball = blasts.Count == 0 ? blast : Instantiate(blast, blast.parent) };
            blasts.Add(added);
            return added;
        }

        private void Update()
        {
            if (flightTime >= 0f)
            {
                flightTime += Time.deltaTime;
                UpdateProjectile();
            }
            for (int i = 0; i < blasts.Count; i++)
            {
                if (blasts[i].Time >= 0f)
                {
                    blasts[i].Time += Time.deltaTime;
                    UpdateBlast(blasts[i]);
                }
            }
        }

        /// <summary>Position sur l'arc : ligne droite de départ à arrivée, plus une bosse en parabole.</summary>
        private void UpdateProjectile()
        {
            if (projectile == null)
            {
                return;
            }

            float t = Mathf.Clamp01(flightTime / flightDuration);
            float peak = Mathf.Max(flightStart.y, flightEnd.y) + arcHeight - Mathf.Lerp(flightStart.y, flightEnd.y, 0.5f);
            Vector3 position = Vector3.Lerp(flightStart, flightEnd, t) + (fliesStraight ? Vector3.zero : Vector3.up * (4f * peak * t * (1f - t)));
            projectile.position = position;
        }

        /// <summary>La boule grossit vite puis disparaît.</summary>
        private void UpdateBlast(Blast current)
        {
            float t = current.Time / blastDuration;
            if (t >= 1f)
            {
                current.Time = -1f;
                SetActive(current.Ball, false);
                return;
            }

            float grow = 1f - (1f - t) * (1f - t); // rapide au début, plus lent à la fin
            float size = current.Diameter * Mathf.Lerp(0.2f, 1f, grow) * (t > 0.6f ? Mathf.Lerp(1f, 0.85f, (t - 0.6f) / 0.4f) : 1f);
            current.Ball.localScale = Vector3.one * size;
        }

        private static void SetActive(Transform target, bool active)
        {
            if (target != null && target.gameObject.activeSelf != active)
            {
                target.gameObject.SetActive(active);
            }
        }
    }
}
