using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>사격장 전체와 착탄 파편 프리팹입니다.</summary>
    public static class RangePrefabs
    {
        public static void WriteAll()
        {
            WriteRange();
            WriteImpactEffect();
        }

        private static void WriteRange()
        {
            using ArtPrefabBuilder builder = new ArtPrefabBuilder("Range");
            ArtNode design = RangeModel.Build();
            builder.AddNodes(design);

            Transform[] caps = new Transform[RackModel.ButtonNames.Length];
            Transform[] pressPoints = new Transform[RackModel.ButtonNames.Length];
            for (int i = 0; i < caps.Length; i++)
            {
                Transform button = builder.Get(design, RackModel.ButtonNames[i]);
                caps[i] = button.Find(RackModel.ButtonCapName);
                pressPoints[i] = button.Find(RackModel.ButtonPressPointName);
            }

            RackVisual rack = builder.Get(design, RangeModel.RackName).gameObject.AddComponent<RackVisual>();
            rack.Configure(
                builder.Get(design, RackModel.BowSocketName), builder.Get(design, RackModel.QuiverSocketName), caps, pressPoints);

            Transform[] faces = new Transform[RangeLayout.Targets.Count];
            for (int i = 0; i < faces.Length; i++)
            {
                faces[i] = builder.Get(design, RangeModel.GetFaceName(i));
            }

            builder.Root.AddComponent<RangeVisual>().Configure(
                builder.Get(design, RangeModel.StartPointName), builder.Get(design, RangeModel.PerformancePointName),
                builder.Get(design, ScoreboardModel.ScreenAnchorName), faces, rack);
            builder.Save();
        }

        private static void WriteImpactEffect()
        {
            using ArtPrefabBuilder builder = new ArtPrefabBuilder("ImpactEffect");
            builder.Root.AddComponent<ImpactEffectVisual>().Configure(
                AddDebris(builder, "Fiber", DebrisModel.BuildFiber(), ArtMaterialKind.Shared, 0.6f),
                AddDebris(builder, "WoodChip", DebrisModel.BuildWoodChip(), ArtMaterialKind.Shared, 1f),
                AddDebris(builder, "SoilClod", DebrisModel.BuildSoilClod(), ArtMaterialKind.Shared, 1.2f),
                AddDebris(builder, "StoneGrit", DebrisModel.BuildStoneGrit(), ArtMaterialKind.Shared, 1f),
                AddDebris(builder, "Spark", DebrisModel.BuildSpark(), ArtMaterialKind.Spark, 0.3f));
            builder.Save();
        }

        // 조각은 코드가 내보냅니다. 여기서는 모양, 중력, 사라지는 방식만 정합니다.
        private static ParticleSystem AddDebris(
            ArtPrefabBuilder builder, string name, ArtMesh shape, ArtMaterialKind material, float gravity)
        {
            GameObject target = builder.AddPoint(name, Vector3.zero).gameObject;
            ParticleSystem system = target.AddComponent<ParticleSystem>();
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = 0.5f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.startRotation3D = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = 96;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule spawnShape = system.shape;
            spawnShape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(
                1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.9f), new Keyframe(1f, 0f)));

            ParticleSystemRenderer renderer = target.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = ArtMeshWriter.Write("ImpactEffect_" + name, shape, material == ArtMaterialKind.Shared);
            renderer.sharedMaterial = ArtMaterialWriter.Load(material);
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.enableGPUInstancing = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }
    }
}
