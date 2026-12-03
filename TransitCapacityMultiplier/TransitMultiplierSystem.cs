using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Prefabs;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace TransitCapacityMultiplier
{
    public partial class TransitMultiplierSystem : GameSystemBase
    {
        private readonly Dictionary<Entity, CapacityOverride> _capacities = new Dictionary<Entity, CapacityOverride>();
        private readonly List<Entity> _removedPrefabs = new List<Entity>();
        private EntityQuery _query;
        private bool _loaded;
        private bool _refreshRequested = true;

        protected override void OnCreate()
        {
            base.OnCreate();
            _query = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadWrite<PublicTransportVehicleData>(),
                    ComponentType.ReadOnly<PrefabData>()
                },
                None = new[] { ComponentType.ReadOnly<Deleted>() }
            });
            RequireForUpdate(_query);
        }

        public void RequestRefresh()
        {
            _refreshRequested = true;
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            // Prefab entities can survive a city change. Undo our own capacity
            // before discarding its baseline, or the next load could multiply it twice.
            RestoreCapacities();
            _loaded = false;
            base.OnGamePreload(purpose, mode);
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            _loaded = mode.IsGameOrEditor();
            RequestRefresh();
            if (_loaded)
                ApplyCapacities();
        }

        protected override void OnUpdate()
        {
            if (_loaded && Mod.m_Setting != null)
                ApplyCapacities();
        }

        private void ApplyCapacities()
        {
            var settings = Mod.m_Setting;
            if (settings == null)
                return;

            // PrefabUpdate also runs while paused. Watch changes instead of
            // rewriting every prefab on every frame.
            if (_refreshRequested)
                _query.ResetFilter();
            else
                _query.SetChangedVersionFilter(ComponentType.ReadWrite<PublicTransportVehicleData>());

            using (var transports = _query.ToEntityArray(Allocator.Temp))
            {
                foreach (var entity in transports)
                {
                    var data = EntityManager.GetComponentData<PublicTransportVehicleData>(entity);
                    if (!TryGetFactor(settings, data.m_TransportType, out var factor))
                    {
                        _capacities.Remove(entity);
                        continue;
                    }

                    if (!_capacities.TryGetValue(entity, out var capacity))
                        capacity = new CapacityOverride(data.m_PassengerCapacity, (int)data.m_TransportType);

                    int updatedCapacity = capacity.Apply(data.m_PassengerCapacity, (int)data.m_TransportType, factor);
                    _capacities[entity] = capacity;
                    if (updatedCapacity != data.m_PassengerCapacity)
                    {
                        // Read the current struct and change only the field we own.
                        data.m_PassengerCapacity = updatedCapacity;
                        EntityManager.SetComponentData(entity, data);
                    }
                }
            }

            if (_refreshRequested)
            {
                _removedPrefabs.Clear();
                foreach (var entry in _capacities)
                {
                    if (!EntityManager.Exists(entry.Key) || !EntityManager.HasComponent<PublicTransportVehicleData>(entry.Key))
                        _removedPrefabs.Add(entry.Key);
                }
                foreach (var entity in _removedPrefabs)
                    _capacities.Remove(entity);
                _removedPrefabs.Clear();
            }
            _refreshRequested = false;
        }

        public void RestoreCapacities()
        {
            foreach (var entry in _capacities)
            {
                if (!EntityManager.Exists(entry.Key) || !EntityManager.HasComponent<PublicTransportVehicleData>(entry.Key))
                    continue;

                var data = EntityManager.GetComponentData<PublicTransportVehicleData>(entry.Key);
                // Preserve any capacity edit another mod made after ours.
                if (entry.Value.TryRestore(data.m_PassengerCapacity, (int)data.m_TransportType, out var originalCapacity)
                    && originalCapacity != data.m_PassengerCapacity)
                {
                    data.m_PassengerCapacity = originalCapacity;
                    EntityManager.SetComponentData(entry.Key, data);
                }
            }
            _capacities.Clear();
            RequestRefresh();
        }

        private static bool TryGetFactor(Setting settings, TransportType type, out float factor)
        {
            switch (type)
            {
                case TransportType.Bus: factor = settings.BusSlider; return true;
                case TransportType.Taxi: factor = settings.TaxiSlider; return true;
                case TransportType.Subway: factor = settings.SubwaySlider; return true;
                case TransportType.Tram: factor = settings.TramSlider; return true;
                case TransportType.Train: factor = settings.TrainSlider; return true;
                case TransportType.Airplane: factor = settings.AirplaneSlider; return true;
                case TransportType.Ship: factor = settings.ShipSlider; return true;
                default: factor = 1f; return false;
            }
        }
    }
}
