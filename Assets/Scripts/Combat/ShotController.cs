using System;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Exécute les tirs confirmés en mode visée, placé sur "Squad" à côté de TargetingController.
    /// Pour chaque tir : le tireur dépense tous ses points, le tir est résolu (touché ou raté, dégâts),
    /// les dégâts sont appliqués à la cible, puis ShotResolved prévient les affichages (trait, texte flottant).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TargetingController))]
    public sealed class ShotController : MonoBehaviour
    {
        private const string LogPrefix = "[ShotController] ";

        private TargetingController targeting;
        private IRandomSource random;

        /// <summary>Prévient qu'un tir vient d'être résolu (tireur, cible, résultat).</summary>
        public event Action<Unit, Unit, ShotResult> ShotResolved;

        /// <summary>Remplace la source de hasard (utile pour des tests). Par défaut : vrai hasard.</summary>
        public void SetRandomSource(IRandomSource source)
        {
            random = source ?? new SystemRandomSource();
        }

        private void Awake()
        {
            targeting = GetComponent<TargetingController>();
            random ??= new SystemRandomSource();
        }

        private void OnEnable()
        {
            targeting.ShotConfirmed += OnShotConfirmed;
        }

        private void OnDisable()
        {
            targeting.ShotConfirmed -= OnShotConfirmed;
        }

        private void OnShotConfirmed(ShotPrediction prediction)
        {
            Unit shooter = prediction.Shooter;
            Unit target = prediction.Target;
            if (shooter == null || target == null)
            {
                return;
            }

            // Le tir termine les actions du soldat (GameDesign) : il remet ses points à 0.
            if (shooter.TryGetComponent(out UnitActionPoints points))
            {
                points.SpendAll();
            }

            ShotResult result = ShotResolver.Resolve(prediction.HitChance, prediction.MinDamage, prediction.MaxDamage, random);
            Debug.Log(LogPrefix + $"{shooter.DisplayName} tire sur {target.DisplayName} : tirage {result.Roll} pour {prediction.HitChance} % → "
                + (result.IsHit ? $"touché, {result.Damage} dégâts." : "raté."), this);

            if (result.IsHit && target.TryGetComponent(out Health health))
            {
                health.TakeDamage(result.Damage);
            }

            ShotResolved?.Invoke(shooter, target, result);
        }
    }
}
