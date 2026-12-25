using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Core;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Tests
{
    /// <summary>Conseils (étape 60) : textes, touches affichées et mémoire des conseils lus.</summary>
    public sealed class TipTests
    {
        [Test]
        public void EveryTip_HasItsOwnIdAndTexts_WithTheRealKeys()
        {
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            Assert.IsNotNull(actions);
            Assert.AreEqual(TipCatalog.All.Count, TipCatalog.All.Select(tip => tip.Id).Distinct().Count());
            foreach (TipData tip in TipCatalog.All)
            {
                StringAssert.StartsWith(tip.Place == TipPlace.Mission ? "mission." : "base.", tip.Id);
                Assert.IsNotEmpty(tip.Title);
                string body = TipCatalog.FormatBody(tip, actions);
                StringAssert.DoesNotContain("{", body, tip.Id);
                StringAssert.DoesNotContain("<b>?</b>", body, tip.Id + " : action inconnue");
                // La carte de la mission a 7 lignes d'environ 40 caractères, celle de la base 12 lignes d'environ 60.
                Assert.LessOrEqual(body.Replace("<b>", string.Empty).Replace("</b>", string.Empty).Length, tip.Place == TipPlace.Mission ? 270 : 420, tip.Id);
            }
            StringAssert.Contains("<b>4</b>", TipCatalog.FormatBody(TipCatalog.Find("mission.reload"), actions));
            Assert.IsNull(TipCatalog.Find("inconnu"));
        }

        [Test]
        public void SeenTips_AreSaved_AndKeptByTheDefaultValues()
        {
            var options = new GameOptions();
            Assert.IsTrue(options.showTips);
            options.MarkTipSeen("mission.move");
            options.MarkTipSeen("mission.move");
            options.MarkTipSeen("conseil.retiré");
            Assert.AreEqual(2, options.seenTips.Count);
            Assert.AreEqual(1, TipCatalog.CountSeen(options));

            var loaded = JsonUtility.FromJson<GameOptions>(JsonUtility.ToJson(options));
            Assert.IsTrue(loaded.IsTipSeen("mission.move"));
            Assert.IsFalse(loaded.IsTipSeen("mission.cover"));

            GameOptions copy = options.Clone();
            copy.MarkTipSeen("mission.cover");
            Assert.IsFalse(options.IsTipSeen("mission.cover"));

            options.seenTips = null; // fichier modifié à la main
            options.Sanitize();
            Assert.IsFalse(options.IsTipSeen("mission.move"));
        }

        [Test]
        public void HelpPage_TellsHowManyTipsWereRead()
        {
            var options = new GameOptions { seenTips = new List<string> { "mission.move", "base.welcome" } };
            Assert.AreEqual($"Conseils déjà lus en jeu : 2 sur {TipCatalog.All.Count}", HelpPage.FormatSeen(options));
            options.showTips = false;
            StringAssert.Contains("coupés", HelpPage.FormatSeen(options));
        }
    }
}
