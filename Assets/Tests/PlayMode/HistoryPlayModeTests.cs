using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Surnoms et historique (étape 61) dans la vraie base et la vraie mission.</summary>
    public sealed class HistoryPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Nickname_IsTypedAtTheBase_ThenUsedInTheMission()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 41);
            state.missionInProgress = false;
            state.missionLog.Add(new MissionLogEntry { day = 2, destination = "G3X-219", victory = true, turns = 6, kills = 4, soldierIds = { 1, 2 } });
            yield return LoadBase();
            Click("PersonnelButton");
            var row = GameObject.Find("SoldiersScroll").GetComponentInChildren<PersonnelRow>();
            row.PrimaryButton.onClick.Invoke();
            var input = GameObject.Find("NameInput").GetComponent<InputField>();
            Assert.AreEqual("Essai Un", input.text);
            input.text = "Essai \"Faucon\" Un";
            Click("PersonnelDialogConfirm");
            Assert.AreEqual("Faucon", state.soldiers[0].nickname);
            StringAssert.Contains("Essai « Faucon » Un", GameObject.Find("SoldiersScroll").GetComponentInChildren<PersonnelRow>().Label.text);

            Click("HistoryTab");
            StringAssert.Contains("Jour ", GameObject.Find("HistoryHeader").GetComponent<Text>().text);
            string all = string.Join("\n", System.Array.ConvertAll(GameObject.Find("HistoryScroll").GetComponentsInChildren<Text>(), text => text.text));
            StringAssert.Contains("Personne n'est tombé au combat.", all);
            StringAssert.Contains("3 janvier 2027</b> — G3X-219", all);
            StringAssert.Contains("« Faucon »", all);

            state.missionInProgress = true;
            yield return StartMission(MissionType.Elimination, 41);
            Unit soldier = SquadUnits()[0];
            Assert.AreEqual("Faucon", soldier.DisplayName);
            selection.Select(soldier);
            StringAssert.Contains("FAUCON", GameObject.Find("UnitNameLabel").GetComponent<Text>().text);
        }

        private static void Click(string name)
        {
            GameObject target = GameObject.Find(name);
            Assert.IsNotNull(target, name);
            target.GetComponent<Button>().onClick.Invoke();
        }
    }
}
