using System.Collections;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Pose d'une salle dans la vraie scène de la base (étape 141) : les bons emplacements sont marqués, puis les marques disparaissent.</summary>
    public sealed class RoomNeighborsPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator PlacingALaboratory_MarksTheSlots_NextToTheComputer()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            BaseRoomRecord computer = state.facility.rooms.First(room => room.type == RoomType.Supercomputer);
            state.facility.excavated.Add(new BaseSlotRecord(computer.floor, computer.x + 1, computer.z));
            state.facility.excavated.Add(new BaseSlotRecord(computer.floor, 0, 1)); // loin de tout
            var construction = Object.FindAnyObjectByType<BaseConstructionController>();
            Object.FindAnyObjectByType<BaseFloorController>().SetFloor(computer.floor);
            CampaignSettings settings = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            construction.BeginRoomPlacement(settings.FindRoom(RoomType.Laboratory));
            yield return WaitUntil(() => construction.BonusSlots.Count > 0, "un emplacement marqué");
            Assert.AreEqual(1, construction.BonusSlots.Count);
            Assert.AreEqual(new Vector2Int(computer.x + 1, computer.z), construction.BonusSlots[0]);
            construction.CancelPlacement();
            Assert.AreEqual(0, construction.BonusSlots.Count);
        }
    }
}
