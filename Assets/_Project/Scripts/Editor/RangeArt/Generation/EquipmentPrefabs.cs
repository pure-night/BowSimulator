using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>장궁, 화살, 화살통, 장갑, 몸통, 반투명 컨트롤러 프리팹입니다.</summary>
    public static class EquipmentPrefabs
    {
        private static readonly Color BodyColor = new Color(0.749f, 0.937f, 1f, 0.25f);
        private static readonly Color ControllerColor = new Color(0.749f, 0.937f, 1f, 0.45f);
        private static readonly Color FlashColor = new Color(1f, 1f, 1f, 0.95f);

        public static void WriteAll()
        {
            WriteLongbow();
            WriteArrow();
            WriteQuiver();
            WriteGlove(true);
            WriteGlove(false);
            WriteBody();
            WriteController(true);
            WriteController(false);
        }

        private static void WriteLongbow()
        {
            using ArtPrefabBuilder builder = new ArtPrefabBuilder("Longbow");
            Transform[] bones = AddBones(builder, out Matrix4x4[] bindPoses);
            Mesh mesh = ArtMeshWriter.WriteSkinned("Longbow_Model", LongbowModel.Build(), bindPoses);

            // 끝까지 당긴 활대와 시위까지 들어가는 크기입니다.
            float back = LongbowShape.BraceHeight + LongbowShape.MaxVisualDraw;
            Bounds bounds = new Bounds(new Vector3(0f, 0f, -back * 0.5f), new Vector3(0.2f, 1.8f, back + 0.3f));
            Transform skeleton = bones[LongbowModel.RootBone];
            builder.AddSkinnedMesh("Model", mesh, bounds, skeleton, bones);

            Transform upperTip = AddTip(builder, bones, true);
            Transform lowerTip = AddTip(builder, bones, false);
            FlashVisual upperFlash = builder.AddFlash("UpperTipFlash", 0.09f, FlashColor, Vector3.zero, upperTip);
            FlashVisual lowerFlash = builder.AddFlash("LowerTipFlash", 0.09f, FlashColor, Vector3.zero, lowerTip);
            builder.Root.AddComponent<LongbowVisual>().Configure(
                builder.AddPoint("Grip", Vector3.zero),
                builder.AddPoint("NockPoint", LongbowShape.GetNockPoint(0f), null, skeleton),
                builder.AddPoint("RestLeft", LongbowShape.GetRestPoint(ArrowSide.Left)),
                builder.AddPoint("RestRight", LongbowShape.GetRestPoint(ArrowSide.Right)),
                builder.AddPoint("LockMarkerAnchor", new Vector3(0f, -0.115f, -0.050f)),
                Slice(bones, LongbowModel.UpperBone), Slice(bones, LongbowModel.LowerBone), upperTip, lowerTip,
                bones[LongbowModel.UpperStringBone], bones[LongbowModel.LowerStringBone], upperFlash, lowerFlash);
            builder.Save();
        }

        private static Transform[] AddBones(ArtPrefabBuilder builder, out Matrix4x4[] bindPoses)
        {
            Transform[] bones = new Transform[LongbowModel.BoneCount];
            bindPoses = new Matrix4x4[LongbowModel.BoneCount];
            for (int i = 0; i < bones.Length; i++)
            {
                LongbowModel.GetRestBone(i, out Vector3 position, out Quaternion rotation);
                int parent = LongbowModel.GetParentBone(i);
                bones[i] = builder.AddPoint(GetBoneName(i), position, rotation);
                if (parent >= 0)
                {
                    bones[i].SetParent(bones[parent], true);
                }

                bindPoses[i] = Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
            }

            return bones;
        }

        private static string GetBoneName(int bone)
        {
            if (bone == LongbowModel.RootBone)
            {
                return "Skeleton";
            }

            if (bone >= LongbowModel.UpperStringBone)
            {
                return bone == LongbowModel.UpperStringBone ? "UpperString" : "LowerString";
            }

            bool isUpper = bone < LongbowModel.LowerBone;
            return (isUpper ? "Upper" : "Lower") + (bone - (isUpper ? LongbowModel.UpperBone : LongbowModel.LowerBone));
        }

        private static Transform AddTip(ArtPrefabBuilder builder, Transform[] bones, bool isUpper)
        {
            int last = (isUpper ? LongbowModel.UpperBone : LongbowModel.LowerBone) + LongbowShape.LimbBoneCount - 1;
            Transform tip = builder.AddPoint(isUpper ? "UpperTip" : "LowerTip", LongbowModel.GetStringTip(isUpper));
            tip.SetParent(bones[last], true);
            return tip;
        }

        private static Transform[] Slice(Transform[] bones, int first)
        {
            Transform[] limb = new Transform[LongbowShape.LimbBoneCount];
            System.Array.Copy(bones, first, limb, 0, limb.Length);
            return limb;
        }

        private static void WriteArrow()
        {
            using ArtPrefabBuilder builder = new ArtPrefabBuilder("Arrow");
            Vector3 tipPosition = new Vector3(0f, 0f, ArrowVisual.LengthMeters);

            // 박힌 촉을 축으로 떨도록 모양만 촉 아래에 둡니다.
            Transform pivot = builder.AddPoint("TremorPivot", tipPosition);
            Renderer model = builder.AddMesh("Model", ArrowModel.Build(), ArtMaterialKind.Shared, pivot, true);
            model.transform.localPosition = -tipPosition;
            Renderer stripes = builder.AddMesh(
                "BlockedStripes", ArrowModel.BuildBlockedStripes(), ArtMaterialKind.MarkerWorld, pivot, false, false);
            stripes.transform.localPosition = -tipPosition;

            GameObject blocked = builder.AddPoint("BlockedMarker", tipPosition).gameObject;
            MarkerVisual marker = builder.AddMarker(
                blocked, ArtMaterialKind.MarkerOverlay, MarkerModel.BuildProhibition(0.025f), null, null,
                MarkerPrefabs.Warning, Color.white, true);
            FlashVisual flash = builder.AddFlash("NockFlash", 0.06f, FlashColor, Vector3.zero);
            builder.Root.AddComponent<ArrowVisual>().Configure(
                builder.AddPoint("Nock", Vector3.zero), builder.AddPoint("ShaftCenter", tipPosition * 0.5f),
                builder.AddPoint("Tip", tipPosition), pivot, model, stripes, marker, flash,
                ArtMaterialWriter.Load(ArtMaterialKind.Shared), ArtMaterialWriter.Load(ArtMaterialKind.SharedFade));
            builder.Save();
        }

        private static void WriteQuiver()
        {
            using ArtPrefabBuilder builder = new ArtPrefabBuilder("Quiver");
            builder.AddMesh("Body", QuiverModel.BuildBody(), ArtMaterialKind.Shared, null, true);
            Renderer harness = builder.AddMesh("Harness", QuiverModel.BuildHarness(), ArtMaterialKind.Shared);

            Vector3 band = new Vector3(0f, (QuiverModel.BandTop + QuiverModel.BandBottom) * 0.5f, 0f);
            Transform bodyRing = builder.AddPoint("BodyDetachRing", band, ArtMath.Rotate(Vector3.right, 90f));
            Transform buckleRing = builder.AddPoint(
                "BuckleDetachRing", QuiverModel.BucklePosition + new Vector3(0f, 0f, 0.015f));

            GameObject collision = builder.AddPoint("Collision", Vector3.zero).gameObject;
            CapsuleCollider capsule = collision.AddComponent<CapsuleCollider>();
            capsule.radius = QuiverVisual.DiameterMeters * 0.5f;
            capsule.height = QuiverVisual.LengthMeters;
            collision.SetActive(false);

            builder.Root.AddComponent<QuiverVisual>().Configure(
                builder.AddPoint("Mouth", new Vector3(0f, QuiverVisual.LengthMeters * 0.5f, 0f)),
                builder.AddPoint("BodyGrip", band), builder.AddPoint("Buckle", QuiverModel.BucklePosition), harness,
                AddDetachRing(builder, bodyRing, 0.100f, false), AddDetachRing(builder, buckleRing, 0.050f, true), collision);
            builder.Save();
        }

        private static MarkerVisual AddDetachRing(ArtPrefabBuilder builder, Transform target, float radius, bool facesViewer)
        {
            return builder.AddMarker(
                target.gameObject, ArtMaterialKind.MarkerWorld, MarkerModel.BuildRing(radius), null, null,
                MarkerPrefabs.Guide, Color.white, facesViewer);
        }

        private static void WriteGlove(bool isLeft)
        {
            string name = isLeft ? "GloveLeft" : "GloveRight";
            using ArtPrefabBuilder builder = new ArtPrefabBuilder(name);
            Mesh mesh = ArtMeshWriter.WriteGlove(name + "_Model", isLeft);
            SkinnedMeshRenderer model = builder.AddSkinnedMesh("Model", mesh, mesh.bounds, null, new Transform[0]);
            builder.Root.AddComponent<GloveVisual>().Configure(
                model, builder.AddPoint("Palm", Mirror(GloveModel.PalmPoint, isLeft)), builder.AddPoint("GripPoint", Vector3.zero),
                builder.AddPoint("ArrowPinchPoint", Mirror(GloveModel.ArrowPinchPoint, isLeft)),
                builder.AddPoint("StringPoint", Mirror(GloveModel.StringPoint, isLeft)), isLeft);
            builder.Save();
        }

        private static Vector3 Mirror(Vector3 leftPoint, bool isLeft)
        {
            return isLeft ? leftPoint : new Vector3(-leftPoint.x, leftPoint.y, leftPoint.z);
        }

        private static void WriteBody()
        {
            using ArtPrefabBuilder builder = new ArtPrefabBuilder("HologramBody");
            Transform model = builder.AddPoint("Model", Vector3.zero);
            Renderer hologram = builder.AddMesh("Hologram", BodyModel.BuildHologram(), ArtMaterialKind.HologramBody, model);
            builder.AddMesh("Belt", BodyModel.BuildBelt(), ArtMaterialKind.Shared, model);
            builder.Root.AddComponent<HologramBodyVisual>().Configure(model, hologram, BodyColor);
            builder.Save();
        }

        private static void WriteController(bool isLeft)
        {
            using ArtPrefabBuilder builder = new ArtPrefabBuilder(isLeft ? "GhostControllerLeft" : "GhostControllerRight");
            Renderer model = builder.AddMesh(
                "Model", ControllerModel.Build(isLeft), ArtMaterialKind.HologramController, null, false, false);
            builder.Root.AddComponent<GhostControllerVisual>().Configure(model, ControllerColor);
            builder.Save();
        }
    }
}
