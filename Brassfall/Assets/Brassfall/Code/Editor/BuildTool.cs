using System.Linq; using UnityEditor; using UnityEditor.Build.Reporting; using UnityEngine;
namespace Brassfall.Editor
{
    public static class BuildTool
    {
        /// <summary>Batch: -executeMethod Brassfall.Editor.BuildTool.MacDevelopment</summary>
        public static void MacDevelopment() { RangeScene.Sounds(); Build(BuildTarget.StandaloneOSX, $"../Builds/{Folder()}/Brassfall.app", BuildOptions.Development); }
        /// <summary>"-bfOut Test" builds next to the game that somebody may be playing.</summary>
        static string Folder() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-bfOut"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : "Mac"; }
        public static void MacRelease() { RangeScene.Sounds(); Build(BuildTarget.StandaloneOSX, "../Builds/MacRelease/Brassfall.app", BuildOptions.None); }
        /// <summary>Sets the app icon and writes an Xcode project for the finished Mac game into Builds/Xcode.</summary>
        public static void MacXcode()
        {
            const string icon = "Assets/Brassfall/Art/Icon/AppIcon.png"; var t = (TextureImporter)AssetImporter.GetAtPath(icon); t.textureType = TextureImporterType.GUI; t.alphaIsTransparency = true; t.textureCompression = TextureImporterCompression.Uncompressed; t.SaveAndReimport();
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(icon) }, IconKind.Any); AssetDatabase.SaveAssets();
            RangeScene.Sounds(); UnityEditor.OSXStandalone.UserBuildSettings.createXcodeProject = true;
            try { SplitGuns(BuildTarget.StandaloneOSX); Build(BuildTarget.StandaloneOSX, "../Builds/Xcode", BuildOptions.None, JoinGuns); }
            finally { JoinGuns(); }
        }

        const string Guns = "Assets/Brassfall/Resources/Guns", Aside = "Assets/Brassfall/GunsAside", Packed = "Assets/StreamingAssets/Guns";
        /// <summary>Packs the Varrow guns into a file of their own and takes them out of Resources while the game is built.</summary>
        static void SplitGuns(BuildTarget target)
        {
            JoinGuns();
            AssetDatabase.CreateFolder("Assets/Brassfall", "GunsAside"); System.IO.Directory.CreateDirectory(Packed);
            foreach (var file in System.IO.Directory.GetFiles(Guns, "varrow_*.prefab")) Move(file, Aside);
            var files = System.IO.Directory.GetFiles(Aside, "*.prefab").Select(f => f.Replace('\\', '/')).ToArray();
            var pack = new AssetBundleBuild { assetBundleName = System.IO.Path.GetFileName(Brassfall.Characters.GunStore.SecondFile), assetNames = files, addressableNames = files.Select(System.IO.Path.GetFileNameWithoutExtension).ToArray() };
            if (BuildPipeline.BuildAssetBundles(Packed, new[] { pack }, BuildAssetBundleOptions.ChunkBasedCompression, target) == null) throw new System.Exception("The second gun file could not be built");
            AssetDatabase.Refresh(); Debug.Log("GUNS_SPLIT " + files.Length);
        }
        /// <summary>Puts the guns back where the editor expects them. Also repairs a build that was stopped half way.</summary>
        static void JoinGuns()
        {
            if (AssetDatabase.IsValidFolder(Aside)) { foreach (var file in System.IO.Directory.GetFiles(Aside, "*.prefab")) Move(file, Guns); AssetDatabase.DeleteAsset(Aside); }
            AssetDatabase.DeleteAsset(Packed);
            if (AssetDatabase.IsValidFolder("Assets/StreamingAssets") && !System.IO.Directory.EnumerateFileSystemEntries("Assets/StreamingAssets").Any()) AssetDatabase.DeleteAsset("Assets/StreamingAssets");
        }
        static void Move(string file, string folder)
        {
            string problem = AssetDatabase.MoveAsset(file.Replace('\\', '/'), folder + "/" + System.IO.Path.GetFileName(file));
            if (problem.Length > 0) throw new System.Exception(problem);
        }
        /// <summary>The finished game for Windows and for Linux. Both need the matching module of the Unity editor.</summary>
        public static void Windows() { RangeScene.Sounds(); Build(BuildTarget.StandaloneWindows64, "../Builds/Windows/Brassfall.exe", BuildOptions.None); }
        public static void Linux() { RangeScene.Sounds(); PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan });   // the renderer has no OpenGL
            Build(BuildTarget.StandaloneLinux64, "../Builds/Linux/Brassfall.x86_64", BuildOptions.None); }
        /// <summary>Tells macOS that this is a game that may have the processor and the graphics first while it fills the screen.</summary>
        [UnityEditor.Callbacks.PostProcessBuild]
        static void GameMode(BuildTarget target, string path)
        {
            if (target != BuildTarget.StandaloneOSX) return; string file = path + "/Contents/Info.plist"; if (!System.IO.File.Exists(file)) return; string text = System.IO.File.ReadAllText(file); if (text.Contains("LSSupportsGameMode")) return; int end = text.LastIndexOf("</dict>", System.StringComparison.Ordinal);
            if (end > 0) System.IO.File.WriteAllText(file, text.Insert(end, "<key>LSSupportsGameMode</key><true/>\n<key>GCSupportsGameMode</key><true/>\n"));
        }
        /// <summary>Batch step: which choices the physics thread setting has.</summary>
        public static void PhysicsThreads() { var p = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]).FindProperty("m_ThreadingMode"); Debug.Log("PHYSICS_OK " + p.propertyType + " " + string.Join(",", p.propertyType == SerializedPropertyType.Enum ? p.enumNames : new string[0]) + " now " + p.intValue); }
        static void Build(BuildTarget target, string path, BuildOptions options, System.Action tidy = null)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = path, target = target, options = options });
            // The note about Game Mode changes a signed file, so the local signature is made again.
            if (target == BuildTarget.StandaloneOSX && path.EndsWith(".app") && report.summary.result == BuildResult.Succeeded) { using var sign = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/codesign", $"--force --deep --sign - \"{System.IO.Path.GetFullPath(path)}\"") { UseShellExecute = false }); sign.WaitForExit(); if (sign.ExitCode != 0) Debug.LogError("Signing failed"); }
            Debug.Log($"BUILD_{report.summary.result} errors={report.summary.totalErrors} bytes={report.summary.totalSize} time={report.summary.totalTime}");
            tidy?.Invoke();
            Batch.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 4);
        }
    }
}
