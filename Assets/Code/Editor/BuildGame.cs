using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;

public static class BuildGame
{
    [MenuItem("Forest/Build Windows")]
    public static void Run()
    {
        // Keep the original FBX skeleton and allow direct, deterministic clip sampling in a player.
        foreach (var group in new[]{"Character", "Animals"})
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[]{"Assets/Resources/Models/" + group}))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as ModelImporter;
                if (!importer || importer.animationType == ModelImporterAnimationType.Legacy)
                    continue;
                importer.animationType = ModelImporterAnimationType.Legacy;
                importer.importAnimation = true;
                importer.SaveAndReimport();
            }
        }

        // Bowstring vertices are animated on a private copy. Keep the supplied FBX intact.
        var bow = AssetImporter.GetAtPath("Assets/Resources/Models/Weapons/Bow.fbx") as ModelImporter;
        if (bow && !bow.isReadable)
        {
            bow.isReadable = true;
            bow.SaveAndReimport();
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("ForestSession").AddComponent<Forest>();
        const string path = "Assets/World/Scenes/Forest.unity";
        EditorSceneManager.SaveScene(scene, path);
        EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(path, true)};
        PlayerSettings.companyName = "Camp";
        PlayerSettings.productName = "Forest";
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SplashScreen.show = false;
        var mat = new Material(Shader.Find("Standard"));
        if (!AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/ForestMaterial.mat"))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "Materials");
            AssetDatabase.CreateAsset(mat, "Assets/Resources/Materials/ForestMaterial.mat");
        }

        var ui = UnityEngine.UI.Graphic.defaultGraphicMaterial;
        if (!AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/CanvasMaterial.mat"))
            AssetDatabase.CreateAsset(new Material(ui), "Assets/Resources/Materials/CanvasMaterial.mat");
        AssetDatabase.SaveAssets();
        string root = Directory.GetParent(Application.dataPath).Parent.FullName;
        AssetDatabase.ExportPackage("Assets", Path.Combine(root, "Forest.unitypackage"), ExportPackageOptions.Recurse);
        var report = BuildPipeline.BuildPlayer(new[]{path}, Path.Combine(root, "Build/Forest.exe"), BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.Exception("Build failed");
    }
}
