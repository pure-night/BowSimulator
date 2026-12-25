using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>공유 재질을 복제하지 않고 렌더러마다 색과 진행도를 바꿉니다.</summary>
    internal static class ArtTint
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FillId = Shader.PropertyToID("_Fill");

        private static MaterialPropertyBlock _block;

        public static void Apply(Renderer renderer, Color color, float fill = 1f)
        {
            if (renderer == null)
            {
                return;
            }

            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(BaseColorId, color);
            _block.SetFloat(FillId, fill);
            renderer.SetPropertyBlock(_block);
        }

        public static void Clear(Renderer renderer)
        {
            if (renderer != null)
            {
                renderer.SetPropertyBlock(null);
            }
        }
    }
}
