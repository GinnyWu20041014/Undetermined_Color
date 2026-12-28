using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class TaipeiFontAssetGenerator
{
    private const string Folder = "Assets/TextMesh Pro/Resources/Fonts & Materials/TaiBeiHeiTi-Beta-Regular/";
    private const string Source = Folder + "Taipei-Sans-TC-Beta-Regular-2.ttf";
    private const string Output = Folder + "Taipei Sans TC SDF.asset";

    [MenuItem("Tools/TextMesh Pro/Generate Taipei Sans TC SDF")]
    public static void Generate()
    {
        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Output) != null)
        {
            Debug.Log("Taipei Sans TC SDF already exists: " + Output);
            return;
        }
        var source = AssetDatabase.LoadAssetAtPath<Font>(Source);
        if (source == null) throw new System.Exception("Font not found: " + Source);
        var asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic);
        if (asset == null) throw new System.Exception("Could not create TMP font asset");
        asset.name = "Taipei Sans TC SDF";
        asset.isMultiAtlasTexturesEnabled = true;
        AssetDatabase.CreateAsset(asset, Output);
        asset.material.name = "Taipei Sans TC SDF Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        foreach (var texture in asset.atlasTextures)
        {
            if (texture == null) continue;
            texture.name = "Taipei Sans TC SDF Atlas";
            AssetDatabase.AddObjectToAsset(texture, asset);
        }
        asset.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789，。！？：；（）「」『』、繁體中文");
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Created " + Output);
    }
}
