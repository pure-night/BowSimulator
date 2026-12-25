using UnityEditor;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>생성물이 놓이는 폴더입니다. 이 두 폴더 밖에는 아무것도 쓰지 않습니다.</summary>
    public static class RangeArtPaths
    {
        public const string Art = "Assets/_Project/Art/RangeArt";
        public const string Prefabs = "Assets/_Project/Prefabs/RangeArt";
        public const string Textures = Art + "/Textures";
        public const string Materials = Art + "/Materials";
        public const string Meshes = Art + "/Meshes";
        public const string MarkerPrefabs = Prefabs + "/Markers";

        public const string HologramShader = "BowSimulator/RangeArt/Hologram";
        public const string MarkerShader = "BowSimulator/RangeArt/Marker";

        public static void EnsureFolders()
        {
            EnsureFolder(Textures);
            EnsureFolder(Materials);
            EnsureFolder(Meshes);
            EnsureFolder(MarkerPrefabs);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int split = path.LastIndexOf('/');
            string parent = path.Substring(0, split);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(split + 1));
        }
    }
}
