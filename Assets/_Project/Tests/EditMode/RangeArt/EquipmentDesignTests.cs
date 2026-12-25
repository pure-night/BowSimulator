using System;
using BowSimulator.RangeArt;
using BowSimulator.RangeArt.Generation;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.RangeArt
{
    public sealed class EquipmentDesignTests
    {
        [Test]
        public void StringLengthStaysTheSameWhileDrawing()
        {
            float previousBend = -0.001f;
            for (float draw = 0f; draw <= LongbowShape.MaxVisualDraw; draw += 0.02f)
            {
                float bend = LongbowShape.SolveExtraBend(draw);
                float length = LongbowShape.GetStringPathLength(bend, LongbowShape.GetNockPoint(draw));
                Assert.That(length, Is.EqualTo(LongbowShape.StringLength).Within(0.003f), "당김 " + draw);
                Assert.That(bend, Is.GreaterThan(previousBend));
                previousBend = bend;
            }
        }

        [Test]
        public void LongbowMeshMatchesSpecifiedSize()
        {
            ArtMesh bow = LongbowModel.Build();
            DesignProbe.AssertValid(bow, "장궁");
            Assert.That(DesignProbe.GetBounds(bow).size.y, Is.EqualTo(LongbowShape.OverallLength).Within(0.02f));
            Assert.That(bow.Weights.Count, Is.EqualTo(bow.Vertices.Count));
            foreach (BoneWeight weight in bow.Weights)
            {
                Assert.That(weight.weight0 + weight.weight1, Is.EqualTo(1f).Within(0.001f));
                Assert.That(Mathf.Max(weight.boneIndex0, weight.boneIndex1), Is.LessThan(LongbowModel.BoneCount));
            }

            for (int i = 1; i < LongbowModel.BoneCount; i++)
            {
                Assert.That(LongbowModel.GetParentBone(i), Is.LessThan(i), "부모 뼈를 먼저 만들어야 합니다.");
            }
        }

        [Test]
        public void ArrowClearsTheGripOnBothSides()
        {
            foreach (ArrowSide side in new[] { ArrowSide.Left, ArrowSide.Right })
            {
                Vector3 rest = LongbowShape.GetRestPoint(side);
                float gap = Mathf.Abs(rest.x) - ArrowVisual.ShaftRadiusMeters - LongbowModel.GetRiserHalfWidth(rest.y);
                Assert.That(rest.y, Is.EqualTo(0.04f).Within(0.0001f));
                Assert.That(gap, Is.GreaterThan(0f), "화살대가 줌통에 파묻힙니다.");
            }
        }

        [Test]
        public void ArrowRunsFromNockToTip()
        {
            ArtMesh arrow = ArrowModel.Build();
            DesignProbe.AssertValid(arrow, "화살");
            DesignProbe.AssertValid(ArrowModel.BuildBlockedStripes(), "막힘 줄무늬");
            Bounds bounds = DesignProbe.GetBounds(arrow);
            Assert.That(bounds.max.z, Is.EqualTo(0.90f).Within(0.001f));
            Assert.That(bounds.min.z, Is.EqualTo(0f).Within(0.015f));
        }

        [Test]
        public void GlovePosesShareTopologyAndRightHandIsMirrored()
        {
            ArtMesh open = GloveModel.Build(HandPose.Open);
            Assert.That(Enum.GetValues(typeof(HandPose)).Length, Is.EqualTo(GloveVisual.PoseCount));
            foreach (HandPose pose in Enum.GetValues(typeof(HandPose)))
            {
                ArtMesh shape = GloveModel.Build(pose);
                DesignProbe.AssertValid(shape, pose.ToString());
                Assert.That(shape.Triangles, Is.EqualTo(open.Triangles), pose.ToString());
                for (int i = 0; i < open.Uvs.Count; i++)
                {
                    Assert.That(Vector2.Distance(shape.Uvs[i], open.Uvs[i]), Is.LessThan(0.02f), pose + " UV " + i);
                }
            }

            ArtMesh right = GloveModel.Build(HandPose.Open).MirrorX();
            DesignProbe.AssertValid(right, "오른손");
            open = GloveModel.Build(HandPose.Open);
            for (int i = 0; i < open.Vertices.Count; i++)
            {
                Assert.That(right.Vertices[i].x, Is.EqualTo(-open.Vertices[i].x).Within(0.00001f));
            }
        }

        [Test]
        public void QuiverMatchesSpecifiedSize()
        {
            ArtMesh body = QuiverModel.BuildBody();
            DesignProbe.AssertValid(body, "화살통");
            DesignProbe.AssertValid(QuiverModel.BuildHarness(), "끈");
            Assert.That(DesignProbe.GetBounds(body).min.y, Is.EqualTo(-0.30f).Within(0.02f));
            Assert.That(DesignProbe.GetBounds(body).size.x, Is.EqualTo(0.14f).Within(0.025f));
        }

        [Test]
        public void RemainingMeshesAreValid()
        {
            DesignProbe.AssertValid(BodyModel.BuildHologram(), "몸통");
            DesignProbe.AssertValid(BodyModel.BuildBelt(), "허리띠");
            DesignProbe.AssertValid(ControllerModel.Build(true), "왼쪽 컨트롤러");
            DesignProbe.AssertValid(ControllerModel.Build(false), "오른쪽 컨트롤러");
            DesignProbe.AssertValid(DebrisModel.BuildFiber(), "섬유");
            DesignProbe.AssertValid(DebrisModel.BuildWoodChip(), "나뭇조각");
            DesignProbe.AssertValid(DebrisModel.BuildSoilClod(), "흙");
            DesignProbe.AssertValid(DebrisModel.BuildStoneGrit(), "돌가루");
            DesignProbe.AssertValid(DebrisModel.BuildSpark(), "불꽃");
            DesignProbe.AssertValid(MarkerModel.BuildFlash(0.05f), "빛");
            DesignProbe.AssertValid(MarkerModel.BuildRing(0.05f), "고리");
            DesignProbe.AssertValid(MarkerModel.BuildProgress(0.05f), "진행 고리");
            DesignProbe.AssertValid(MarkerModel.BuildCross(0.05f), "사용 중");
            DesignProbe.AssertValid(MarkerModel.BuildProhibition(0.05f), "금지");
            DesignProbe.AssertValid(MarkerModel.BuildLock(0.05f), "자물쇠");
            DesignProbe.AssertValid(MarkerModel.BuildFootprintsDenied(0.05f), "이동 불가");
            DesignProbe.AssertValid(MarkerModel.BuildOpenHand(0.05f), "편 손");
        }
    }
}
