using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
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
                assembly.GetType("BowSimulator.Projectiles.PoolManager", true),
                assembly.GetType("BowSimulator.Projectiles.RangeArrowInstance", true),
                assembly.GetType("BowSimulator.Projectiles.ArrowAimAssistVisual", true),
                typeof(RangeArrows), typeof(RangeArrowTemplate), typeof(ArrowVisual), typeof(FlashVisual),
                typeof(MarkerVisual), typeof(ImpactEffectVisual), typeof(FieldArrowManager),
                typeof(ArrowFlightIgnoreMarker), typeof(ArrowFlightController), typeof(ArrowFlightSimulation),
                typeof(ArrowTrajectoryPredictor), typeof(UnityPhysicsSegmentCaster), typeof(ArrowSurfaceRegistry)
            };

            var codes = new Dictionary<short, OpCode>();
            foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var code = (OpCode)field.GetValue(null);
                codes[code.Value] = code;
            }

            int preparationCalls = 0;
            int inspected = 0;
            foreach (var type in types)
            foreach (var member in type.GetMembers(Declared))
            {
                if (!(member is MethodBase method) || method.GetMethodBody() == null) continue;
                inspected++;
                foreach (var target in Calls(method, codes))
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

        private static IEnumerable<MethodBase> Calls(MethodBase method, Dictionary<short, OpCode> codes)
        {
            byte[] il = method.GetMethodBody().GetILAsByteArray();
            int offset = 0;
            while (offset < il.Length)
            {
                short key = il[offset++];
                if (key == 0xfe) key = unchecked((short)(0xfe00 | il[offset++]));
                switch (codes[key].OperandType)
                {
                    case OperandType.InlineNone:
                        break;
                    case OperandType.ShortInlineBrTarget:
                    case OperandType.ShortInlineI:
                    case OperandType.ShortInlineVar:
                        offset++;
                        break;
                    case OperandType.InlineVar:
                        offset += 2;
                        break;
                    case OperandType.InlineI8:
                    case OperandType.InlineR:
                        offset += 8;
                        break;
                    case OperandType.InlineSwitch:
                        offset += 4 + 4 * BitConverter.ToInt32(il, offset);
                        break;
                    case OperandType.InlineMethod:
                        yield return method.Module.ResolveMethod(BitConverter.ToInt32(il, offset));
                        offset += 4;
                        break;
                    default:
                        offset += 4;
                        break;
                }
            }
        }
    }
}
