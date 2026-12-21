using UnityEditor;

namespace Endless.EditorTools
{
    /// <summary>
    /// Import settings that keep the textures small enough for the browser.
    /// - Art/Sketchfab/Textures: the images that used to sit inside the .glb files, moved out so they can be
    ///   compressed. Their name ends with what they are for: _base (colour), _nrm (normal), _mr (metal/roughness),
    ///   _occ (occlusion), _sg (specular/glossiness).
    /// - Art/PolyHaven: the 2k room textures are capped at 1024 in the web build only.
    /// - The baked shadowmask is stored uncompressed; the web build compresses it.
    /// </summary>
    class WebTextureSizes : AssetPostprocessor
    {
        const int WebSize = 1024;

        void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            string path = assetPath.Replace('\\', '/');
            if (path.Contains("/Art/Sketchfab/Textures/"))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                bool normal = name.EndsWith("_nrm");
                bool data = normal || name.EndsWith("_mr") || name.EndsWith("_occ");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !data;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Compressed;
                Web(importer);
            }
            else if (path.Contains("/Art/PolyHaven/") && !path.EndsWith(".hdr"))
                Web(importer);
            else if (path.Contains("/Scenes/") && System.IO.Path.GetFileName(path).StartsWith("Lightmap-") && path.Contains("_shadowmask"))
                Web(importer, 2048);
        }

        static void Web(TextureImporter importer, int size = WebSize)
        {
            var web = importer.GetPlatformTextureSettings("WebGL");
            if (web.overridden && web.maxTextureSize <= size && web.textureCompression == TextureImporterCompression.Compressed) return;
            web.overridden = true;
            web.maxTextureSize = size;
            web.format = TextureImporterFormat.Automatic;
            web.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(web);
        }
    }
}
