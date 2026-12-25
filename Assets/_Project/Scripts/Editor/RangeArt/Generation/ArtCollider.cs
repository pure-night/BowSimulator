using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>노드에 붙는 충돌체 하나입니다. Mesh가 있으면 볼록 메시, 없으면 상자입니다.</summary>
    public sealed class ArtCollider
    {
        private ArtCollider(Vector3 center, Vector3 size, ArtMesh mesh)
        {
            Center = center;
            Size = size;
            Mesh = mesh;
        }

        public Vector3 Center { get; }

        public Vector3 Size { get; }

        public ArtMesh Mesh { get; }

        public static ArtCollider Box(Vector3 center, Vector3 size)
        {
            return new ArtCollider(center, size, null);
        }

        public static ArtCollider Convex(ArtMesh mesh)
        {
            return new ArtCollider(Vector3.zero, Vector3.zero, mesh);
        }
    }
}
