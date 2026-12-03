using System;

namespace TransitCapacityMultiplier
{
    // Cache only capacity, not purpose/maintenance or other prefab data.
    internal struct CapacityOverride
    {
        private int _baseline;
        private int _lastApplied;
        private int _transportType;

        public CapacityOverride(int capacity, int transportType)
        {
            _baseline = capacity;
            _lastApplied = capacity;
            _transportType = transportType;
        }

        public int Apply(int currentCapacity, int transportType, float factor)
        {
            // A prefab rebuild or another writer supplied a new base value.
            if (currentCapacity != _lastApplied || transportType != _transportType)
                _baseline = currentCapacity;

            _transportType = transportType;
            if (float.IsNaN(factor) || float.IsInfinity(factor) || factor <= 0f)
                factor = 1f;

            // Preserve non-passenger vehicle sections such as locomotives.
            _lastApplied = _baseline <= 0
                ? _baseline
                : (int)Math.Min(int.MaxValue, Math.Max(1d, Math.Floor((double)_baseline * factor)));
            return _lastApplied;
        }

        public bool TryRestore(int currentCapacity, int transportType, out int capacity)
        {
            capacity = _baseline;
            return currentCapacity == _lastApplied && transportType == _transportType;
        }
    }
}
