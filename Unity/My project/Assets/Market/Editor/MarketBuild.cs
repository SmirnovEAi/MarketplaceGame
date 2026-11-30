using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MarketGame.Editor
{
    public sealed class MarketBuild
    {
        [MenuItem("Магазин/Собрать приложение macOS")]
        public static void BuildMac()
        {
            new MarketBuild().Build(BuildTarget.StandaloneOSX, "Builds/macOS/Market.app");
        }

        [MenuItem("Магазин/Собрать приложение Windows x86_64")]
        public static void BuildWindows()
        {
            new MarketBuild().Build(BuildTarget.StandaloneWindows64, "Builds/Windows/MarketplaceGame.exe");
        }

        public static void BuildWindowsBatch()
        {
            new MarketBuild().Build(BuildTarget.StandaloneWindows64, "Builds/Windows/MarketplaceGame.exe");
        }

        public static void BuildAllBatch()
        {
            var builder = new MarketBuild();
            builder.Build(BuildTarget.StandaloneWindows64, "Builds/Windows/MarketplaceGame.exe");
            builder.Build(BuildTarget.StandaloneOSX, "Builds/macOS/Market.app");
        }

        private void Build(BuildTarget target, string relativePath)
        {
            string path=Path.GetFullPath(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string[] scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            var report=BuildPipeline.BuildPlayer(scenes,path,target,BuildOptions.None);
            if(report.summary.result!=BuildResult.Succeeded) throw new InvalidOperationException("Сборка завершилась с ошибкой.");
            if(target==BuildTarget.StandaloneOSX && Directory.GetFiles(path,"postgres-macos-arm64.tar.gz",SearchOption.AllDirectories).Length!=1)
                throw new FileNotFoundException("В приложении отсутствует PostgreSQL.");
            Debug.Log("Собрано приложение: "+path);
        }
    }
}
