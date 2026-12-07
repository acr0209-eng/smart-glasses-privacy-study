using UnityEditor;
public sealed class StudyPrintImport : AssetPostprocessor {
    void OnPreprocessTexture() {
        if(!assetPath.StartsWith("Assets/Resources/Prints/"))return;
        var t=(TextureImporter)assetImporter;
        t.npotScale=TextureImporterNPOTScale.None;t.wrapMode=UnityEngine.TextureWrapMode.Clamp;
        t.textureCompression=TextureImporterCompression.Uncompressed;t.mipmapEnabled=true;
    }
}
