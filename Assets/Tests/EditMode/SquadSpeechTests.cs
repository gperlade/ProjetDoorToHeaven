using System.Collections.Generic;
using System.IO;
using System.Linq;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Répliques des soldats (étape 135) : la file de parole et le catalogue des phrases.</summary>
    public sealed class SquadSpeechTests
    {
        [Test]
        public void OneLineAtATime_WithASilence()
        {
            var queue = new SquadSpeechQueue();
            Assert.IsTrue(queue.Request(null, "a", SpeechPriority.Ambience, 1f));
            Assert.IsTrue(queue.Tick(1f, false));
            Assert.AreEqual("a", queue.Current.Text);
            Assert.IsFalse(queue.Request(null, "b", SpeechPriority.Ambience, 2f), "la couleur locale ne coupe personne");
            Assert.IsTrue(queue.Request(null, "c", SpeechPriority.Info, 3f), "une information attend son tour");
            Assert.IsFalse(queue.Tick(3f, false));
            float end = 1f + SquadSpeechQueue.Duration;
            Assert.IsTrue(queue.Tick(end, false));
            Assert.IsNull(queue.Current, "un silence d'abord");
            Assert.IsTrue(queue.Tick(end + SquadSpeechQueue.Silence, false));
            Assert.AreEqual("c", queue.Current.Text);
        }

        [Test]
        public void UrgentLine_InterruptsTheOthers()
        {
            var queue = new SquadSpeechQueue();
            queue.Request(null, "a", SpeechPriority.Info, 1f);
            queue.Tick(1f, false);
            Assert.IsTrue(queue.Request(null, "à terre", SpeechPriority.Urgent, 1.5f));
            Assert.IsFalse(queue.Request(null, "b", SpeechPriority.Info, 1.5f), "ne remplace pas une urgence en attente");
            Assert.IsTrue(queue.Tick(1.5f, false));
            Assert.AreEqual("à terre", queue.Current.Text);
        }

        [Test]
        public void HeldLine_WaitsThenIsForgotten()
        {
            var queue = new SquadSpeechQueue();
            queue.Request(null, "a", SpeechPriority.Info, 1f);
            Assert.IsFalse(queue.Tick(2f, true), "caméra d'action");
            Assert.IsTrue(queue.Tick(2.5f, false));
            Assert.AreEqual("a", queue.Current.Text);

            queue.Clear();
            queue.Request(null, "b", SpeechPriority.Urgent, 10f);
            Assert.IsFalse(queue.Tick(10.1f + SquadSpeechQueue.MaxWait, true));
            Assert.IsFalse(queue.Tick(10.2f + SquadSpeechQueue.MaxWait, false), "trop tard pour le dire");
            Assert.IsNull(queue.Current);
        }

        [Test]
        public void Lines_FitTheBubble_AndNameSomeoneOnlyWhenThereIsSomeone()
        {
            var withName = new HashSet<string> { "down", "dead", "nishta" };
            var seen = new HashSet<string>();
            foreach (KeyValuePair<string, string[]> entry in SquadLines.All)
            {
                string key = entry.Key.Split('#')[0];
                Assert.IsTrue(SquadLines.Has(key), entry.Key + " : pas de phrase commune");
                Assert.IsNotEmpty(entry.Value, entry.Key);
                foreach (string line in entry.Value)
                {
                    Assert.LessOrEqual(string.Format(line, "Vandenbroucke").Length, SquadLines.MaxLength, line);
                    Assert.IsTrue(seen.Add(line), "en double : " + line);
                    if (line.Contains("{0}"))
                    {
                        Assert.IsTrue(withName.Contains(key), line);
                    }
                }
            }
        }

        [Test]
        public void EveryPlace_AndEveryNamedEnemy_Exists()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MapEnvironmentData", new[] { "Assets/Data" }))
            {
                string name = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsTrue(SquadLines.Has("arrival." + name.Replace("Environment_", string.Empty)), name);
            }
            List<string> types = AssetDatabase.FindAssets("t:EnemyTypeData", new[] { "Assets/Data" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<EnemyTypeData>(AssetDatabase.GUIDToAssetPath(guid)).Key).ToList();
            foreach (string key in SquadLines.All.Select(entry => entry.Key.Split('#')[0]).Where(key => key.StartsWith("contact.") && key != "contact.hidden"))
            {
                CollectionAssert.Contains(types, key.Substring("contact.".Length));
            }
        }

        [Test]
        public void EachVoice_HasItsOwnWords_OrTheCommonOnes()
        {
            CollectionAssert.AreNotEqual(SquadLines.Get("kill", SquadVoice.Military), SquadLines.Get("kill", SquadVoice.Jaffa));
            CollectionAssert.AreEqual(SquadLines.Get("glider", SquadVoice.Military), SquadLines.Get("glider", SquadVoice.Jaffa));
            Assert.IsNull(SquadLines.Get("rien", SquadVoice.Military));
        }
    }
}
