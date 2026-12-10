namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Reads the expanded parameter values of a native benchmark case.</summary>
internal static class BenchmarkCaseParameters
{
    /// <summary>Reads one parameter value with its declared type.</summary>
    /// <typeparam name="T">The type of the benchmark's parameter property.</typeparam>
    /// <param name="benchmarkCase">The expanded benchmark case.</param>
    /// <param name="name">The name of the parameter property.</param>
    /// <returns>The value BenchmarkDotNet assigns to the parameter.</returns>
    /// <exception cref="InvalidOperationException">The case has no value of that type for the parameter.</exception>
    internal static T Parameter<T>(
        this BenchmarkCase benchmarkCase,
        string name
    ) => benchmarkCase.Parameters[name] is T value
        ? value
        : throw new InvalidOperationException($"Benchmark parameter {name} has no {typeof(T).Name} value.");
}
