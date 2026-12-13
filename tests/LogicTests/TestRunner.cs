using System;
using System.Collections.Generic;

namespace GeologyReservoirEngineering.Tests;

/// <summary>
/// A minimal test runner with no package dependencies, so the tests build offline with the
/// plain .NET SDK. Each test is a named action; a test fails when it throws.
/// </summary>
internal sealed class TestRunner {

    private readonly List<(string Name, Action Body)> m_tests = new();

    public void Add(string name, Action body) => m_tests.Add((name, body));

    /// <returns>The number of failed tests.</returns>
    public int RunAll() {
        int failed = 0;
        foreach ((string name, Action body) in m_tests) {
            try {
                body();
                Console.WriteLine($"PASS  {name}");
            }
            catch (Exception e) {
                failed++;
                Console.WriteLine($"FAIL  {name}: {e.GetType().Name}: {e.Message}");
            }
        }
        Console.WriteLine($"{m_tests.Count} tests, {failed} failed");
        return failed;
    }
}

internal static class Assert {

    public static void Equal<T>(T expected, T actual, string what) {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) {
            throw new Exception($"{what}: expected {expected}, got {actual}");
        }
    }

    public static void Near(double expected, double actual, double tolerance, string what) {
        if (Math.Abs(expected - actual) > tolerance) {
            throw new Exception($"{what}: expected {expected} ± {tolerance}, got {actual}");
        }
    }

    public static void Throws<TException>(Action action, string what) where TException : Exception {
        try {
            action();
        }
        catch (TException) {
            return;
        }
        throw new Exception($"{what}: expected {typeof(TException).Name}");
    }
}

internal static class Program {

    public static int Main() {
        var runner = new TestRunner();
        RechargeTests.Register(runner);
        AssociatedGasTests.Register(runner);
        DepositBalanceTests.Register(runner);
        RainRechargeTests.Register(runner);
        MachinePaintTests.Register(runner);
        return runner.RunAll() == 0 ? 0 : 1;
    }
}
