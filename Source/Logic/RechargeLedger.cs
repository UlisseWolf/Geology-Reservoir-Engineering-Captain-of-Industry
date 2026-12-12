using System;
using System.Collections.Generic;

namespace GeologyReservoirEngineering.Logic;

/// <summary>
/// Keeps the recharge bookkeeping for every deposit: how much fractional progress each one has,
/// and which ones were already credited in the current tick.
///
/// <typeparamref name="TKey"/> identifies one deposit. The game side uses the deposit's position
/// together with its resource type, because a crude oil deposit and its associated Natural Gas
/// deposit share the same position: keyed by position alone (as before 1.6.0) the two competed
/// for a single credit per tick, and the pump processed second never recharged anything.
///
/// Call <see cref="BeginTick"/> once per simulation tick, then <see cref="Credit"/> once for each
/// working pump and deposit it can recharge.
/// </summary>
public sealed class RechargeLedger<TKey> where TKey : notnull {

    /// <summary>Progress not yet flushed as whole units, in units of 1/TicksPerWindow of the deposit's rate.</summary>
    private readonly Dictionary<TKey, long> m_pendingTicksWorth = new();

    private readonly HashSet<TKey> m_creditedThisTick = new();

    private bool m_tickStarted;

    public void BeginTick() {
        m_creditedThisTick.Clear();
        m_tickStarted = true;
    }

    /// <summary>
    /// Credits one tick of work to the deposit, unless it was already credited this tick.
    /// </summary>
    /// <returns>The whole units to add to the deposit now (often 0 for slow rates).</returns>
    public int Credit(TKey deposit, RechargeRate rate) {
        if (!m_tickStarted) {
            throw new InvalidOperationException("BeginTick must be called before Credit.");
        }
        if (!m_creditedThisTick.Add(deposit)) {
            return 0;
        }

        m_pendingTicksWorth.TryGetValue(deposit, out long pending);
        pending += rate.UnitsPerWindow;

        long wholeUnits = pending / rate.TicksPerWindow;
        pending -= wholeUnits * rate.TicksPerWindow;
        m_pendingTicksWorth[deposit] = pending;
        return (int)wholeUnits;
    }
}
