using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>공유 재질을 만들거나 고칩니다. 이미 있으면 같은 에셋을 고쳐 연결이 끊기지 않습니다.</summary>
    public static class ArtMaterialWriter
    {
        private const string LitShader = "Universal Render Pipeline/Lit";
        private const string UnlitShader = "Universal Render Pipeline/Unlit";
        private static readonly Color HologramColor = new Color(0.749f, 0.937f, 1f, 0.25f);

        public static void WriteAll()
        {
            SetUpAtlas(Begin(ArtMaterialKind.Shared, LitShader));

            Material fade = Begin(ArtMaterialKind.SharedFade, LitShader);
            SetUpAtlas(fade);
            SetTransparent(fade);

            Material distant = Begin(ArtMaterialKind.Distant, LitShader);
            SetUpLit(distant, ArtTextureWriter.AtlasBase, null, 0.05f);
            distant.SetFloat("_SpecularHighlights", 0f);
            distant.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            distant.SetFloat("_EnvironmentReflections", 0f);
            distant.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            distant.SetFloat("_ReceiveShadows", 0f);
            distant.EnableKeyword("_RECEIVE_SHADOWS_OFF");

            SetUpLit(Begin(ArtMaterialKind.Grass, LitShader), ArtTextureWriter.GrassBase, ArtTextureWriter.GrassNormal, 0.08f);
            SetUpLit(Begin(ArtMaterialKind.Soil, LitShader), ArtTextureWriter.SoilBase, ArtTextureWriter.SoilNormal, 0.08f);
            SetUpLit(Begin(ArtMaterialKind.TargetFace, LitShader), ArtTextureWriter.FaceBase, null, 0.12f);

            SetUpHologram(Begin(ArtMaterialKind.HologramBody, RangeArtPaths.HologramShader), 1);
            SetUpHologram(Begin(ArtMaterialKind.HologramController, RangeArtPaths.HologramShader), 2);
            SetUpMarker(Begin(ArtMaterialKind.MarkerWorld, RangeArtPaths.MarkerShader), CompareFunction.LessEqual, 10);
            SetUpMarker(Begin(ArtMaterialKind.MarkerOverlay, RangeArtPaths.MarkerShader), CompareFunction.Always, 100);

            Material spark = Begin(ArtMaterialKind.Spark, UnlitShader);
            spark.SetColor("_BaseColor", new Color(2.2f, 1.5f, 0.7f, 1f));
        }

        public static Material Load(ArtMaterialKind kind)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(GetPath(kind));
            return material != null ? material : throw new InvalidOperationException("재질이 없습니다: " + GetPath(kind));
        }

        private static string GetPath(ArtMaterialKind kind)
        {
            return RangeArtPaths.Materials + "/" + kind + ".mat";
        }

        private static Material Begin(ArtMaterialKind kind, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException("셰이더를 찾을 수 없습니다: " + shaderName);
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(GetPath(kind));
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, GetPath(kind));
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetUpAtlas(Material material)
        {
            SetUpLit(material, ArtTextureWriter.AtlasBase, ArtTextureWriter.AtlasNormal, 1f);
            material.SetTexture("_MetallicGlossMap", ArtTextureWriter.Load(ArtTextureWriter.AtlasSurface));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        }

        private static void SetUpLit(Material material, string baseMap, string normalMap, float smoothness)
        {
            material.SetTexture("_BaseMap", ArtTextureWriter.Load(baseMap));
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", material.GetTexture("_BaseMap"));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_WorkflowMode", 1f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            if (normalMap != null)
            {
                material.SetTexture("_BumpMap", ArtTextureWriter.Load(normalMap));
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");
            }
        }

        // URP Lit 인스펙터에서 Surface Type을 Transparent로 바꿀 때와 같은 값입니다.
        private static void SetTransparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void SetUpHologram(Material material, int stencilBit)
        {
            Color color = HologramColor;
            if (stencilBit == 2) color.a = 0.45f;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_StencilBit", stencilBit);
        }

        private static void SetUpMarker(Material material, CompareFunction depthTest, int queueOffset)
        {
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Fill", 1f);
            material.SetFloat("_ZTest", (float)depthTest);
            material.renderQueue = (int)RenderQueue.Transparent + queueOffset;
        }
    }
}
