using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Audio;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Sons (étape 54) : la base et la mission demandent bien leurs sons, et un seul micro reste actif.</summary>
    public sealed class SoundPlayModeTests : MissionPlayModeTestBase
    {
        private readonly List<SoundId> played = new List<SoundId>();

        [SetUp]
        public void ListenToSounds()
        {
            played.Clear();
            SoundPlayer.Played += played.Add;
        }

        [TearDown]
        public void StopListening()
        {
            SoundPlayer.Played -= played.Add;
        }

        [UnityTest]
        public IEnumerator Base_ThenMission_PlayTheirSounds()
        {
            CampaignSession.End();
            yield return LoadBase();
            Assert.AreEqual(SoundId.AmbienceBase, SoundPlayer.CurrentAmbience);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Count(listener => listener.isActiveAndEnabled));

            BeginCampaign(MissionType.Elimination, 41);
            yield return StartMission(MissionType.Elimination, 41);
            Assert.AreEqual(SoundRules.GetAmbience(builder.Plan), SoundPlayer.CurrentAmbience);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Count(listener => listener.isActiveAndEnabled));
            CollectionAssert.Contains(played, SoundId.PlayerTurn);

            // Un tir : le coup de feu de l'arme, puis l'impact.
            Unit shooter = SquadUnits()[0];
            Unit target = Object.FindAnyObjectByType<EnemyAwareness>().Enemies.First(enemy => enemy.IsPlacedOnGrid);
            played.Clear();
            var prediction = new ShotPrediction();
            prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), target);
            Assert.IsTrue(Object.FindAnyObjectByType<ShotController>().Fire(prediction));
            CollectionAssert.Contains(played, SoundRules.GetShotSound(shooter.GetComponent<Combatant>().Weapon));
            // Un seul impact, quel que soit le tirage (touché, raté, armure…) ; s'il élimine l'ennemi, on entend aussi sa chute.
            Assert.AreEqual(1, played.Count(id => id >= SoundId.BulletHit && id <= SoundId.ArmorHit), string.Join(", ", played));

            shooter.GetComponent<UnitAmmo>().Reload();
            CollectionAssert.Contains(played, SoundId.Reload);
        }
    }
}
