using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Menu Door to Heaven > Construire le jeu (.exe) (étape 53) : fabrique le jeu pour Windows dans le dossier Builds du projet
    /// (ignoré par Git), avec les scènes de la liste du projet. La première fois est longue (préparation des shaders).
    /// </summary>
    public static class GameBuildMenu
    {
        private const string LogPrefix = "[GameBuildMenu] ";
        private const string DefaultPath = "Builds/DoorToHeaven/DoorToHeaven.exe";

        [MenuItem("Door to Heaven/Construire le jeu (.exe)")]
        private static void BuildFromMenu()
        {
            BuildReport report = Build(DefaultPath);
            bool succeeded = report != null && report.summary.result == BuildResult.Succeeded;
            if (succeeded)
            {
                EditorUtility.RevealInFinder(DefaultPath);
            }
            EditorUtility.DisplayDialog("Construction du jeu",
                succeeded ? "Le jeu est prêt : " + Path.GetFullPath(DefaultPath) + "\n\nPour le donner à quelqu'un, copiez tout le dossier."
                    : "La construction a échoué : lisez les messages rouges de la Console.", "OK");
        }

        /// <summary>Construit le jeu dans ce fichier .exe. Nul si le projet n'a aucune scène à construire.</summary>
        public static BuildReport Build(string exePath)
        {
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError(LogPrefix + "Aucune scène dans File > Build Profiles.");
                return null;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));
            BuildReport report = BuildPipeline.BuildPlayer(scenes, exePath, BuildTarget.StandaloneWindows64, BuildOptions.None);
            BuildSummary summary = report.summary;
            Debug.Log(LogPrefix + $"{summary.result} : {summary.totalSize / 1048576} Mo, {summary.totalErrors} erreur(s), {summary.totalWarnings} avertissement(s), "
                + $"{summary.totalTime.TotalMinutes:0.0} min.");
            return report;
        }
    }
}
