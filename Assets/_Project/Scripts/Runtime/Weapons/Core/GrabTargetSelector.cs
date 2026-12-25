using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.Weapons
{
    public static class GrabTargetSelector
    {
        public static int GetPriorityRank(GrabCandidateKind kind)
        {
            switch (kind)
            {
                case GrabCandidateKind.OppositeBowGrip:
                case GrabCandidateKind.OppositeBowString:
                    return 1;
                case GrabCandidateKind.WornQuiverArrow:
                    return 2;
                case GrabCandidateKind.WornBow:
                case GrabCandidateKind.WornQuiver:
                    return 3;
                case GrabCandidateKind.EmbeddedArrow:
                case GrabCandidateKind.DroppedArrow:
                    return 4;
                case GrabCandidateKind.GroundBow:
                case GrabCandidateKind.GroundQuiver:
                    return 5;
                default:
                    return int.MaxValue;
            }
        }

        public static bool TrySelectBestCandidate(
            Vector3 handPosition,
            IReadOnlyList<GrabCandidate> candidates,
            bool allowBowHandoff,
            bool allowStringGrab,
            bool allowWornQuiverRemove,
            BowInteractionConfig config,
            out GrabCandidate selected,
            out float selectedDistance)
        {
            selected = default;
            selectedDistance = float.MaxValue;
            if (candidates == null || candidates.Count == 0)
            {
                return false;
            }

            int bestRank = int.MaxValue;
            bool hasBest = false;

            for (int i = 0; i < candidates.Count; i++)
            {
                GrabCandidate candidate = candidates[i];
                if (candidate.Kind == GrabCandidateKind.None || !candidate.IsWithinRange)
                {
                    continue;
                }

                if (candidate.Kind == GrabCandidateKind.OppositeBowGrip && !allowBowHandoff)
                {
                    continue;
                }

                if (candidate.Kind == GrabCandidateKind.OppositeBowString && !allowStringGrab)
                {
                    continue;
                }

                if (candidate.Kind == GrabCandidateKind.WornQuiver && !allowWornQuiverRemove)
                {
                    continue;
                }

                float distance = Vector3.Distance(handPosition, candidate.CenterPosition);
                if (!IsWithinConfiguredRange(candidate.Kind, distance, config))
                {
                    continue;
                }

                int rank = GetPriorityRank(candidate.Kind);
                if (!hasBest || rank < bestRank || (rank == bestRank && distance < selectedDistance))
                {
                    hasBest = true;
                    bestRank = rank;
                    selectedDistance = distance;
                    selected = candidate;
                }
            }

            return hasBest;
        }

        public static bool IsWithinConfiguredRange(
            GrabCandidateKind kind,
            float distanceMeters,
            BowInteractionConfig config)
        {
            switch (kind)
            {
                case GrabCandidateKind.OppositeBowGrip:
                    return distanceMeters <= config.BowHandoffRangeMeters;
                case GrabCandidateKind.OppositeBowString:
                    return distanceMeters <= config.StringGrabRangeMeters;
                case GrabCandidateKind.EmbeddedArrow:
                case GrabCandidateKind.DroppedArrow:
                    return distanceMeters <= config.ArrowGrabRangeMeters;
                case GrabCandidateKind.GroundBow:
                    return distanceMeters <= config.GroundBowGrabRangeMeters;
                case GrabCandidateKind.GroundQuiver:
                    return distanceMeters <= config.GroundQuiverGrabRangeMeters;
                case GrabCandidateKind.WornQuiverArrow:
                case GrabCandidateKind.WornBow:
                case GrabCandidateKind.WornQuiver:
                    // Volume/box checks are evaluated by the caller and passed via IsWithinRange.
                    return true;
                default:
                    return false;
            }
        }
    }
}
