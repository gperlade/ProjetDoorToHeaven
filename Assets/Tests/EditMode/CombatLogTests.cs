using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Journal du combat (étape 128) et interface aux autres formats d'écran (étape 127).</summary>
    public sealed class CombatLogTests
    {
        [SetUp]
        public void SetUp() => CombatLog.Clear();

        [TearDown]
        public void TearDown() => CombatLog.Clear();

        [Test]
        public void ATurnTitle_AppearsOnlyWhenSomethingHappens()
        {
            CombatLog.BeginTurn(1, true);
            CombatLog.BeginTurn(1, false);
            Assert.AreEqual(0, CombatLog.Lines.Count, "tour calme : rien à écrire");
            CombatLog.Add("Jaffa tire sur Moreau : 45 %");
            CombatLog.Add("Raté");
            CombatLog.Add(string.Empty);
            Assert.AreEqual(3, CombatLog.Lines.Count);
            StringAssert.Contains("TOUR 1 — ENNEMI", CombatLog.Lines[0]);
            CombatLog.BeginTurn(2, true);
            CombatLog.Add("Suite");
            StringAssert.Contains("TOUR 2 — NOTRE ÉQUIPE", CombatLog.Lines[3]);
            Assert.AreEqual(5, CombatLog.Format().Split('\n').Length);
        }

        [Test]
        public void OldLines_AreForgotten()
        {
            for (int i = 0; i < CombatLog.MaxLines + 25; i++)
            {
                CombatLog.Add("ligne " + i);
            }
            Assert.AreEqual(CombatLog.MaxLines, CombatLog.Lines.Count);
            Assert.AreEqual("ligne 25", CombatLog.Lines[0]);
        }

        [Test]
        public void Lines_NameEachSide_WithItsColor()
        {
            var soldier = new GameObject("Moreau").AddComponent<Unit>();
            soldier.SetDisplayName("Moreau");
            CombatLog.AddShot(soldier, soldier, "−4", 65);
            StringAssert.Contains("Moreau</color> (65 %) : −4", CombatLog.Lines[0]);
            CombatLog.AddShot(soldier, soldier, "Raté", -1);
            StringAssert.DoesNotContain("%", CombatLog.Lines[1]);
            CombatLog.AddEffect(null, "FEU −2");
            Assert.AreEqual("? : FEU −2", CombatLog.Lines[2]);
            Object.DestroyImmediate(soldier.gameObject);
        }

        [Test]
        public void TheWholeInterface_StaysOnScreen_WhateverItsFormat()
        {
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            var scaler = canvas.GetComponent<CanvasScaler>();
            CanvasFit.Fit(scaler);
            Assert.AreEqual(CanvasScaler.ScaleMode.ConstantPixelSize, scaler.uiScaleMode, "une interface à taille fixe n'est pas touchée");
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            CanvasFit.Fit(scaler);
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode);
            Assert.AreEqual(new Vector2(1920f, 1080f), scaler.referenceResolution);
            Object.DestroyImmediate(canvas);
        }
    }
}
