using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>필요할 때 띄우는 안내 표시 프리팹입니다. 원점은 표시의 중심이고 보이는 면은 -Z입니다.</summary>
    public static class MarkerPrefabs
    {
        /// <summary>경고 주황색입니다. 금지 모양과 함께 씁니다.</summary>
        public static readonly Color Warning = new Color(1f, 0.48f, 0.08f, 1f);

        /// <summary>장착과 벗기 고리의 청백색입니다.</summary>
        public static readonly Color Guide = new Color(0.749f, 0.937f, 1f, 0.95f);

        /// <summary>안전 잠금의 하늘색입니다.</summary>
        public static readonly Color Safety = new Color(0.36f, 0.76f, 1f, 1f);

        public static void WriteAll()
        {
            const ArtMaterialKind overlay = ArtMaterialKind.MarkerOverlay;
            Write("SlotRing", ArtMaterialKind.MarkerWorld, MarkerModel.BuildRing(0.08f), null, MarkerModel.BuildCross(0.045f), Guide);
            Write("LockMarker", overlay, MarkerModel.BuildLock(0.055f), null, null, Safety);
            Write("ReturnRing", overlay, MarkerModel.BuildRing(0.10f), MarkerModel.BuildProgress(0.10f), null, Safety);
            Write("TeleportDenied", overlay, MarkerModel.BuildFootprintsDenied(0.06f), null, null, Warning);
            Write("DropWarning", overlay, MarkerModel.BuildOpenHand(0.07f), null, null, Color.white);
        }

        private static void Write(
            string name, ArtMaterialKind material, ArtMesh shape, ArtMesh fill, ArtMesh cross, Color color)
        {
            using ArtPrefabBuilder builder = new ArtPrefabBuilder(name);
            builder.AddMarker(builder.Root, material, shape, fill, cross, color, Warning, true);
            builder.Save(RangeArtPaths.MarkerPrefabs);
        }
    }
}
