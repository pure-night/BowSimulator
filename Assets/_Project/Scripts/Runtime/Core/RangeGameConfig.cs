using System;
using BowSimulator.Equipment;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Locomotion;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Core
{
    public sealed class RangeGameConfig : ScriptableObject
    {
        public const int DefaultInitialArrowCount = 72;

        [SerializeField] private MovementProfile _movement;
        [SerializeField] private EquipmentProfile _equipment;
        [SerializeField] private ArrowFlightConfig _flight;
        [SerializeField] private ArrowRecoveryConfig _recovery;
        [SerializeField] private WeaponProfile _longbow;
        [SerializeField] private BowInteractionConfig _interaction;
        [SerializeField] private Material _panel;
        [SerializeField] private Material _guide;
        [SerializeField] private RangeEnvironmentProfile _environment;
        [SerializeField, Min(1)] private int _initialArrowCount = DefaultInitialArrowCount;

        public MovementProfile Movement => _movement;
        public EquipmentProfile Equipment => _equipment;
        public ArrowFlightConfig Flight => _flight;
        public ArrowRecoveryConfig Recovery => _recovery;
        public WeaponProfile Longbow => _longbow;
        public BowInteractionConfig Interaction => _interaction;
        public Material Panel => _panel;
        public Material Guide => _guide;
        public RangeEnvironmentProfile Environment => _environment;

        // 준비 용량이며 현장 회수 규칙이나 화살통 수량과 독립적이다.
        public int InitialArrowCount => _initialArrowCount;

        public void Validate()
        {
            if (!_movement) throw new InvalidOperationException(nameof(Movement));
            if (!_equipment) throw new InvalidOperationException(nameof(Equipment));
            if (!_flight) throw new InvalidOperationException(nameof(Flight));
            if (!_recovery) throw new InvalidOperationException(nameof(Recovery));
            if (!_longbow) throw new InvalidOperationException(nameof(Longbow));
            if (!_interaction) throw new InvalidOperationException(nameof(Interaction));
            if (!_panel) throw new InvalidOperationException(nameof(Panel));
            if (!_guide) throw new InvalidOperationException(nameof(Guide));
            if (!_environment) throw new InvalidOperationException(nameof(Environment));
            if (_initialArrowCount < 1) throw new InvalidOperationException(nameof(InitialArrowCount));
            _environment.Validate();
        }
    }
}
