using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Foundation
{
    public sealed class CollisionQueryTests
    {
        [UnityTest]
        public IEnumerator TipSegmentDetectsOneCentimeterBoardAtSixtyMetersPerSecond()
        {
            var board = new GameObject("Test board");
            try
            {
                var start = new Vector3(0f, 100f, 0f);
                board.transform.position = start + Vector3.forward * 0.15f;
                var surface = board.AddComponent<BoxCollider>();
                surface.size = new Vector3(0.6f, 0.6f, 0.01f);
                yield return new WaitForFixedUpdate();

                const float segmentLength = 60f * 0.005f;
                Assert.That(Physics.Raycast(start, Vector3.forward, out var hit, segmentLength), Is.True);
                Assert.That(hit.collider, Is.SameAs(surface));
                Assert.That(hit.distance, Is.EqualTo(0.145f).Within(0.0001f));
                Assert.That(Vector3.Dot(hit.normal, Vector3.back), Is.GreaterThan(0.999f));
            }
            finally
            {
                Object.Destroy(board);
            }
        }
    }
}
