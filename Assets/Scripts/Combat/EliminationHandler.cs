using System.Collections;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Élimination d'un personnage, placé sur chaque personnage (à côté de Health).
    /// À 0 point de vie : la case est libérée tout de suite, les colliders sont coupés (plus de clic possible),
    /// le personnage tombe (animation de mort du modèle, ou bascule de la capsule provisoire), puis disparaît.
    /// Soldat avec UnitDowned (étape 33) : à 0 point, il se couche seulement (LieDown) ; UnitDowned appelle Eliminate s'il meurt
    /// pour de bon, ou GetUp s'il est secouru.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health), typeof(Unit))]
    public sealed class EliminationHandler : MonoBehaviour
    {
        [Tooltip("Durée de la chute, en secondes.")]
        [SerializeField, Min(0f)] private float fallDuration = 0.4f;
        [Tooltip("Temps passé au sol avant de disparaître, en secondes.")]
        [SerializeField, Min(0f)] private float lingerDuration = 1.2f;

        private Health health;
        private Unit unit;
        private UnitDowned downed;
        private Coroutine fall;
        private bool lying;
        private Quaternion standingRotation;

        private void Awake()
        {
            health = GetComponent<Health>();
            unit = GetComponent<Unit>();
            downed = GetComponent<UnitDowned>();
        }

        private void OnEnable()
        {
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Died -= OnDied;
        }

        private void OnDied(Health deadHealth)
        {
            if (downed != null && downed.enabled)
            {
                return; // soldat à terre : UnitDowned décide (LieDown, puis GetUp ou Eliminate)
            }
            Eliminate();
        }

        /// <summary>Soldat à terre : il se couche sur sa case (la capsule bascule ; le modèle animé joue déjà sa chute).</summary>
        public void LieDown()
        {
            if (lying)
            {
                return;
            }
            lying = true;
            standingRotation = transform.rotation;
            if (!(TryGetComponent(out UnitAnimator animated) && animated.HasAnimatedModel))
            {
                fall = StartCoroutine(Fall());
            }
        }

        /// <summary>Déjà à terre quand la mission a été sauvegardée (étape 55) : couché, sans animation de chute.</summary>
        internal void LieDownAtOnce()
        {
            if (lying)
            {
                return;
            }
            lying = true;
            standingRotation = transform.rotation;
            if (TryGetComponent(out UnitAnimator animated) && animated.HasAnimatedModel)
            {
                animated.LieDownAtOnce();
            }
            else
            {
                transform.rotation = standingRotation * Quaternion.Euler(0f, 0f, 90f);
            }
        }

        /// <summary>Soldat secouru : il se relève (la capsule reprend sa position ; le modèle animé est remis debout par UnitAnimator).</summary>
        public void GetUp()
        {
            if (!lying)
            {
                return;
            }
            lying = false;
            if (fall != null)
            {
                StopCoroutine(fall);
                fall = null;
            }
            if (!(TryGetComponent(out UnitAnimator animated) && animated.HasAnimatedModel))
            {
                transform.rotation = standingRotation;
            }
        }

        /// <summary>Élimination définitive : retiré de la grille, plus de clic, chute (si besoin) puis disparition.</summary>
        public void Eliminate()
        {
            if (unit.IsEliminated)
            {
                return;
            }
            unit.MarkEliminated();
            foreach (Collider bodyCollider in GetComponentsInChildren<Collider>())
            {
                bodyCollider.enabled = false;
            }
            // Modèle animé : l'animation de mort remplace la bascule de la capsule.
            if (lying)
            {
                StartCoroutine(Disappear()); // déjà couché : il disparaît après un moment
            }
            else if (TryGetComponent(out UnitAnimator animated) && animated.HasAnimatedModel)
            {
                if (unit.IsDetained)
                {
                    animated.Collapse(); // capturé vivant : sans l'événement de mort, il s'effondre quand même
                }
                StartCoroutine(PlayDeathAndDisappear(animated.DeathDuration));
            }
            else
            {
                StartCoroutine(FallAndDisappear());
            }
        }

        private IEnumerator PlayDeathAndDisappear(float deathDuration)
        {
            yield return new WaitForSeconds(deathDuration + lingerDuration);
            gameObject.SetActive(false);
        }

        private IEnumerator Disappear()
        {
            if (fall != null)
            {
                yield return fall;
            }
            yield return new WaitForSeconds(lingerDuration);
            gameObject.SetActive(false);
        }

        private IEnumerator FallAndDisappear()
        {
            yield return Fall();
            yield return new WaitForSeconds(lingerDuration);
            gameObject.SetActive(false);
        }

        private IEnumerator Fall()
        {
            // Le pivot du personnage est à ses pieds : une rotation de 90° le couche sur le côté.
            Quaternion start = transform.rotation;
            Quaternion end = start * Quaternion.Euler(0f, 0f, 90f);
            for (float time = 0f; time < fallDuration; time += Time.deltaTime)
            {
                float progress = time / fallDuration;
                transform.rotation = Quaternion.Slerp(start, end, progress * progress); // accélère comme une chute
                yield return null;
            }
            transform.rotation = end;
        }
    }
}
