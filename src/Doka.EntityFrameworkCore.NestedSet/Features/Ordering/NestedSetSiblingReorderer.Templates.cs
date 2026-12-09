namespace Doka.EntityFrameworkCore.NestedSet.Features.Ordering;

internal sealed partial class NestedSetSiblingReorderer<TEntity, TKey, TTreeId, TScope>
    where TEntity : class
    where TKey : notnull
    where TTreeId : notnull
    where TScope : notnull
{
    /// <summary>Returns the cached mark or restore template for one batch size.</summary>
    private string Template(
        int count,
        bool mark
    )
    {
        if (!_templates.TryGetValue((count, mark), out var sql))
        {
            sql = mark
                ? CreateMarkTemplate(count)
                : CreateTemplate(count);

            _templates.Add((count, mark), sql);
        }

        return sql;
    }

    /// <summary>Marks only changed source intervals, without touching unchanged trees between them.</summary>
    private string CreateMarkTemplate(
        int count
    )
    {
        var left = _batch.Column(_store.Map.Left);
        var right = _batch.Column(_store.Map.Right);
        var filter = new string[count];

        for (var index = 0; index < count; index++)
        {
            var suffix = index.ToString(CultureInfo.InvariantCulture);
            filter[index] = $"({right} BETWEEN {_batch.Parameter("a" + suffix)} AND {_batch.Parameter("b" + suffix)})";
        }

        return $"UPDATE {_batch.Table} SET {left} = {left} + {_batch.Parameter("m")}, "
            + $"{right} = {right} + {_batch.Parameter("m")}"
            + $" WHERE {_batch.IdentityPredicate}"
            + $" AND {right} BETWEEN {_batch.Parameter("low")} AND {_batch.Parameter("high")}"
            + $" AND ({string.Join(" OR ", filter)})";
    }

    /// <summary>Builds flat CASE expressions with the stable right boundary assigned last.</summary>
    private string CreateTemplate(
        int count
    )
    {
        var left = _batch.Column(_store.Map.Left);
        var right = _batch.Column(_store.Map.Right);
        var position = _batch.Column(_store.Map.Position);
        var delta = new StringBuilder("CASE");
        var positions = new StringBuilder($"CASE {right}");
        var filter = new StringBuilder();
        for (var index = 0; index < count; index++)
        {
            var suffix = index.ToString(CultureInfo.InvariantCulture);
            var last = _batch.Parameter("b" + suffix);
            var contains = $"{right} BETWEEN {_batch.Parameter("a" + suffix)} AND {last}";
            delta.Append(CultureInfo.InvariantCulture, $" WHEN {contains} THEN {_batch.Parameter("d" + suffix)}");
            positions.Append(CultureInfo.InvariantCulture, $" WHEN {last} THEN {_batch.Parameter("p" + suffix)}");

            if (index > 0)
            {
                filter.Append(" OR ");
            }

            filter
                .Append('(')
                .Append(contains)
                .Append(')');
        }

        delta.Append(" ELSE 0 END");
        positions.Append(CultureInfo.InvariantCulture, $" ELSE {position} END");

        // WHY: MySQL evaluates setters in order. Every condition reads the staged Right discriminator; updating it
        // last allows one command per batch while preserving the staged coordinate for every CASE expression.
        return $"UPDATE {_batch.Table} SET {position} = {positions}, "
            + $"{left} = {left} - {_batch.Parameter("m")} + {delta}, "
            + $"{right} = {right} - {_batch.Parameter("m")} + {delta}"
            + $" WHERE {_batch.IdentityPredicate}"
            + $" AND {right} BETWEEN {_batch.Parameter("low")} AND {_batch.Parameter("high")}"
            + $" AND ({filter})";
    }
}
