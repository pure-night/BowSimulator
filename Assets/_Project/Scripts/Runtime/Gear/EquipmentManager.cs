using System.Collections.Generic;
using BowSimulator.Equipment;
using BowSimulator.Flight;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Gear
{
    internal sealed class EquipmentManager : IEquipmentManager
    {
        private readonly HologramBodyVisual _body;
        private readonly Transform _eyes;
        private readonly QuiverVisual _quiver;
        public BodySlots Slots { get; }
        public RangeGear Gear { get; }

        public EquipmentManager(RangeVisual range, LongbowVisual bow, QuiverVisual quiver,
            HologramBodyVisual body, Transform eyes, EquipmentProfile profile, WeaponExecutionSession session,
            Material line, ArrowSurfaceRegistry surfaces)
        {
            _body = body;
            _eyes = eyes;
            _quiver = quiver;
            Slots = new BodySlots(profile);
            Gear = new RangeGear(range, bow, quiver, Slots, profile, session, line, surfaces);
            quiver.SetViewer(eyes);
        }

        public void Follow(in WeaponFrameInput frame, float turn)
        {
            Slots.Follow(frame.HeadCenterPosition, _eyes.position.y, _eyes.forward, frame.DeltaTime, turn);
            _body.SetPose(frame.HeadCenterPosition, Slots.Rotation.eulerAngles.y, 0, _eyes.position.y);
        }

        public void SetBodyOpacity(float opacity) => _body.SetOpacity(opacity);
        public string Recall(RecallButton button) => Gear.Recall(button == RecallButton.Bow);
        public void Prepare(HandSide side, ref HandFrameInput input, List<GrabCandidate> candidates) =>
            Gear.Prepare(side, ref input, candidates);
        public void Apply(in WeaponFrameOutput frame, float deltaTime) => Gear.Apply(in frame, deltaTime);

        public void Dispose()
        {
            if (_quiver) _quiver.SetViewer(null);
            Gear.Dispose();
        }
    }
}
