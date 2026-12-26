using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace BowSimulator.Tests.EditMode.Core
{
    internal static class MethodCalls
    {
        public static IEnumerable<MethodBase> Read(MethodBase method)
        {
            var codes = new Dictionary<short, OpCode>();
            foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var code = (OpCode)field.GetValue(null);
                codes[code.Value] = code;
            }

            return Calls(method, codes);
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
