using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Fenêtre des sauvegardes (étape 172) : sauvegarder, écraser, supprimer et charger avec les vrais boutons, et aucun texte sous un bouton.
    /// Le dossier est celui des tests, vidé à la fin : jamais celui du joueur.
    /// </summary>
    public sealed class SaveWindowPlayModeTests : MissionPlayModeTestBase
    {
        private static void Press(string button) => GameObject.Find(button).GetComponent<Button>().onClick.Invoke();

        private static Text Label(string name) => Object.FindObjectsByType<Text>(FindObjectsInactive.Include).First(text => text.name == name
            && text.GetComponentInParent<Canvas>(true) != null && text.transform.parent.name == "DetailsColumn");

        [UnityTest]
        public IEnumerator SavingOverwritingDeletingAndLoading_WorkFromTheWindow()
        {
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)>
                { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Jaffa"), ("Charlie", "Class_Scientifique") });
            Assert.IsTrue(CampaignSession.StartNewCampaign(state, false, saves, 3));
            yield return LoadBase();
            var window = Object.FindAnyObjectByType<SaveLoadPanel>();
            var defects = new List<string>();

            Assert.IsTrue(window.OpenSave());
            yield return null;
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("SAUVEGARDER", defects);
            Assert.IsFalse(GameObject.Find("DetailsColumn").transform.Find("PrimaryButton").GetComponent<Button>().interactable, "rien n'est choisi : rien à écraser");
            GameObject.Find("NameField").GetComponent<InputField>().text = "Avant la grande porte";
            Press("NewSaveButton");
            yield return null;
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("SAUVEGARDE FAITE", defects);
            StringAssert.Contains("Avant la grande porte", Label("DetailsLabel").text);

            // Écraser la même : une question d'abord, et toujours une seule sauvegarde manuelle.
            CampaignSession.Current.budget = 123000;
            GameObject.Find("DetailsColumn").transform.Find("PrimaryButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("ÉCRASER ?", defects);
            Confirm();
            var headers = new List<SaveHeader>();
            saves.ListSaves(headers);
            SaveHeader manual = headers.Single(header => header.kind == SaveKind.Manual);
            Assert.AreEqual(123000, manual.budget);
            window.Close();

            // Charger : la partie revient avec son budget, malgré les dépenses faites entre-temps.
            CampaignSession.Current.budget = 5;
            CampaignSession.MarkDirty();
            window.OpenLoad();
            yield return null;
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("CHARGER", defects);
            GameObject.Find("DetailsColumn").transform.Find("PrimaryButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("CHARGER ?", defects);
            Confirm();
            yield return null;
            yield return null;
            Assert.AreEqual(123000, CampaignSession.Current.budget);

            // Supprimer.
            window = Object.FindAnyObjectByType<SaveLoadPanel>();
            window.OpenLoad();
            yield return null;
            StringAssert.Contains("Avant la grande porte", Label("DetailsLabel").text, "la plus récente est choisie d'office");
            GameObject.Find("DetailsColumn").transform.Find("DeleteButton").GetComponent<Button>().onClick.Invoke();
            Confirm();
            headers.Clear();
            saves.ListSaves(headers);
            Assert.IsFalse(headers.Exists(header => header.kind == SaveKind.Manual));
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }

        /// <summary>En mission, la même fenêtre passe de CHARGER à SAUVEGARDER : le nom et les détails ne se recouvrent pas.</summary>
        [UnityTest]
        public IEnumerator InMission_SwitchingFromLoadToSave_KeepsTheTextsApart()
        {
            BeginCampaign(MissionType.Recovery, 4244).campaignId = 1; // une partie d'essai (numéro 0) ne se sauvegarde pas
            yield return StartMission(MissionType.Recovery, 4244);
            var window = Object.FindAnyObjectByType<SaveLoadPanel>();
            var defects = new List<string>();
            window.OpenLoad();
            yield return null;
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("CHARGER", defects);
            window.Close();
            yield return WaitUntil(() => CampaignSession.CanSaveNow, "sauvegarde refusée au début de la mission");
            Assert.IsTrue(window.OpenSave());
            yield return null;
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("SAUVEGARDER", defects);
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }

        /// <summary>Le bouton OUI de la question posée.</summary>
        private static void Confirm()
        {
            Button yes = Object.FindObjectsByType<Button>().First(button => button.name.StartsWith("ConfirmYes"));
            yes.onClick.Invoke();
        }
    }
}
