using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Submarine.UI.Editor
{
    /// <summary>Genera la build del juego sin tocar los ajustes del proyecto.</summary>
    static class MainMenuBuild
    {
        const string BuildPath = "../Builds/F01/sala/Windows-x64/Submarine.exe";

        [MenuItem("Submarine/Menú principal/Generar la build de Windows")]
        static void Build()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });

            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Build terminada: {Path.GetFullPath(BuildPath)}");
                EditorUtility.RevealInFinder(BuildPath);
            }
            else
            {
                Debug.LogError($"La build ha fallado: {report.summary.result}");
            }
        }
    }
}
