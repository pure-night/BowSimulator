using System;
using BowSimulator.Tests.EditMode.Core;
using System.Reflection;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using NUnit.Framework;

namespace BowSimulator.Tests.EditMode.Flight
{
    /// <summary>컴파일된 호출 지점을 검사한다. 구형 외형 원본 준비는 풀 생성자에서만 허용한다.</summary>
    public sealed class ArrowLookupTests
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        [Test]
        public void NoComponentLookupInRentExpansionRegistrationFlightOrReactivation()
        {
            var assembly = typeof(RangeArrows).Assembly;
            var types = new[]
            {
                assembly.GetType("BowSimulator.Core.RemoteGrab", true),
                assembly.GetType("BowSimulator.Projectiles.PoolManager", true),
                assembly.GetType("BowSimulator.Projectiles.RangeArrowInstance", true),
                assembly.GetType("BowSimulator.Projectiles.ArrowAimAssistVisual", true),
                assembly.GetType("BowSimulator.Projectiles.ProjectileManager", true),
                typeof(RangeArrows), typeof(RangeArrowTemplate), typeof(ArrowVisual), typeof(FlashVisual),
                typeof(MarkerVisual), typeof(ImpactEffectVisual), typeof(FieldArrowManager),
                typeof(ArrowFlightIgnoreMarker), typeof(ArrowFlightController), typeof(ArrowFlightSimulation),
                typeof(ArrowTrajectoryPredictor), typeof(UnityPhysicsSegmentCaster), typeof(ArrowSurfaceRegistry)
            };

            int preparationCalls = 0;
            int inspected = 0;
            foreach (var type in types)
            foreach (var member in type.GetMembers(Declared))
            {
                if (!(member is MethodBase method) || method.GetMethodBody() == null) continue;
                inspected++;
                foreach (var target in MethodCalls.Read(method))
                {
                    if (target.DeclaringType == typeof(RangeArrowTemplate) && target.Name == "PrepareVisual")
                    {
                        Assert.AreEqual("PoolManager", type.Name);
                        Assert.IsTrue(method.IsConstructor);
                        preparationCalls++;
                    }
                    if (type == typeof(RangeArrowTemplate) && method.Name == "PrepareVisual") continue;
                    if (target.Name.StartsWith("GetComponent", StringComparison.Ordinal) ||
                        target.Name.StartsWith("TryGetComponent", StringComparison.Ordinal))
                        Assert.Fail($"{type.Name}.{method.Name} -> {target.Name}");
                }
            }

            Assert.AreEqual(1, preparationCalls);
            TestContext.WriteLine($"Inspected {inspected} methods in {types.Length} types, lookup sites = 0");
        }
    }
}
