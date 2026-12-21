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

        /// <summary>Coût d'un tir en points d'action (GameDesign) : 1 sur 2, soit jusqu'à 2 tirs par tour.</summary>
        public const int ShotActionCost = 1;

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

            // Le tir coûte 1 point d'action. Le mode visée n'est accessible qu'avec au moins 1 point
            // (TargetingController.CanStartAiming) : sans point, le tir est refusé par sécurité.
            if (shooter.TryGetComponent(out UnitActionPoints points) && !points.TrySpend(ShotActionCost))
            {
                Debug.LogWarning(LogPrefix + $"{shooter.DisplayName} n'a plus de point d'action : tir annulé.", this);
                return;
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
