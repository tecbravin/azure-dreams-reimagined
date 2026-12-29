using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace AzureDreamsReimagined.Editor
{
 public sealed class CommunityAssetImporter : AssetPostprocessor
 {
  private void OnPreprocessTexture()
  {
   if(assetPath.StartsWith("Assets/AzureDreams/Resources/Monsters/Community/", StringComparison.Ordinal) ||
      assetPath.StartsWith("Assets/AzureDreams/Resources/Monsters/RetailActions/", StringComparison.Ordinal) ||
      assetPath == "Assets/AzureDreams/Resources/Town/Racetrack/NyuelIndexed.png")
   {
    var atlas=(TextureImporter)assetImporter;
    atlas.textureType=TextureImporterType.Default;
    atlas.sRGBTexture=false;
    // No CPU copy: the actor shader resolves the palette on the GPU (MonsterTurnSpriteView.Palette.cs) and the
    // rare CPU users read the sheet back with MonsterPalettes.ReadPixels. Halves each sheet's memory.
    atlas.isReadable=false;
    atlas.alphaSource=TextureImporterAlphaSource.FromInput;
    atlas.alphaIsTransparency=false;
    atlas.mipmapEnabled=false;
    atlas.filterMode=FilterMode.Point;
    atlas.textureCompression=TextureImporterCompression.Uncompressed;
    atlas.npotScale=TextureImporterNPOTScale.None;
    atlas.maxTextureSize=4096;
    // One byte per texel: green and blue are empty and coverage is exactly "index is not 0" in all of them
    // (Tools/check_indexed_atlases.py), so RGBA was four times the memory. Readers: AzureMonsterPalette.hlsl,
    // ActorGroundShadow.shader (_RedCoverage) and MonsterPalettes.ReadPixels.
    {
     var format=atlas.GetDefaultPlatformTextureSettings();ConfigureIndexedActionFormat(format);format.format=TextureImporterFormat.R8;atlas.SetPlatformTextureSettings(format);
     foreach(string platform in new[]{"Standalone","WebGL","Android","iPhone"})
     {
      var settings=atlas.GetPlatformTextureSettings(platform);ConfigureIndexedActionFormat(settings);settings.format=TextureImporterFormat.R8;settings.overridden=true;settings.maxTextureSize=4096;atlas.SetPlatformTextureSettings(settings);
     }
    }
    return;
   }
   bool sprite=assetPath.StartsWith("Assets/AzureDreams/Sprites/Monsters/Community/") || assetPath.StartsWith("Assets/AzureDreams/Sprites/Characters/") && assetPath.Contains("/Community/") || assetPath.StartsWith("Assets/AzureDreams/Sprites/Portraits/ADStateDisplay/") || assetPath.StartsWith("Assets/AzureDreams/Sprites/Items/ADStateDisplay/") || assetPath.StartsWith("Assets/AzureDreams/Sprites/UI/ADStateDisplay/");
   bool texture=assetPath.StartsWith("Assets/AzureDreams/Textures/Town/CapturedScenes/");
   if(!sprite&&!texture)return;
   var t=(TextureImporter)assetImporter;
   t.textureType=sprite?TextureImporterType.Sprite:TextureImporterType.Default;
   if(sprite){t.spriteImportMode=SpriteImportMode.Single;t.spritePixelsPerUnit=64;}
   t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;t.mipmapEnabled=false;t.textureCompression=TextureImporterCompression.Uncompressed;t.maxTextureSize=4096;
   bool stp=assetPath.EndsWith("_stp.png");t.sRGBTexture=!stp;t.alphaIsTransparency=!stp;
   if(stp)t.alphaSource=TextureImporterAlphaSource.None;

   bool indexedActions = assetPath.StartsWith("Assets/AzureDreams/Sprites/Monsters/Community/", StringComparison.Ordinal) &&
       assetPath.EndsWith("IndexedActions.png", StringComparison.Ordinal);
   if (!indexedActions) return;

   // Red stores the palette index and alpha stores the original coverage mask.
   t.sRGBTexture = false;
   t.alphaSource = TextureImporterAlphaSource.FromInput;
   t.alphaIsTransparency = false;
   // Read back on the GPU when a CPU recolour needs it (MonsterPalettes.ReadPixels); no resident CPU copy.
   t.isReadable = false;
   t.npotScale = TextureImporterNPOTScale.None;
   var defaults = t.GetDefaultPlatformTextureSettings();
   ConfigureIndexedActionFormat(defaults);
   t.SetPlatformTextureSettings(defaults);
   foreach (string platform in new[] { "Standalone", "WebGL", "Windows Store Apps", "Android", "iPhone" })
   {
    var settings = t.GetPlatformTextureSettings(platform);
    ConfigureIndexedActionFormat(settings);
    t.SetPlatformTextureSettings(settings);
   }
  }

  private static void ConfigureIndexedActionFormat(TextureImporterPlatformSettings settings)
  {
   settings.format = TextureImporterFormat.RGBA32;
   settings.textureCompression = TextureImporterCompression.Uncompressed;
  }
  private void OnPreprocessModel()
  {
   if(!assetPath.StartsWith("Assets/AzureDreams/Models/Town/CapturedScenes/"))return;
   var m=(ModelImporter)assetImporter;m.importAnimation=false;m.importLights=false;m.importCameras=false;m.importNormals=ModelImporterNormals.Calculate;
  }
  [Serializable] private class Entry {public string asset;}
  [Serializable] private class Manifest {public Entry[] entries;}
  public static void Verify()
  {
   AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   string json=File.ReadAllText("Assets/AzureDreams/Data/Community/integration_manifest.json");
   var manifest=JsonUtility.FromJson<Manifest>("{\"entries\":"+json+"}");int png=0,models=0,fonts=0;
   foreach(var e in manifest.entries)
   {
    if(!File.Exists(e.asset))throw new Exception("Missing integrated file: "+e.asset);
    string ext=Path.GetExtension(e.asset).ToLowerInvariant();
    if(ext==".png"){if(AssetDatabase.LoadAssetAtPath<Texture2D>(e.asset)==null)throw new Exception("Texture import failed: "+e.asset);png++;}
    if(ext==".obj"){var go=AssetDatabase.LoadAssetAtPath<GameObject>(e.asset);if(go==null||go.GetComponentsInChildren<MeshFilter>(true).Length==0)throw new Exception("Model import failed: "+e.asset);models++;}
    if(ext==".ttf"){if(AssetDatabase.LoadAssetAtPath<Font>(e.asset)==null)throw new Exception("Font import failed: "+e.asset);fonts++;}
   }
   if(models!=0||fonts!=0)throw new Exception("Unexpected model/font count");
   Directory.CreateDirectory("Logs");File.WriteAllText("Logs/CommunityAssetImport.json",$"{{\"status\":\"passed\",\"source_entries\":{manifest.entries.Length},\"png_references\":{png},\"models\":{models},\"fonts\":{fonts}}}");
   Debug.Log($"COMMUNITY_IMPORT_OK: {manifest.entries.Length} references, {models} models, {fonts} fonts");
  }
 }
}
