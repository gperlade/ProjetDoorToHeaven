using System.Collections;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Élimination d'un personnage, placé sur chaque personnage (à côté de Health).
    /// À 0 point de vie : la case est libérée tout de suite, les colliders sont coupés (plus de clic possible),
    /// le personnage tombe (animation de mort du modèle, ou bascule de la capsule provisoire), puis disparaît.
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

        private void Awake()
        {
            health = GetComponent<Health>();
            unit = GetComponent<Unit>();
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
            unit.MarkEliminated();
            foreach (Collider bodyCollider in GetComponentsInChildren<Collider>())
            {
                bodyCollider.enabled = false;
            }
            // Modèle animé : l'animation de mort remplace la bascule de la capsule.
            if (TryGetComponent(out UnitAnimator animated) && animated.HasAnimatedModel)
            {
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

        private IEnumerator FallAndDisappear()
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

            yield return new WaitForSeconds(lingerDuration);
            gameObject.SetActive(false);
        }
    }
}
