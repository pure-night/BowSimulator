#if UNITY_INCLUDE_TESTS
using UnityEngine;

namespace BowSimulator.Flight
{
    public interface ID5FlightObserver
    {
        void OnExternalRootPoseApplied(ArrowFlightController controller, Vector3 rootWorldPosition, Quaternion rootWorldRotation);
        void OnLaunchEnter(ArrowFlightController controller, in ArrowLaunchParams launchParams);
        void OnLaunchComplete(ArrowFlightController controller, in ArrowLaunchParams launchParams);
        void OnAutoUpdateEnter(ArrowFlightController controller, float deltaTime, bool isFlying, bool isManualStepping);
        void OnAutoUpdateExit(ArrowFlightController controller, float deltaTime, bool isFlyingBeforeStep);
        void OnStepFlightEnter(ArrowFlightController controller, float deltaTime);
        void OnPhysicsFixedStep(
            ArrowFlightController controller,
            int stepIndex,
            float stepSeconds,
            Vector3 prevTipPosition,
            Vector3 currentTipPosition,
            Vector3 currentVelocity,
            float simulatedTime,
            float remainingAccumulator);
        void OnInterpolatedPoseApplied(
            ArrowFlightController controller,
            Vector3 interpolatedTipPosition,
            Vector3 interpolatedForward,
            float alpha,
            float simulatedTime);
        void OnStepFlightExit(ArrowFlightController controller, float deltaTime);
    }
}
#endif
