using System;
using System.Collections.Generic;
using DoorToHeaven.Audio;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Sons (étape 54) : choix du son, mélange selon l'écran, catalogue du projet.</summary>
    public sealed class SoundTests
    {
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            created.ForEach(UnityEngine.Object.DestroyImmediate);
            created.Clear();
        }

        private WeaponData CreateWeapon(WeaponCategory category, bool infinite = false, bool stuns = false)
        {
            var weapon = ScriptableObject.CreateInstance<WeaponData>();
            created.Add(weapon);
            weapon.SetCategory(category);
            weapon.ConfigureTraits(4, 10, infinite, 0, 0, 0f);
            weapon.SetStunsTarget(stuns);
            return weapon;
        }

        [Test]
        public void EachWeapon_HasItsOwnShot()
        {
            Assert.AreEqual(SoundId.RifleShot, SoundRules.GetShotSound(null));
            Assert.AreEqual(SoundId.RifleShot, SoundRules.GetShotSound(CreateWeapon(WeaponCategory.Rifle)));
            Assert.AreEqual(SoundId.AssaultRifleShot, SoundRules.GetShotSound(CreateWeapon(WeaponCategory.AssaultRifle)));
            Assert.AreEqual(SoundId.SidearmShot, SoundRules.GetShotSound(CreateWeapon(WeaponCategory.Sidearm)));
            Assert.AreEqual(SoundId.StaffShot, SoundRules.GetShotSound(CreateWeapon(WeaponCategory.StaffWeapon, true)));
            Assert.AreEqual(SoundId.ZatShot, SoundRules.GetShotSound(CreateWeapon(WeaponCategory.Sidearm, false, true)));
            Assert.AreEqual(SoundId.KullShot, SoundRules.GetShotSound(CreateWeapon(WeaponCategory.Rifle, true)));
        }

        [Test]
        public void Impact_DependsOnWhatStoppedTheShot()
        {
            WeaponData rifle = CreateWeapon(WeaponCategory.Rifle);
            WeaponData staff = CreateWeapon(WeaponCategory.StaffWeapon, true);
            Assert.AreEqual(SoundId.BulletMiss, SoundRules.GetImpactSound(rifle, new ShotResult(false, 0, 90)));
            Assert.AreEqual(SoundId.EnergyHit, SoundRules.GetImpactSound(staff, new ShotResult(false, 0, 90)));
            Assert.AreEqual(SoundId.BulletHit, SoundRules.GetImpactSound(rifle, new ShotResult(true, 3, 10)));
            Assert.AreEqual(SoundId.EnergyHit, SoundRules.GetImpactSound(staff, new ShotResult(true, 3, 10)));
            Assert.AreEqual(SoundId.ArmorHit, SoundRules.GetImpactSound(rifle, new ShotResult(true, 3, 10, false, 3)));
            Assert.AreEqual(SoundId.ShieldHit, SoundRules.GetImpactSound(rifle, new ShotResult(true, 3, 10, false, 0, 3)));
        }

        [Test]
        public void Mix_FollowsThePlaceOnTheScreen()
        {
            SoundRules.GetMix(new Vector3(0.5f, 0.5f, 10f), out float center, out float centerPan);
            Assert.AreEqual(1f, center, 0.001f);
            Assert.AreEqual(0f, centerPan, 0.001f);

            SoundRules.GetMix(new Vector3(0.1f, 0.5f, 10f), out float left, out float leftPan);
            Assert.AreEqual(1f, left, 0.001f); // encore dans l'écran
            Assert.Less(leftPan, -0.3f);

            SoundRules.GetMix(new Vector3(0.5f, 0.5f, 60f), out float far, out _);
            Assert.AreEqual(SoundRules.FarVolume, far, 0.001f);

            SoundRules.GetMix(new Vector3(4f, 0.5f, 10f), out float outside, out float outsidePan);
            Assert.AreEqual(SoundRules.OffScreenVolume, outside, 0.001f);
            Assert.LessOrEqual(outsidePan, 0.7f);

            SoundRules.GetMix(new Vector3(0.5f, 0.5f, -10f), out float behind, out float behindPan);
            Assert.AreEqual(SoundRules.OffScreenVolume, behind, 0.001f);
            Assert.AreEqual(0f, behindPan, 0.001f);
        }

        [TestCase("Forêt tempérée.", TimeOfDay.Day, SoundId.AmbienceForest, SoundId.FootstepEarth)]
        [TestCase("Forêt tempérée.", TimeOfDay.Night, SoundId.AmbienceNight, SoundId.FootstepEarth)]
        [TestCase("Marais brumeux.", TimeOfDay.Night, SoundId.AmbienceSwamp, SoundId.FootstepMud)]
        [TestCase("Désert de sable rouge.", TimeOfDay.Day, SoundId.AmbienceWind, SoundId.FootstepSand)]
        [TestCase("Toundra glacée.", TimeOfDay.Night, SoundId.AmbienceColdWind, SoundId.FootstepSnow)]
        [TestCase("Plateau volcanique.", TimeOfDay.Day, SoundId.AmbienceVolcano, SoundId.FootstepStone)]
        public void Map_ChoosesTheAmbienceAndTheFootsteps(string description, TimeOfDay time, SoundId ambience, SoundId footstep)
        {
            MissionPlan plan = MissionPlanner.CreatePlanFromDescription(description, false, 12);
            plan.timeOfDay = time;
            Assert.AreEqual(ambience, SoundRules.GetAmbience(plan));
            Assert.AreEqual(footstep, SoundRules.GetFootstep(plan));
        }

        [Test]
        public void ChannelVolumes_ComeFromTheOptions()
        {
            var options = new GameOptions { effectsVolume = 50, interfaceVolume = 20, ambienceVolume = 0 };
            Assert.AreEqual(0.5f, SoundRules.GetChannelVolume(options, SoundChannel.Effects), 0.001f);
            Assert.AreEqual(0.2f, SoundRules.GetChannelVolume(options, SoundChannel.Interface), 0.001f);
            Assert.AreEqual(0f, SoundRules.GetChannelVolume(options, SoundChannel.Ambience), 0.001f);
        }

        [Test]
        public void Catalog_KeepsTheEntriesAlreadyThere()
        {
            var catalog = ScriptableObject.CreateInstance<SoundCatalog>();
            created.Add(catalog);
            Assert.IsTrue(catalog.AddIfMissing(new SoundEntry(SoundId.Alert, SoundChannel.Interface, null, 0.4f)));
            Assert.IsFalse(catalog.AddIfMissing(new SoundEntry(SoundId.Alert, SoundChannel.Interface, null, 0.9f)));
            Assert.AreEqual(0.4f, catalog.Find(SoundId.Alert).Volume, 0.001f);
            Assert.IsFalse(catalog.Find(SoundId.Alert).HasClip);
            Assert.IsNull(catalog.Find(SoundId.Explosion));
        }

        [Test]
        public void ProjectCatalog_HasAFileForEverySound()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>("Assets/Audio/Resources/SoundCatalog.asset");
            Assert.IsNotNull(catalog);
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (id != SoundId.None)
                {
                    Assert.IsNotNull(catalog.Find(id), id.ToString());
                    Assert.IsTrue(catalog.Find(id).HasClip, id.ToString());
                    Assert.Greater(catalog.Find(id).Volume, 0f, id.ToString());
                }
            }
        }
    }
}
