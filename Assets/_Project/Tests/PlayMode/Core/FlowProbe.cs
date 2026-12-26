using System.Reflection;
using NUnit.Framework;

namespace BowSimulator.Tests.PlayMode.Core
{
    internal static class FlowProbe
    {
        internal static T Read<T>(object source, string name)
        {
            var field = source.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field, name);
            return (T)field.GetValue(source);
        }
    }
}
