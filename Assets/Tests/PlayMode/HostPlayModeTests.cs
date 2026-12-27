using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Hôte de la Tok'ra en mission (étape 162) : plus résistant, et il sent les symbiotes cachés.</summary>
    public sealed class HostPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheHost_IsTougher_Regenerates_AndResistsNishta()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4242);
            state.soldiers[0].symbiote = "Oshek";
            yield return StartMission(MissionType.Elimination, 4242);
            var bridge = Object.FindAnyObjectByType<CampaignMissionBridge>();
            Unit host = bridge.FindUnit(1);
            Assert.IsTrue(NishtaRules.CanAffect(bridge.FindUnit(2)));
            Assert.IsNotNull(host);
            Assert.AreEqual(1, UnitPerks.Get(host, PerkType.SymbioteSense));
            Assert.AreEqual(host.GetComponent<UnitClass>().Data.MaxHealth + CampaignHosts.Health, host.GetComponent<Health>().Max);
            Assert.IsFalse(NishtaRules.CanAffect(host));
            host.GetComponent<Health>().TakeDamage(2, null);
            int wounded = host.GetComponent<Health>().Current;
            Assert.AreEqual(1, PassiveEffectsController.ApplyRegeneration(host));
            Assert.AreEqual(wounded + 1, host.GetComponent<Health>().Current);
        }
    }
}
