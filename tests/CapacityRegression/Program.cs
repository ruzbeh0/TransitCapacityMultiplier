using TransitCapacityMultiplier;

int checks = 0;
void Equal(int expected, int actual, string scenario)
{
    if (actual != expected)
        throw new Exception($"{scenario}: expected {expected}, got {actual}");
    checks++;
}
void Check(bool condition, string scenario)
{
    if (!condition)
        throw new Exception(scenario);
    checks++;
}

var bus = new CapacityOverride(80, 0);
int current = bus.Apply(80, 0, 2f);
Equal(160, current, "Initial 2x capacity");
for (int i = 0; i < 100; i++)
    current = bus.Apply(current, 0, 2f);
Equal(160, current, "Repeated prefab processing does not compound");
current = bus.Apply(current, 0, 3f);
Equal(240, current, "Changing multiplier uses original capacity");
current = bus.Apply(current, 0, 1f);
Equal(80, current, "1x restores exact original capacity");

var oddCapacity = new CapacityOverride(11, 0);
Equal(5, oddCapacity.Apply(11, 0, 0.5f), "Fractional capacity rounds down");
Equal(11, oddCapacity.Apply(5, 0, 1f), "Rounding does not lose baseline");
Equal(1, oddCapacity.Apply(11, 0, 0.01f), "Positive capacity has a minimum of one");

current = bus.Apply(80, 0, 2f);
Equal(160, current, "Multiplier reapplied");
Check(!bus.TryRestore(120, 0, out _), "Disposal preserves a later capacity edit");
current = bus.Apply(120, 0, 2f);
Equal(240, current, "External capacity edit becomes the new baseline");
Check(bus.TryRestore(current, 0, out int restored), "Own output is eligible for restoration");
Equal(120, restored, "Restoration uses most recent external baseline");

// Restore before clearing the cache, then reuse a persistent prefab in a new city.
var secondCity = new CapacityOverride(restored, 0);
Equal(240, secondCity.Apply(restored, 0, 2f), "Second city with persistent prefab");
Equal(60, secondCity.Apply(30, 0, 2f), "New city/prefab initialization replaces baseline");
Equal(180, secondCity.Apply(60, 1, 3f), "Changed transport type recaptures baseline");
Check(!secondCity.TryRestore(180, 0, out _), "Old vehicle type is not restored");

var locomotive = new CapacityOverride(0, 1);
Equal(0, locomotive.Apply(0, 1, 5f), "Zero-seat section does not gain passengers");
var invalid = new CapacityOverride(40, 0);
Equal(40, invalid.Apply(40, 0, float.NaN), "Invalid stored factor defaults to 1x");
Equal(40, invalid.Apply(40, 0, float.PositiveInfinity), "Infinite factor is rejected");
Equal(40, invalid.Apply(40, 0, -1f), "Negative factor is rejected");
var large = new CapacityOverride(int.MaxValue, 0);
Equal(int.MaxValue, large.Apply(int.MaxValue, 0, 5f), "Capacity cannot overflow negative");

Console.WriteLine($"PASS: {checks} capacity regression checks.");
