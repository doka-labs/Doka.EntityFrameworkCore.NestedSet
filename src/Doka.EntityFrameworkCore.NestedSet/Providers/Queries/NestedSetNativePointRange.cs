namespace Doka.EntityFrameworkCore.NestedSet.Providers;

/// <summary>Marks a native closed point interval without requiring CLR ordering operators.</summary>
/// <typeparam name="TValue">The exact translated operand type, including converted identities.</typeparam>
internal static class NestedSetNativePointRange<TValue>
{
    /// <summary>Retains a closed SQL interval around one native mapped point.</summary>
    /// <param name="value">The mapped candidate column.</param>
    /// <param name="point">The source-derived point using the column's mapping.</param>
    /// <returns>The database comparison result after translation.</returns>
    internal static bool Contains(

        // WHY: The relational plugin translates this marker from its call; the operands exist only in SQL.
        // ReSharper disable once UnusedParameter.Global
        TValue value,

        // WHY: Like the first operand, this one is read from the translated call and never in the CLR.
        // ReSharper disable once UnusedParameter.Global
        TValue point
    ) => throw new InvalidOperationException("Native point ranges are supported only in translated queries.");
}
