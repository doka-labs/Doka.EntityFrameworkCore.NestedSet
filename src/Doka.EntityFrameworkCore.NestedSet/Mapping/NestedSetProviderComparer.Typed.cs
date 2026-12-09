namespace Doka.EntityFrameworkCore.NestedSet.Mapping;

/// <summary>Compares model values by their provider representations during structural work.</summary>
/// <typeparam name="TValue">The mapped model value type.</typeparam>
internal sealed class NestedSetProviderComparer<TValue> : IEqualityComparer<TValue>
    where TValue : notnull
{
    private readonly ValueComparer _comparer;
    private readonly ValueConverter? _converter;
    private readonly ValueComparer<TValue>? _typedComparer;

    /// <summary>Uses the finalized conversion instead of potentially broader model equality.</summary>
    /// <param name="property">The mapped property, or null for a missing optional role.</param>
    internal NestedSetProviderComparer(
        IProperty? property
    )
    {
        _converter = property?.GetTypeMapping()
            .Converter;

        var providerType = _converter?.ProviderClrType ?? property?.ClrType ?? typeof(TValue);

        // WHY: SQL may distinguish converted values whose model type implements broader equality.
        // Native values retain a typed fast path; binary provider values need structural equality.
        _comparer = ValueComparer.CreateDefault(providerType, favorStructuralComparisons: true);

        // WHY: EF's structural byte-array comparer boxes each element. Binary values use the equivalent span
        // path in Matches, while every other native scalar retains the existing typed fast path.
        _typedComparer = _converter is null && providerType != typeof(byte[])
            ? _comparer as ValueComparer<TValue>
            : null;

        if (_converter is null
            && Nullable.GetUnderlyingType(providerType) == typeof(TValue))
        {
            // WHY: A present Parent<TKey> owns the underlying non-null key while its EF property is nullable.
            // Compare that native key directly; absent parents are handled by their separate presence flag.
            _typedComparer = (ValueComparer<TValue>)ValueComparer.CreateDefault<TValue>(
                favorStructuralComparisons: true);
        }
    }

    /// <inheritdoc />
    public bool Equals(
        TValue? first,
        TValue? second
    ) =>

        // WHY: The typed comparer comes before any reference check: ReferenceEquals requires object arguments,
        // so checking it first would box native value types in Tier0 for every tracked candidate and requested
        // tree comparison.
        _typedComparer?.Equals(first, second)

        // WHY: Matches already handles reference and null values. A single call boxes a converted value type
        // once, at the provider-converter boundary that takes object values anyway, instead of boxing it again
        // for a separate reference check here.
        ?? Matches(first, second);

    /// <inheritdoc />
    public int GetHashCode(
        TValue value
    )
    {
        if (_typedComparer is { } typed)
        {
            return typed.GetHashCode(value);
        }

        var providerValue = _converter is null
            ? value
            : _converter.ConvertToProvider(value);

        if (_comparer is ValueComparer<byte[]>
            && providerValue is byte[] bytes)
        {
            // WHY: Match Array's bounded structural hash over its last eight elements without boxing bytes;
            // hashing the complete span would add length-dependent work and change the framework hash contract.
            var hash = new HashCode();

            foreach (var element in bytes.AsSpan(Math.Max(0, bytes.Length - 8)))
            {
                hash.Add((int)element);
            }

            return hash.ToHashCode();
        }

        return _comparer.GetHashCode(providerValue!);
    }

    /// <summary>Checks one pair whose structural role is known only at runtime.</summary>
    /// <param name="first">The current model value.</param>
    /// <param name="second">The staged model value.</param>
    /// <returns>Whether both values have the same provider representation.</returns>
    internal bool Matches(
        object? first,
        object? second
    )
    {
        if (ReferenceEquals(first, second))
        {
            return true;
        }

        if (first is null
            || second is null)
        {
            return false;
        }

        var firstValue = _converter is null
            ? first
            : _converter.ConvertToProvider(first);

        var secondValue = _converter is null
            ? second
            : _converter.ConvertToProvider(second);

        if (_comparer is ValueComparer<byte[]>
            && firstValue is byte[] firstBytes
            && secondValue is byte[] secondBytes)
        {
            // WHY: The finalized binary provider mapping requires complete structural equality, not boxed
            // per-byte comparisons. Object providers and unexpected values retain the framework fallback below.
            return firstBytes
                .AsSpan()
                .SequenceEqual(secondBytes);
        }

        return _comparer.Equals(firstValue, secondValue);
    }
}
