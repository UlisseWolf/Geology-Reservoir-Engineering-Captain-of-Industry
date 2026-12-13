using System;
using System.Collections.Generic;
using System.Linq;
using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Tests;

/// <summary>Tests for <see cref="AssociatedGasPlanner"/>, which decides where associated gas goes.</summary>
internal static class AssociatedGasTests {

    public static void Register(TestRunner runner) {
        runner.Add("associated gas is 40% of the oil capacity, rounded down", gasIsFortyPercentFloored);
        runner.Add("no gas where gas already exists at that position", skipsExistingGas);
        runner.Add("two oil deposits at one position get one gas deposit", oneGasPerPosition);
        runner.Add("non-oil deposits get no gas", onlyOil);
        runner.Add("planning twice adds nothing the second time", idempotent);
        runner.Add("differential: planner matches the 1.5 inline loop on 2000 random maps", differentialAgainstOldLoop);
    }

    private static List<AssociatedGasPlanner.Deposit<int>> deposits(params (int position, bool oil, bool gas, int capacity)[] items)
        => items.Select(i => new AssociatedGasPlanner.Deposit<int>(i.position, i.oil, i.gas, i.capacity)).ToList();

    private static void gasIsFortyPercentFloored() {
        var plan = AssociatedGasPlanner.Plan(deposits((1, true, false, 1000), (2, true, false, 999), (3, true, false, 1)));
        Assert.Equal(3, plan.Count, "three oil deposits");
        Assert.Equal(400, plan[0].GasCapacity, "1000 -> 400");
        Assert.Equal(399, plan[1].GasCapacity, "999 -> 399.6 floored");
        Assert.Equal(0, plan[2].GasCapacity, "1 -> 0.4 floored");
    }

    private static void skipsExistingGas() {
        var plan = AssociatedGasPlanner.Plan(deposits((7, true, false, 500), (7, false, true, 200), (8, true, false, 500)));
        Assert.Equal(1, plan.Count, "only position 8 needs gas");
        Assert.Equal(8, plan[0].Position, "position");
    }

    private static void oneGasPerPosition() {
        var plan = AssociatedGasPlanner.Plan(deposits((5, true, false, 100), (5, true, false, 900)));
        Assert.Equal(1, plan.Count, "one gas deposit");
        Assert.Equal(40, plan[0].GasCapacity, "the first oil deposit sets the capacity, as in 1.5");
    }

    private static void onlyOil() {
        Assert.Equal(0, AssociatedGasPlanner.Plan(deposits((1, false, false, 1000), (2, false, true, 1000))).Count, "nothing to add");
    }

    private static void idempotent() {
        var map = deposits((1, true, false, 1000), (2, true, false, 300));
        foreach (var added in AssociatedGasPlanner.Plan(map)) {
            map.Add(new AssociatedGasPlanner.Deposit<int>(added.Position, false, true, added.GasCapacity));
        }
        Assert.Equal(0, AssociatedGasPlanner.Plan(map).Count, "second plan");
    }

    /// <summary>
    /// The loop NaturalGasMapPatch ran in 1.5.x and earlier, rewritten with plain types: for each oil
    /// deposit, skip it if gas already sits at its position or was just planned there, else
    /// plan (int)(capacity * 0.4f). AGENTS.md section 4.4.
    /// </summary>
    private static List<(int Position, int GasCapacity, int OilIndex)> oldLoop(List<AssociatedGasPlanner.Deposit<int>> map) {
        const float GAS_CAPACITY_FRACTION = 0.4f;
        var additions = new List<(int Position, int GasCapacity, int OilIndex)>();
        for (int index = 0; index < map.Count; index++) {
            var resource = map[index];
            if (!resource.IsCrudeOil) {
                continue;
            }
            bool alreadyHasGas = map.Any(r => r.IsNaturalGas && r.Position == resource.Position)
                || additions.Any(r => r.Position == resource.Position);
            if (alreadyHasGas) {
                continue;
            }
            // The old code took the radius from this same oil deposit; OilIndex stands for it.
            additions.Add((resource.Position, (int)(resource.ConfiguredCapacity * GAS_CAPACITY_FRACTION), index));
        }
        return additions;
    }

    private static void differentialAgainstOldLoop() {
        var random = new Random(20261212);
        int mismatches = 0;
        for (int map = 0; map < 2000; map++) {
            var items = new List<AssociatedGasPlanner.Deposit<int>>();
            int count = random.Next(0, 12);
            for (int i = 0; i < count; i++) {
                int kind = random.Next(3);
                items.Add(new AssociatedGasPlanner.Deposit<int>(random.Next(0, 6), kind == 0, kind == 1, random.Next(0, 2_000_000)));
            }
            var expected = oldLoop(items);
            var actual = AssociatedGasPlanner.Plan(items).Select(p => (p.Position, p.GasCapacity, p.OilDepositIndex)).ToList();
            if (!expected.SequenceEqual(actual)) {
                mismatches++;
            }
        }
        Assert.Equal(0, mismatches, "maps where the planner differs from the 1.5 loop");
    }
}
