using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Animation du tir de suppression (GameDesign, « Classes et compétences ») : tant qu'un garde est sous suppression,
    /// le soldat qui l'a posée tire à intervalle régulier un trait qui passe juste à côté de lui.
    /// Purement visuel : aucun jet, aucun dégât, aucun point d'action ni munition.
    /// Les traits sont des copies d'un modèle (LineRenderer désactivé), réutilisées.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SuppressionFireView : MonoBehaviour
    {
        private struct Bolt
        {
            public LineRenderer Line;
            public float TimeLeft;
        }

        [Tooltip("Modèle de trait (LineRenderer désactivé), copié pour chaque tir.")]
        [SerializeField] private LineRenderer boltTemplate;
        [Tooltip("Temps moyen entre deux tirs d'un même tireur, en secondes.")]
        [SerializeField, Min(0.2f)] private float interval = 1.1f;
        [Tooltip("Variation aléatoire de l'intervalle, en secondes (plus ou moins).")]
        [SerializeField, Min(0f)] private float intervalJitter = 0.35f;
        [Tooltip("Durée d'affichage d'un trait, en secondes.")]
        [SerializeField, Min(0.01f)] private float boltDuration = 0.25f;
        [Tooltip("Hauteur de départ du trait (arme du tireur), en mètres au-dessus des pieds.")]
        [SerializeField, Min(0f)] private float muzzleHeight = 1.4f;
        [Tooltip("Hauteur visée près de la cible, en mètres au-dessus des pieds.")]
        [SerializeField, Min(0f)] private float targetHeight = 1.1f;
        [Tooltip("Écart du trait par rapport à la cible, en mètres : il passe à côté (tir d'intimidation).")]
        [SerializeField, Min(0f)] private float missOffset = 0.7f;

        private readonly List<UnitSuppression> suppressions = new List<UnitSuppression>();
        private readonly List<float> nextShotTimes = new List<float>();
        private readonly List<Bolt> activeBolts = new List<Bolt>();
        private readonly Stack<LineRenderer> pool = new Stack<LineRenderer>();
        private float baseWidth = 0.05f;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(LineRenderer template)
        {
            boltTemplate = template;
        }

        private void Awake()
        {
            if (boltTemplate != null)
            {
                baseWidth = boltTemplate.widthMultiplier;
                boltTemplate.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            suppressions.AddRange(FindObjectsByType<UnitSuppression>());
            for (int i = 0; i < suppressions.Count; i++)
            {
                nextShotTimes.Add(-1f);
            }
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = 0; i < suppressions.Count; i++)
            {
                UnitSuppression suppression = suppressions[i];
                bool firing = suppression != null && suppression.IsActive
                    && TargetFinder.IsInPlay(suppression.Unit) && TargetFinder.IsInPlay(suppression.Source);
                if (!firing)
                {
                    nextShotTimes[i] = -1f;
                    continue;
                }

                if (nextShotTimes[i] < 0f)
                {
                    nextShotTimes[i] = now + 0.3f; // premier tir peu après la pose de l'effet
                }
                else if (now >= nextShotTimes[i])
                {
                    FireBolt(suppression.Source, suppression.Unit);
                    nextShotTimes[i] = now + interval + Random.Range(-intervalJitter, intervalJitter);
                }
            }

            UpdateBolts();
        }

        /// <summary>Un trait du tireur vers un point juste à côté de la cible, qui continue un peu plus loin.</summary>
        private void FireBolt(Unit shooter, Unit target)
        {
            if (boltTemplate == null)
            {
                return;
            }

            Vector3 start = shooter.transform.position + Vector3.up * muzzleHeight;
            Vector3 end = target.transform.position + Vector3.up * targetHeight;
            Vector3 direction = (end - start).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            float sideSign = Random.value < 0.5f ? -1f : 1f;
            end += side * (missOffset * sideSign) + Vector3.up * Random.Range(-0.2f, 0.4f) + direction * 2.5f;

            LineRenderer line = pool.Count > 0 ? pool.Pop() : Instantiate(boltTemplate, transform);
            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.widthMultiplier = baseWidth;
            line.gameObject.SetActive(true);
            activeBolts.Add(new Bolt { Line = line, TimeLeft = boltDuration });
        }

        /// <summary>Les traits s'amincissent puis disparaissent ; ils retournent alors dans la réserve.</summary>
        private void UpdateBolts()
        {
            for (int i = activeBolts.Count - 1; i >= 0; i--)
            {
                Bolt bolt = activeBolts[i];
                bolt.TimeLeft -= Time.deltaTime;
                if (bolt.TimeLeft <= 0f)
                {
                    bolt.Line.gameObject.SetActive(false);
                    pool.Push(bolt.Line);
                    activeBolts.RemoveAt(i);
                    continue;
                }
                bolt.Line.widthMultiplier = baseWidth * (bolt.TimeLeft / boltDuration);
                activeBolts[i] = bolt;
            }
        }
    }
}
