using System;
using BowSimulator.RangeArt;
using BowSimulator.VR;
using UnityEngine;

namespace BowSimulator.Core
{
    public interface ISpawnManager : IDisposable
    {
        RangeVisual SpawnEnvironment(RangeEnvironmentProfile environment);
        RangeRigTemplate SpawnRig(Transform startPoint);
        T Spawn<T>(T prefab, Transform parent) where T : Component;
    }
}
