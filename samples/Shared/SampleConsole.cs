// WHY: Every sample and the FileSystem package consumer link this file; each uses only some of these helpers, so
// usage and visibility hints of a single project do not apply to the shared file.
// ReSharper disable UnusedMember.Global
// ReSharper disable MemberCanBePrivate.Global

namespace Doka.EntityFrameworkCore.NestedSet.Samples;

/// <summary>Provides readable, cancellation-aware output without hiding domain operations.</summary>
internal static class SampleConsole
{
    /// <summary>Writes one output line using the asynchronous cancellation-aware overload.</summary>
    /// <param name="text">The line to display.</param>
    /// <param name="cancellationToken">The token canceling the awaited output.</param>
    /// <returns>A task completing when the line has been written.</returns>
    public static Task WriteLineAsync(
        string text,
        CancellationToken cancellationToken
    ) => WriteLineAsync(Console.Out, text, cancellationToken);

    /// <summary>Writes to the invocation-owned output without changing the process console.</summary>
    /// <param name="output">The writer retained by the invocation until all output has completed.</param>
    /// <param name="text">The line to display.</param>
    /// <param name="cancellationToken">The token canceling the awaited output.</param>
    /// <returns>A task completing when the line has been written.</returns>
    public static Task WriteLineAsync(
        TextWriter output,
        string text,
        CancellationToken cancellationToken
    ) => output.WriteLineAsync(text.AsMemory(), cancellationToken);

    /// <summary>Separates a selected scenario or before/after state from the preceding output.</summary>
    /// <param name="heading">The label describing the next displayed state.</param>
    /// <param name="cancellationToken">The token canceling the awaited output.</param>
    /// <returns>A task completing when the heading has been written.</returns>
    public static async Task HeadingAsync(
        string heading,
        CancellationToken cancellationToken
    )
    {
        await WriteLineAsync(string.Empty, cancellationToken);
        await WriteLineAsync(heading, cancellationToken);
    }

    /// <summary>Separates output on the writer owned by one sample invocation.</summary>
    /// <param name="output">The writer retained by the invocation until all output has completed.</param>
    /// <param name="heading">The label describing the next displayed state.</param>
    /// <param name="cancellationToken">The token canceling the awaited output.</param>
    /// <returns>A task completing when the heading has been written.</returns>
    public static async Task HeadingAsync(
        TextWriter output,
        string heading,
        CancellationToken cancellationToken
    )
    {
        await WriteLineAsync(output, string.Empty, cancellationToken);
        await WriteLineAsync(output, heading, cancellationToken);
    }

    /// <summary>Reports a precise failed sample expectation instead of a combined generic assertion.</summary>
    /// <param name="condition">Whether the documented result was observed.</param>
    /// <param name="message">The specific result that did not match.</param>
    /// <exception cref="InvalidOperationException">The result differs from the documented scenario.</exception>
    public static void Require(
        bool condition,
        string message
    )
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
