using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>프리팹 한 칸의 설계입니다. 프리팹 작성과 검사가 같은 설계를 읽습니다.</summary>
    public sealed class ArtNode
    {
        public ArtNode(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public Vector3 Position { get; set; }

        public Quaternion Rotation { get; set; } = Quaternion.identity;

        public ArtMesh Mesh { get; set; }

        public ArtMaterialKind Material { get; set; } = ArtMaterialKind.Shared;

        public bool CastsShadows { get; set; } = true;

        public bool IsStatic { get; set; }

        /// <summary>충돌체가 있을 때만 씁니다.</summary>
        public RangeSurfaceKind Surface { get; set; } = RangeSurfaceKind.StoneMetal;

        public int TargetIndex { get; set; } = -1;

        public float ThicknessMeters { get; set; }

        public List<ArtCollider> Colliders { get; } = new List<ArtCollider>();

        public List<ArtNode> Children { get; } = new List<ArtNode>();

        public ArtNode AddChild(string name, Vector3 position = default)
        {
            ArtNode child = new ArtNode(name) { Position = position, IsStatic = IsStatic };
            Children.Add(child);
            return child;
        }

        public ArtNode AddMesh(string name, ArtMesh mesh, ArtMaterialKind material, bool castsShadows = true)
        {
            ArtNode child = AddChild(name);
            child.Mesh = mesh;
            child.Material = material;
            child.CastsShadows = castsShadows;
            return child;
        }

        /// <summary>눈에 보이는 상자와 똑같은 충돌 상자를 함께 붙입니다. 회전은 노드에 줍니다.</summary>
        public void AddSolidBox(Vector3 center, Vector3 size, ArtTile tile, int seed)
        {
            Mesh ??= new ArtMesh();
            Mesh.AddBox(center, size, Quaternion.identity, tile, 0.006f, seed);
            Colliders.Add(ArtCollider.Box(center, size));
        }

        public ArtNode Find(string name)
        {
            if (Name == name)
            {
                return this;
            }

            for (int i = 0; i < Children.Count; i++)
            {
                ArtNode found = Children[i].Find(name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
