using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>설계 메시를 메시 에셋으로 저장합니다. 이미 있으면 같은 에셋의 내용만 바꿉니다.</summary>
    public static class ArtMeshWriter
    {
        public static Mesh Write(string name, ArtMesh source, bool hasTangents = false, bool hasColors = false)
        {
            Mesh mesh = Open(name);
            Fill(mesh, source, hasTangents, hasColors);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>뼈 가중치와 바인드 자세가 있는 장궁 메시입니다.</summary>
        public static Mesh WriteSkinned(string name, ArtMesh source, Matrix4x4[] bindPoses)
        {
            Mesh mesh = Open(name);
            Fill(mesh, source, true, false);
            mesh.boneWeights = source.Weights.ToArray();
            mesh.bindposes = bindPoses;
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>펴기 모양이 기본이고 나머지 다섯 모양이 블렌드셰이프인 장갑 메시입니다.</summary>
        public static Mesh WriteGlove(string name, bool isLeft)
        {
            ArtMesh open = BuildGlove(HandPose.Open, isLeft);
            Mesh mesh = Open(name);
            Fill(mesh, open, true, false);
            Bounds bounds = mesh.bounds;
            for (int pose = 1; pose < GloveVisual.PoseCount; pose++)
            {
                ArtMesh shape = BuildGlove((HandPose)pose, isLeft);
                if (shape.Vertices.Count != open.Vertices.Count)
                {
                    throw new InvalidOperationException("손 모양의 정점 수가 다릅니다: " + (HandPose)pose);
                }

                Vector3[] moves = new Vector3[open.Vertices.Count];
                Vector3[] turns = new Vector3[open.Vertices.Count];
                for (int i = 0; i < moves.Length; i++)
                {
                    moves[i] = shape.Vertices[i] - open.Vertices[i];
                    turns[i] = shape.Normals[i] - open.Normals[i];
                    bounds.Encapsulate(shape.Vertices[i]);
                }

                mesh.AddBlendShapeFrame(((HandPose)pose).ToString(), 100f, moves, turns, null);
            }

            mesh.bounds = bounds;
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static ArtMesh BuildGlove(HandPose pose, bool isLeft)
        {
            ArtMesh mesh = GloveModel.Build(pose);
            return isLeft ? mesh : mesh.MirrorX();
        }

        private static Mesh Open(string name)
        {
            string path = RangeArtPaths.Meshes + "/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }

            mesh.Clear();
            mesh.ClearBlendShapes();
            return mesh;
        }

        private static void Fill(Mesh mesh, ArtMesh source, bool hasTangents, bool hasColors)
        {
            mesh.indexFormat = source.Vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(source.Vertices);
            mesh.SetNormals(source.Normals);
            mesh.SetUVs(0, source.Uvs);
            if (hasColors)
            {
                List<Color> colors = new List<Color>(source.Colors);
                while (colors.Count < source.Vertices.Count)
                {
                    colors.Add(Color.white);
                }

                mesh.SetColors(colors);
            }

            mesh.SetTriangles(source.Triangles, 0);
            mesh.RecalculateBounds();
            if (hasTangents)
            {
                mesh.RecalculateTangents();
            }
        }
    }
}
