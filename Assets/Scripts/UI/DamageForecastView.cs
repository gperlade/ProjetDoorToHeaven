using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Dégâts prévus sur les barres de vie (étape 131) : pendant la visée d'un tir, d'une grenade ou d'un conteneur, les points de vie que
    /// l'attaque ferait perdre clignotent en jaune (sombre : seulement avec de bons dégâts). Créé par TargetingHud au début de la mission.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DamageForecastView : MonoBehaviour
    {
        private readonly List<HealthBar> shown = new List<HealthBar>();
        private TargetingController targeting;
        private GrenadeController grenade;

        public static DamageForecastView Create(MonoBehaviour owner, TargetingController targeting)
        {
            var view = owner.gameObject.AddComponent<DamageForecastView>();
            view.targeting = targeting;
            view.grenade = FindAnyObjectByType<GrenadeController>();
            targeting.AimStarted += view.Refresh;
            targeting.AimEnded += view.Refresh;
            targeting.TargetChanged += view.Refresh;
            targeting.Explosives.Changed += view.Refresh;
            if (view.grenade != null)
            {
                view.grenade.ChoiceStarted += view.Refresh;
                view.grenade.ChoiceEnded += view.Refresh;
                view.grenade.PreviewChanged += view.Refresh;
            }
            return view;
        }

        private void OnDestroy()
        {
            if (targeting != null)
            {
                targeting.AimStarted -= Refresh;
                targeting.AimEnded -= Refresh;
                targeting.TargetChanged -= Refresh;
                targeting.Explosives.Changed -= Refresh;
            }
            if (grenade != null)
            {
                grenade.ChoiceStarted -= Refresh;
                grenade.ChoiceEnded -= Refresh;
                grenade.PreviewChanged -= Refresh;
            }
        }

        private void Refresh()
        {
            foreach (HealthBar bar in shown)
            {
                if (bar != null)
                {
                    bar.ShowForecast(0, 0);
                }
            }
            shown.Clear();
            if (targeting != null && targeting.IsAiming)
            {
                if (targeting.Explosives.Current != null)
                {
                    ShowBlast(targeting.Explosives.Victims, targeting.Explosives.Current.Damage);
                }
                else if (targeting.CurrentTarget != null)
                {
                    Show(targeting.CurrentTarget, GetForecast(targeting));
                }
            }
            else if (grenade != null && grenade.IsChoosing && grenade.Item.Damage > 0)
            {
                ShowBlast(grenade.PreviewUnits, grenade.Item.Damage);
            }
        }

        /// <summary>Ce que la visée en cours ferait perdre à sa cible ; rien pour une suppression ou une analyse.</summary>
        public static DamageForecast GetForecast(TargetingController targeting)
        {
            switch (targeting.Purpose)
            {
                case AimPurpose.Shot:
                case AimPurpose.AssaultShot:
                case AimPurpose.AimedShot:
                    return DamageForecast.ForShot(targeting.Prediction);
                case AimPurpose.AncientWave:
                    return DamageForecast.ForDamage(targeting.CurrentTarget, targeting.AimSkillPower, false, true);
                default:
                    return default;
            }
        }

        private void ShowBlast(IReadOnlyList<Unit> victims, int damage)
        {
            foreach (Unit victim in victims)
            {
                Show(victim, DamageForecast.ForDamage(victim, damage, true, false));
            }
        }

        private void Show(Unit unit, DamageForecast forecast)
        {
            if (forecast.Max > 0 && unit != null && unit.TryGetComponent(out HealthBar bar))
            {
                bar.ShowForecast(forecast.Min, forecast.Max);
                shown.Add(bar);
            }
        }
    }
}
