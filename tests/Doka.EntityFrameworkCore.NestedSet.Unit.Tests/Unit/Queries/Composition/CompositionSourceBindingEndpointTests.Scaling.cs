using System.Collections;
using System.Linq.Expressions;
using Doka.EntityFrameworkCore.NestedSet.Features.Queries;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class CompositionSourceBindingEndpointTests
{
    /// <summary>
    /// Repeated lexical references retain linear-sized metadata work instead of expanding their logical bag.
    /// </summary>
    /// <param name="depth">The number of nested statement-local source definitions.</param>
    [Theory]
    [InlineData(12)]
    [InlineData(24)]
    [InlineData(48)]
    public void Require_SharedSourceDag_RetainsExactMapping(
        int depth
    )
    {
        // Arrange
        var boundary = new CompositionIoBoundary();
        using var context = CompositionGuardContext.Create(boundary, boundary.Commands);
        IQueryable<CompositionGuardNode>
            nodes = context.Set<CompositionGuardNode>(CompositionGuardContext.FirstMapping);

        var query = nodes;

        // WHY: Each iteration binds the previous query twice to grow graph depth without copying its shared inputs.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < depth; index++)
        {
            query = Bind(query, selected => selected.Concat(selected));
        }

        var mapping = context.Model.FindEntityType(CompositionGuardContext.FirstMapping)!;

        // Act
        var actual = NestedSetQueryEndpoint.Require(query, node => node, mapping, nodes.Expression, "node", s_binding);

        // Assert
        Assert.Same(mapping, actual.EntityType);
        Assert.True(actual.IsVisible);
        Assert.Equal(0, boundary.ConnectionStarts);
        Assert.Equal(0, boundary.Commands.Created);
    }

    /// <summary>Equivalent member paths through different lambda parameters do not expand a shared input.</summary>
    /// <param name="projected">Whether a member path, rather than the whole row, identifies the endpoint.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Require_IndependentIdentitySelectors_ShareTheLexicalResolution(
        bool projected
    )
    {
        // Arrange
        var boundary = new CompositionIoBoundary();
        using var context = CompositionGuardContext.Create(boundary, boundary.Commands);
        IQueryable<CompositionGuardNode>
            nodes = context.Set<CompositionGuardNode>(CompositionGuardContext.FirstMapping);

        var query = nodes.Select(node => new { Node = node });

        // WHY: Build each layer from the previous lexical source to exercise shared endpoint resolution at depth.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < 24; index++)
        {
            query = projected
                ? Bind(
                    query,
                    selected => selected
                        .Select(x => new { x.Node })
                        .Concat(selected.Select(y => new { y.Node })))
                : Bind(
                    query,
                    selected => selected
                        .Select(x => x)
                        .Concat(selected.Select(y => y)));
        }

        var mapping = context.Model.FindEntityType(CompositionGuardContext.FirstMapping)!;

        // Act
        var actual = NestedSetQueryEndpoint.Require(
            query,
            row => row.Node,
            mapping,
            nodes.Expression,
            "node",
            s_binding);

        // Assert
        Assert.Same(mapping, actual.EntityType);
        Assert.True(actual.IsVisible);
        Assert.Equal(0, boundary.ConnectionStarts);
        Assert.Equal(0, boundary.Commands.Created);
    }

    /// <summary>Alternating endpoint members of one mapping remain separately memoized and resolve to it.</summary>
    [Fact]
    public void Require_AlternatingEndpointPathsOfOneMapping_ResolveTheMapping()
    {
        // Arrange
        var boundary = new CompositionIoBoundary();
        using var context = CompositionGuardContext.Create(boundary, boundary.Commands);
        IQueryable<CompositionGuardNode>
            first = context.Set<CompositionGuardNode>(CompositionGuardContext.FirstMapping);

        var query = AlternatingEndpoints(first, first);
        var mapping = context.Model.FindEntityType(CompositionGuardContext.FirstMapping)!;

        // Act
        var result = NestedSetQueryEndpoint.Require(
            query,
            row => row.Upper,
            mapping,
            first.Expression,
            "node",
            s_binding);

        // Assert
        Assert.Same(mapping, result.EntityType);
        Assert.Equal(0, boundary.ConnectionStarts);
        Assert.Equal(0, boundary.Commands.Created);
    }

    /// <summary>An alternating endpoint of an independently named hierarchy cannot borrow the other mapping.</summary>
    [Fact]
    public void Require_AlternatingEndpointPathsOfForeignMapping_AreRejected()
    {
        // Arrange
        var boundary = new CompositionIoBoundary();
        using var context = CompositionGuardContext.Create(boundary, boundary.Commands);
        IQueryable<CompositionGuardNode>
            first = context.Set<CompositionGuardNode>(CompositionGuardContext.FirstMapping);

        var second = context.Set<CompositionGuardNode>(CompositionGuardContext.SecondMapping);
        var query = AlternatingEndpoints(first, second);
        var mapping = context.Model.FindEntityType(CompositionGuardContext.FirstMapping)!;

        // Act
        var error = Record.Exception(() => NestedSetQueryEndpoint.Require(
            query,
            row => row.Upper,
            mapping,
            first.Expression,
            "node",
            s_binding));

        // Assert
        Assert.IsType<ArgumentException>(error);
        Assert.Equal(0, boundary.ConnectionStarts);
        Assert.Equal(0, boundary.Commands.Created);
    }

    /// <summary>Joins both endpoint sources and swaps their slots at each of twenty-four bound layers.</summary>
    /// <param name="first">The source of the upper endpoint.</param>
    /// <param name="second">The source of the lower endpoint.</param>
    /// <returns>The layered query whose endpoint slots alternate.</returns>
    private static IQueryable<CompositionGuardRow> AlternatingEndpoints(
        IQueryable<CompositionGuardNode> first,
        IQueryable<CompositionGuardNode> second
    )
    {
        var query = first.Join(
            second,
            left => left.Id,
            right => right.Id,
            (left, right) => new CompositionGuardRow
            {
                Upper = left,
                Lower = right,
            });

        // WHY: Alternate the endpoint slots at each layer so resolution must retain their exact mapping identities.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < 24; index++)
        {
            query = Bind(
                query,
                selected => selected
                    .Select(row => new CompositionGuardRow
                    {
                        Upper = row.Lower,
                        Lower = row.Upper,
                    })
                    .Concat(selected.Select(row => row)));
        }

        return query;
    }

    /// <summary>A mutable captured query still resolves each occurrence and cannot borrow a cached mapping.</summary>
    /// <param name="throughObjectField">
    /// Whether the captured field hides the query behind its declared object type.
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Require_MutableQueryCapture_DoesNotReuseAnEarlierMapping(
        bool throughObjectField
    )
    {
        // Arrange
        var boundary = new CompositionIoBoundary();
        using var context = CompositionGuardContext.Create(boundary, boundary.Commands);
        IQueryable<CompositionGuardNode>
            first = context.Set<CompositionGuardNode>(CompositionGuardContext.FirstMapping);

        IQueryable<CompositionGuardNode> second =
            context.Set<CompositionGuardNode>(CompositionGuardContext.SecondMapping);

        var changing = new ChangingQuery(first, second);
        var expression = throughObjectField
            ? Expression.Convert(
                Expression.Field(
                    Expression.Constant(new ObjectQueryCapture(changing)),
                    nameof(ObjectQueryCapture.Query)),
                typeof(IQueryable<CompositionGuardNode>))
            : (Expression)Expression.Constant(changing, typeof(IQueryable<CompositionGuardNode>));

        var captured = first.Provider.CreateQuery<CompositionGuardNode>(expression);

        var query = Bind(captured, selected => selected.Concat(selected));
        var mapping = context.Model.FindEntityType(CompositionGuardContext.FirstMapping)!;

        // Act
        var error = Record.Exception(() => NestedSetQueryEndpoint.Require(
            query,
            node => node,
            mapping,
            first.Expression,
            "node",
            s_binding));

        // Assert
        Assert.IsType<ArgumentException>(error);
        Assert.Equal(2, changing.Reads);
        Assert.Equal(0, boundary.ConnectionStarts);
        Assert.Equal(0, boundary.Commands.Created);
    }

    /// <summary>Ordinary captured object payloads preserve bounded shared-source endpoint work.</summary>
    [Fact]
    public void Require_StableObjectPayload_RetainsSharedSourceReuse()
    {
        // Arrange
        var boundary = new CompositionIoBoundary();
        using var context = CompositionGuardContext.Create(boundary, boundary.Commands);
        IQueryable<CompositionGuardNode>
            nodes = context.Set<CompositionGuardNode>(CompositionGuardContext.FirstMapping);

        var payload = new object();
        var query = nodes.Select(node => new
        {
            Node = node,
            Payload = payload,
        });

        // WHY: Reuse the prior query and payload at each layer to exercise stable shared-source identity.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < 16; index++)
        {
            query = Bind(
                query,
                selected => selected
                    .Select(x => new
                    {
                        x.Node,
                        x.Payload,
                    })
                    .Concat(
                        selected.Select(y => new
                        {
                            y.Node,
                            y.Payload,
                        })));
        }

        var mapping = context.Model.FindEntityType(CompositionGuardContext.FirstMapping)!;

        // Act
        var actual = NestedSetQueryEndpoint.Require(
            query,
            row => row.Node,
            mapping,
            nodes.Expression,
            "node",
            s_binding);

        // Assert
        Assert.Same(mapping, actual.EntityType);
        Assert.True(actual.IsVisible);
        Assert.Equal(0, boundary.ConnectionStarts);
        Assert.Equal(0, boundary.Commands.Created);
    }

    /// <summary>Hides a captured query's runtime identity behind an ordinary object-valued field.</summary>
    private sealed class ObjectQueryCapture
    {
        /// <summary>Retains an opaque static capture for serialized cases in this test class.</summary>
        public static object? StaticQuery;

        /// <summary>Retains the caller's query without exposing IQueryable in the field's declared type.</summary>
        public readonly object Query;

        /// <summary>Initializes the test probe with its explicit dependencies.</summary>
        public ObjectQueryCapture(
            object query
        )
        {
            Query = query;
        }

        /// <summary>Gets the number of application getter invocations during metadata inspection.</summary>
        internal int GetterReads { get; private set; }

        /// <summary>Exposes an opaque query without allowing the endpoint guard to execute this getter.</summary>
        public object QueryProperty
        {
            get
            {
                GetterReads++;

                return Query;
            }
        }
    }

    /// <summary>Exposes application-owned expression metadata that deliberately changes between references.</summary>
    private sealed class ChangingQuery : IQueryable<CompositionGuardNode>
    {
        private readonly IQueryable<CompositionGuardNode> _first;
        private readonly IQueryable<CompositionGuardNode> _second;

        /// <summary>Initializes the test probe with its explicit dependencies.</summary>
        public ChangingQuery(
            IQueryable<CompositionGuardNode> first,
            IQueryable<CompositionGuardNode> second
        )
        {
            _first = first;
            _second = second;
        }

        internal int Reads { get; private set; }

        /// <inheritdoc />
        public Type ElementType => typeof(CompositionGuardNode);

        /// <inheritdoc />
        public IQueryProvider Provider => _first.Provider;

        /// <inheritdoc />
        public Expression Expression => ++Reads == 1
            ? _first.Expression
            : _second.Expression;

        /// <inheritdoc />
        public IEnumerator<CompositionGuardNode> GetEnumerator()
            => throw new InvalidOperationException("Endpoint provenance must not enumerate a captured query.");

        /// <inheritdoc />
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
