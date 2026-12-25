using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>그린 텍스처를 PNG로 저장하고 가져오기 설정을 맞춥니다. 내용이 같으면 다시 쓰지 않습니다.</summary>
    public static class ArtTextureWriter
    {
        public const string AtlasBase = "Atlas_Base";
        public const string AtlasNormal = "Atlas_Normal";
        public const string AtlasSurface = "Atlas_Surface";
        public const string GrassBase = "Grass_Base";
        public const string GrassNormal = "Grass_Normal";
        public const string SoilBase = "Soil_Base";
        public const string SoilNormal = "Soil_Normal";
        public const string FaceBase = "TargetFace_Base";

        public static void WriteAll()
        {
            ArtTextureSet atlas = ArtTextureSet.PaintAtlas(2048);
            Write(AtlasBase, atlas.Size, atlas.Base, TextureWrapMode.Clamp, true, false);
            Write(AtlasNormal, atlas.Size, atlas.Normal, TextureWrapMode.Clamp, false, true);
            Write(AtlasSurface, atlas.Size, atlas.Surface, TextureWrapMode.Clamp, false, false);
            ArtTextureSet grass = ArtTextureSet.Paint(1024, 4f, SurfacePainter.Grass);
            Write(GrassBase, grass.Size, grass.Base, TextureWrapMode.Repeat, true, false);
            Write(GrassNormal, grass.Size, grass.Normal, TextureWrapMode.Repeat, false, true);
            ArtTextureSet soil = ArtTextureSet.Paint(1024, 6f, SurfacePainter.Soil);
            Write(SoilBase, soil.Size, soil.Base, TextureWrapMode.Repeat, true, false);
            Write(SoilNormal, soil.Size, soil.Normal, TextureWrapMode.Repeat, false, true);
            ArtTextureSet face = ArtTextureSet.Paint(2048, 1f, SurfacePainter.Face);
            Write(FaceBase, face.Size, face.Base, TextureWrapMode.Clamp, true, false);
        }

        public static Texture2D Load(string name)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(GetPath(name));
            return texture != null ? texture : throw new InvalidOperationException("텍스처가 없습니다: " + GetPath(name));
        }

        private static string GetPath(string name)
        {
            return RangeArtPaths.Textures + "/" + name + ".png";
        }

        private static void Write(
            string name, int size, Color32[] pixels, TextureWrapMode wrap, bool isColor, bool isNormal)
        {
            string path = GetPath(name);
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels);
            byte[] png = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            if (!File.Exists(path) || !png.AsSpan().SequenceEqual(File.ReadAllBytes(path)))
            {
                File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = isColor;
            importer.alphaSource = isColor || isNormal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = size;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }
}
