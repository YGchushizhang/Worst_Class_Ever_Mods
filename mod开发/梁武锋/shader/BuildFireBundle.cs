using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>把火焰 Shader 打进 AssetBundle，供 mod 运行时加载。</summary>
public static class BuildFireBundle
{
    private const string ShaderPath = "Assets/WuFengFire/WuFengFire.shader";
    private const string BundleName = "wufeng_fire";

    public static void Build()
    {
        AssetImporter importer = AssetImporter.GetAtPath(ShaderPath);
        if (importer == null)
        {
            Debug.LogError("[WuFeng] 找不到 Shader：" + ShaderPath);
            EditorApplication.Exit(1);
            return;
        }
        importer.assetBundleName = BundleName;
        importer.SaveAndReimport();

        string outDir = Path.Combine(Directory.GetCurrentDirectory(), "AssetBundles");
        Directory.CreateDirectory(outDir);
        BuildPipeline.BuildAssetBundles(outDir,
            BuildAssetBundleOptions.UncompressedAssetBundle | BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);
        Debug.Log("[WuFeng] AssetBundle 输出：" + outDir);
    }
}
