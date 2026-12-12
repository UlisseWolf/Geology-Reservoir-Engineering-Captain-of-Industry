using System;

namespace GeologyReservoirEngineering.Logic;

/// <summary>What an injection pump can do at its current position.</summary>
public enum InjectionPumpStatus {
    /// <summary>
    /// No deposit the pump is allowed to recharge lies under it. The pump must not run its
    /// recipe, so it consumes nothing; the game shows "Invalid placement".
    /// </summary>
    NoCompatibleDeposit,
    /// <summary>Every compatible deposit under the pump is full; the pump stops until one has room.</summary>
    AllDepositsFull,
    /// <summary>At least one compatible deposit has room: the pump may work.</summary>
    CanRecharge,
}

public static class InjectionPumpStatusLogic {

    /// <param name="compatibleDeposits">Deposits under the pump that it is allowed to recharge.</param>
    /// <param name="depositsWithRoom">How many of those are below capacity.</param>
    public static InjectionPumpStatus Evaluate(int compatibleDeposits, int depositsWithRoom) {
        if (compatibleDeposits < 0) {
            throw new ArgumentOutOfRangeException(nameof(compatibleDeposits), compatibleDeposits, "cannot be negative");
        }
        if (depositsWithRoom < 0 || depositsWithRoom > compatibleDeposits) {
            throw new ArgumentOutOfRangeException(nameof(depositsWithRoom), depositsWithRoom, "must be between 0 and compatibleDeposits");
        }

        if (compatibleDeposits == 0) {
            return InjectionPumpStatus.NoCompatibleDeposit;
        }
        return depositsWithRoom == 0 ? InjectionPumpStatus.AllDepositsFull : InjectionPumpStatus.CanRecharge;
    }
}
