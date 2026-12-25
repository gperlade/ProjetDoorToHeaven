using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Audio;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur des sons (étape 54) : crée le catalogue des sons s'il n'existe pas, y ajoute les sons manquants et règle
    /// l'import des ambiances. Un son déjà présent dans le catalogue n'est jamais modifié : les réglages faits à la main sont gardés.
    /// </summary>
    internal static class SoundAssetsBuilder
    {
        private const string LogPrefix = "[SoundAssetsBuilder] ";
        private const string ClipsFolder = "Assets/Audio/Clips";
        private const string AmbiencesFolder = "Assets/Audio/Ambiences";
        private const string ResourcesFolder = "Assets/Audio/Resources";

        internal static SoundCatalog EnsureSounds()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            {
                AssetDatabase.CreateFolder("Assets/Audio", "Resources");
            }
            string path = $"{ResourcesFolder}/{SoundCatalog.ResourceName}.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>(path);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<SoundCatalog>();
                AssetDatabase.CreateAsset(catalog, path);
            }

            int added = CreateDefaultEntries().Count(catalog.AddIfMissing);
            if (added > 0)
            {
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
                Debug.Log(LogPrefix + $"{added} son(s) ajouté(s) au catalogue.");
            }
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AmbiencesFolder }))
            {
                EnsureCompressedInMemory(AssetDatabase.GUIDToAssetPath(guid));
            }
            return catalog;
        }

        /// <summary>
        /// Volumes : les fichiers ont tous la même crête, mais pas la même force (un tir est très bref, un bouclier dure). Ils ont été
        /// calculés d'après la force mesurée de chaque fichier, pour que les tirs et les explosions dominent.
        /// </summary>
        private static IEnumerable<SoundEntry> CreateDefaultEntries()
        {
            const SoundChannel effects = SoundChannel.Effects;
            const SoundChannel ui = SoundChannel.Interface;

            yield return new SoundEntry(SoundId.UiClick, ui, Clips("UiClick"), 0.35f, 1f, 0.03f);
            yield return new SoundEntry(SoundId.UiRefused, ui, Clips("UiRefused"), 0.3f, 1f, 0f);
            yield return new SoundEntry(SoundId.News, ui, Clips("News"), 0.14f, 1f, 0f);
            yield return new SoundEntry(SoundId.ProjectDone, ui, Clips("ProjectDone"), 0.16f, 1f, 0f, interval: 0.4f);

            yield return new SoundEntry(SoundId.GateTurn, effects, Clips("GateTurn"), 0.25f, 0.8f, 0.04f);
            yield return new SoundEntry(SoundId.ChevronLock, effects, Clips("ChevronLock_Slam", "ChevronLock_Bass"), 0.55f, 0.85f, 0f, allTogether: true);
            yield return new SoundEntry(SoundId.Vortex, effects, Clips("Vortex_Bass", "Vortex_Rush", "Vortex_Splash"), 0.6f, 0.9f, 0f, allTogether: true);
            yield return new SoundEntry(SoundId.GateOpen, effects, Clips("Vortex_Bass", "Vortex_Rush", "Vortex_Splash"), 0.45f, 0.9f, 0f, allTogether: true);

            yield return new SoundEntry(SoundId.RifleShot, effects, Clips("RifleShot_1", "RifleShot_2"), 0.85f);
            yield return new SoundEntry(SoundId.AssaultRifleShot, effects, Clips("AssaultRifleShot_1", "AssaultRifleShot_2"), 0.75f);
            yield return new SoundEntry(SoundId.SidearmShot, effects, Clips("SidearmShot_1", "SidearmShot_2"), 0.75f);
            yield return new SoundEntry(SoundId.StaffShot, effects, Clips("StaffShot_1", "StaffShot_2"), 0.38f, 0.75f);
            yield return new SoundEntry(SoundId.ZatShot, effects, Clips("ZatShot"), 0.35f, 0.8f, 0.03f, 2, 0.12f);
            yield return new SoundEntry(SoundId.KullShot, effects, Clips("KullShot"), 0.32f, 1.1f, 0.04f, 3, 0.11f);

            yield return new SoundEntry(SoundId.BulletHit, effects, Clips("BulletHit_1", "BulletHit_2"), 0.45f, 0.9f, 0.1f);
            yield return new SoundEntry(SoundId.BulletMiss, effects, Clips("BulletMiss_1", "BulletMiss_2"), 0.4f, 1.2f, 0.15f);
            yield return new SoundEntry(SoundId.EnergyHit, effects, Clips("EnergyHit"), 0.25f, 1.1f, 0.1f);
            yield return new SoundEntry(SoundId.ShieldHit, effects, Clips("ShieldHit_1", "ShieldHit_2"), 0.17f, 1.2f);
            yield return new SoundEntry(SoundId.ArmorHit, effects, Clips("ArmorHit_1", "ArmorHit_2"), 0.55f, 0.9f, 0.1f);

            yield return new SoundEntry(SoundId.GrenadeThrow, effects, Clips("GrenadeThrow"), 0.4f, 1.2f);
            yield return new SoundEntry(SoundId.Explosion, effects, Clips("Explosion_1", "Explosion_2"), 0.65f, 0.9f, 0.08f, allTogether: true);
            yield return new SoundEntry(SoundId.StunExplosion, effects, Clips("StunExplosion_1", "StunExplosion_2"), 0.25f, 1.3f, 0.04f, allTogether: true);
            yield return new SoundEntry(SoundId.CoverDestroyed, effects, Clips("CoverDestroyed_1", "CoverDestroyed_2"), 0.55f, 0.8f, 0.1f);
            yield return new SoundEntry(SoundId.DoorOpen, effects, Clips("DoorOpen_1", "DoorOpen_2"), 0.35f);
            yield return new SoundEntry(SoundId.TransportRings, effects, Clips("TransportRings_1", "TransportRings_2"), 0.3f, 0.8f, 0f, allTogether: true);

            yield return new SoundEntry(SoundId.MeleeHit, effects, Clips("MeleeHit_1", "MeleeHit_2"), 0.5f, 0.9f, 0.1f);
            yield return new SoundEntry(SoundId.Reload, effects, Clips("Reload_1", "Reload_2"), 0.5f);
            yield return new SoundEntry(SoundId.Overwatch, effects, Clips("Overwatch"), 0.7f, 0.9f);
            yield return new SoundEntry(SoundId.Hunker, effects, Clips("Hunker"), 0.6f, 0.9f);
            yield return new SoundEntry(SoundId.Heal, effects, Clips("Heal"), 0.16f);
            yield return new SoundEntry(SoundId.Skill, effects, Clips("Skill"), 0.16f);
            yield return new SoundEntry(SoundId.Interact, effects, Clips("Interact"), 0.5f);
            yield return new SoundEntry(SoundId.BodyFall, effects, Clips("BodyFall_1", "BodyFall_2"), 0.35f, 0.8f, 0.1f);

            yield return new SoundEntry(SoundId.FootstepEarth, effects, Clips("FootstepEarth_1", "FootstepEarth_2", "FootstepEarth_3", "FootstepEarth_4"), 0.25f, 0.9f, 0.1f);
            yield return new SoundEntry(SoundId.FootstepSand, effects, Clips("FootstepSand_1", "FootstepSand_2"), 0.22f, 0.8f, 0.1f);
            yield return new SoundEntry(SoundId.FootstepSnow, effects, Clips("FootstepSnow_1", "FootstepSnow_2"), 0.3f, 0.8f, 0.1f);
            yield return new SoundEntry(SoundId.FootstepStone, effects, Clips("FootstepStone_1", "FootstepStone_2"), 0.22f, 1f, 0.1f);
            yield return new SoundEntry(SoundId.FootstepMud, effects, Clips("FootstepMud"), 0.3f, 0.9f, 0.15f);

            yield return new SoundEntry(SoundId.PlayerTurn, ui, Clips("PlayerTurn"), 0.16f, 1f, 0f);
            yield return new SoundEntry(SoundId.EnemyTurn, ui, Clips("EnemyTurn"), 0.25f, 0.6f, 0f);
            yield return new SoundEntry(SoundId.Alert, ui, Clips("Alert"), 0.4f, 0.8f, 0f, interval: 0.5f);
            yield return new SoundEntry(SoundId.Reinforcements, ui, Clips("Reinforcements"), 0.25f, 0.7f, 0f);
            yield return new SoundEntry(SoundId.Victory, ui, Clips("Victory"), 0.22f, 0.8f, 0f);
            yield return new SoundEntry(SoundId.Defeat, ui, Clips("Defeat"), 0.4f, 0.7f, 0f);

            yield return Ambience(SoundId.AmbienceMenu, "AmbienceMenu", 0.6f);
            yield return Ambience(SoundId.AmbienceBase, "AmbienceBase", 0.06f, 0.7f);
            yield return Ambience(SoundId.AmbienceForest, "AmbienceForest", 0.35f);
            yield return Ambience(SoundId.AmbienceWind, "AmbienceWind", 0.18f, 0.9f);
            yield return Ambience(SoundId.AmbienceColdWind, "AmbienceColdWind", 0.18f, 1.1f);
            yield return Ambience(SoundId.AmbienceNight, "AmbienceNight", 0.2f);
            yield return Ambience(SoundId.AmbienceSwamp, "AmbienceSwamp", 0.4f);
            yield return Ambience(SoundId.AmbienceVolcano, "AmbienceVolcano", 0.1f, 0.6f);
        }

        private static SoundEntry Ambience(SoundId id, string clip, float volume, float pitch = 1f)
        {
            return new SoundEntry(id, SoundChannel.Ambience, Clips(clip), volume, pitch, 0f);
        }

        private static AudioClip[] Clips(params string[] names)
        {
            return names.Select(LoadClip).Where(clip => clip != null).ToArray();
        }

        private static AudioClip LoadClip(string clipName)
        {
            foreach (string folder in new[] { ClipsFolder, AmbiencesFolder })
            {
                foreach (string extension in new[] { ".wav", ".ogg" })
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{folder}/{clipName}{extension}");
                    if (clip != null)
                    {
                        return clip;
                    }
                }
            }
            Debug.LogWarning(LogPrefix + $"Fichier audio « {clipName} » introuvable : ce son restera muet.");
            return null;
        }

        /// <summary>Les ambiances sont longues : gardées compressées en mémoire, au lieu d'être décompressées d'un bloc au chargement.</summary>
        private static void EnsureCompressedInMemory(string path)
        {
            if (AssetImporter.GetAtPath(path) is AudioImporter importer
                && importer.defaultSampleSettings.loadType == AudioClipLoadType.DecompressOnLoad)
            {
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
    }
}
