using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.Audio
{
    /// <summary>Choix et mélange des sons (étape 54) : calculs seuls, sans lecture.</summary>
    public static class SoundRules
    {
        /// <summary>Distance (en mètres) entre la caméra et le son jusqu'à laquelle il garde tout son volume.</summary>
        public const float FullVolumeDistance = 16f;
        /// <summary>Distance à partir de laquelle le volume ne baisse plus.</summary>
        public const float FarDistance = 60f;
        public const float FarVolume = 0.4f;
        /// <summary>Volume d'un son qui se produit très loin du bord de l'écran.</summary>
        public const float OffScreenVolume = 0.25f;
        private const float MaximumPan = 0.7f;

        /// <summary>Son du tir d'une arme.</summary>
        public static SoundId GetShotSound(WeaponData weapon)
        {
            if (weapon == null)
            {
                return SoundId.RifleShot;
            }
            if (weapon.StunsTarget)
            {
                return SoundId.ZatShot;
            }
            if (weapon.SuperSoldierBonus > 0)
            {
                return SoundId.KullShot; // perturbateur (étape 47)
            }
            switch (weapon.Category)
            {
                case WeaponCategory.AssaultRifle:
                case WeaponCategory.SubmachineGun:
                case WeaponCategory.MachineGun: return SoundId.AssaultRifleShot;
                case WeaponCategory.Sidearm: return SoundId.SidearmShot;
                case WeaponCategory.StaffWeapon: return SoundId.StaffShot;
                default: return weapon.InfiniteAmmo ? SoundId.KullShot : SoundId.RifleShot; // arme de poignet des super-soldats
            }
        }

        /// <summary>Vrai pour une arme à énergie (lance, zat, arme de poignet) : pas de balle, pas de ricochet.</summary>
        public static bool IsEnergyWeapon(WeaponData weapon)
        {
            SoundId shot = GetShotSound(weapon);
            return shot == SoundId.StaffShot || shot == SoundId.ZatShot || shot == SoundId.KullShot;
        }

        /// <summary>Bruit de l'impact : bouclier, armure, chair, ou ricochet d'une balle perdue. None : rien à entendre.</summary>
        public static SoundId GetImpactSound(WeaponData weapon, ShotResult result)
        {
            if (!result.IsHit)
            {
                return IsEnergyWeapon(weapon) ? SoundId.EnergyHit : SoundId.BulletMiss;
            }
            if (result.ShieldAbsorbed > 0)
            {
                return SoundId.ShieldHit;
            }
            if (result.IsFullyAbsorbed)
            {
                return SoundId.ArmorHit;
            }
            return IsEnergyWeapon(weapon) ? SoundId.EnergyHit : SoundId.BulletHit;
        }

        /// <summary>
        /// Volume et position gauche-droite d'un son de la scène, d'après la place de son origine sur l'écran.
        /// viewport : 0 à 1 dans l'écran (Camera.WorldToViewportPoint), z = distance devant la caméra.
        /// </summary>
        public static void GetMix(Vector3 viewport, out float volume, out float pan)
        {
            bool behind = viewport.z < 0f;
            float side = behind ? 0f : viewport.x - 0.5f;
            pan = Mathf.Clamp(side * 1.4f, -MaximumPan, MaximumPan);
            float distance = Mathf.Lerp(1f, FarVolume, Mathf.InverseLerp(FullVolumeDistance, FarDistance, Mathf.Abs(viewport.z)));
            // Hors de l'écran : de plus en plus faible, jusqu'à une largeur d'écran du bord.
            float outside = behind ? 1f : Mathf.Max(Mathf.Abs(viewport.x - 0.5f), Mathf.Abs(viewport.y - 0.5f)) - 0.5f;
            volume = distance * Mathf.Lerp(1f, OffScreenVolume, Mathf.Clamp01(outside));
        }

        /// <summary>Volume choisi par le joueur pour cette famille de sons (0 à 1). Le volume général s'y ajoute (AudioListener).</summary>
        public static float GetChannelVolume(GameOptions options, SoundChannel channel)
        {
            switch (channel)
            {
                case SoundChannel.Interface: return options.interfaceVolume / 100f;
                case SoundChannel.Ambience: return options.ambienceVolume / 100f;
                default: return options.effectsVolume / 100f;
            }
        }

        /// <summary>Bruit de pas selon la carte : neige, sable, boue du marais, roche volcanique, ou terre.</summary>
        public static SoundId GetFootstep(MissionPlan plan)
        {
            if (plan == null)
            {
                return SoundId.FootstepEarth;
            }
            if (plan.liquid == LiquidKind.Lava)
            {
                return SoundId.FootstepStone;
            }
            if (plan.liquid == LiquidKind.Ponds)
            {
                return SoundId.FootstepMud;
            }
            switch (plan.environmentId)
            {
                case EnvironmentChoice.Base:
                case EnvironmentChoice.Ship: return SoundId.FootstepStone; // sols durs (étape 84)
                case EnvironmentChoice.Snow: return SoundId.FootstepSnow;
                case EnvironmentChoice.Desert: return plan.terrain == TerrainVariant.Canyon ? SoundId.FootstepStone : SoundId.FootstepSand;
                default: return SoundId.FootstepEarth;
            }
        }

        /// <summary>Ambiance de la carte : la lave, le marais et la nuit passent avant l'environnement.</summary>
        public static SoundId GetAmbience(MissionPlan plan)
        {
            if (plan == null)
            {
                return SoundId.AmbienceForest;
            }
            if (plan.liquid == LiquidKind.Lava)
            {
                return SoundId.AmbienceVolcano;
            }
            if (plan.environmentId == EnvironmentChoice.Base || plan.environmentId == EnvironmentChoice.Ship)
            {
                return SoundId.AmbienceBase; // ventilation et machines : pas d'oiseaux sous terre ni dans l'espace (étape 84)
            }
            if (plan.environmentId == EnvironmentChoice.Snow)
            {
                return SoundId.AmbienceColdWind;
            }
            if (plan.liquid == LiquidKind.Ponds)
            {
                return SoundId.AmbienceSwamp;
            }
            if (plan.timeOfDay == TimeOfDay.Night)
            {
                return SoundId.AmbienceNight;
            }
            return plan.environmentId == EnvironmentChoice.Desert || plan.liquid == LiquidKind.Sea ? SoundId.AmbienceWind : SoundId.AmbienceForest;
        }
    }
}
