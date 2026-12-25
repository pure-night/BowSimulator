using UnityEditor;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// 사격장 아트의 텍스처, 재질, 메시, 프리팹을 모두 만듭니다. 여러 번 실행해도 같은 에셋을 고칩니다.
    /// 명령줄에서는 -executeMethod BowSimulator.RangeArt.Generation.RangeArtGenerator.GenerateAll 입니다.
    /// </summary>
    public static class RangeArtGenerator
    {
        [MenuItem("BowSimulator/사격장 아트 생성")]
        public static void GenerateAll()
        {
            RangeArtPaths.EnsureFolders();
            ArtTextureWriter.WriteAll();
            ArtMaterialWriter.WriteAll();
            MarkerPrefabs.WriteAll();
            EquipmentPrefabs.WriteAll();
            RangePrefabs.WriteAll();
            AssetDatabase.SaveAssets();
            Debug.Log("사격장 아트를 생성했습니다: " + RangeArtPaths.Art + ", " + RangeArtPaths.Prefabs);
        }
    }
}
