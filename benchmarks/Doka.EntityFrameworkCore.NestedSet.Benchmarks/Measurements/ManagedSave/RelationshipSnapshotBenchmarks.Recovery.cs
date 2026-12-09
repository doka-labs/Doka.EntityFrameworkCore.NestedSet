using Doka.EntityFrameworkCore.NestedSet.Tests;
using ProbeOwner = Doka.EntityFrameworkCore.NestedSet.Tests.HierarchyChangeDetectionModel.ProbeOwner;
using RollbackContext = Doka.EntityFrameworkCore.NestedSet.Tests.UnchangedForeignKeyRollbackModel.RollbackContext;
using RollbackNode = Doka.EntityFrameworkCore.NestedSet.Tests.UnchangedForeignKeyRollbackModel.RollbackNode;
using RollbackOwner = Doka.EntityFrameworkCore.NestedSet.Tests.UnchangedForeignKeyRollbackModel.RollbackOwner;
using SnapshotContext = Doka.EntityFrameworkCore.NestedSet.Tests.HierarchyChangeDetectionModel.SnapshotContext;

namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

public partial class RelationshipSnapshotBenchmarks
{
    /// <summary>Preserves Added hierarchy and Modified ordinary-owner inputs without relationship proof.</summary>
    private void PrepareSkippedWrites(
        SnapshotContext context
    )
    {
        if (Case.Hierarchy)
        {
            context.AddRange(
                Enumerable
                    .Range(1, Case.Nodes)
                    .Select(HierarchyChangeDetectionModel.CreateNode));
        }
        else
        {
            var owners = Enumerable
                .Range(1, Case.Nodes)
                .Select(id => new ProbeOwner { Id = id })
                .ToArray();

            context.AttachRange(owners.AsEnumerable());

            foreach (var owner in owners)
            {
                context
                    .Entry(owner)
                    .Property(value => value.Payload)
                    .CurrentValue = "written payload";
            }
        }

        _entries = context
            .GetService<IUpdateAdapterFactory>()
            .Create()
            .Entries
            .ToArray();
    }

    /// <summary>Stages the exact native round-trip or supplemental accepted write before recovery.</summary>
    private void PrepareRecovery()
    {
        _rollbackOwner = ManagedSaveContextOwner<RollbackContext>.Create(
            static options => new RollbackContext(options),
            true);

        var context = _rollbackOwner.Context;
        _owner = new RollbackOwner { Id = 2 };
        _transient = new RollbackOwner { Id = 1 };
        _members = Enumerable
            .Range(1, Case.Nodes)
            .Select(id => new RollbackNode
            {
                Id = id,
                OwnerId = _owner.Id,
                Owner = _owner,
            })
            .ToArray();

        _owner.Nodes.AddRange(_members);
        context.AttachRange(_owner, _transient);
        _node = _members[Case.Nodes / 2];
        var entry = context.Entry(_node);
        _ownerEntry = Entry(context, _owner);
        _navigation = entry.Metadata.FindNavigation(nameof(RollbackNode.Owner))!.Inverse!;
        _entries = context
            .GetService<IUpdateAdapterFactory>()
            .Create()
            .Entries
            .ToArray();

        if (Case.Operation == "NativeRestore")
        {
            foreach (var candidate in _entries)
            {
                NestedSetRelationshipSnapshot.Capture(context, candidate, ref _relationships);
            }

            _relationships!.CaptureParentNavigations();
            _owner.Nodes.Add(_node);
            entry.Property(value => value.OwnerId)
                .CurrentValue = _transient.Id;

            entry.Property(value => value.OwnerId)
                .CurrentValue = _owner.Id;

            entry.Property(value => value.OwnerId)
                .IsModified = false;

            _expectedOrder = _owner.Nodes.ToArray();
            _relationships.PrepareRestore();
        }
        else
        {
            _node.Name = "Pending name";
            entry.Property(value => value.Name)
                .IsModified = true;

            _expectedOrder = _owner.Nodes.ToArray();
            _snapshot = NestedSetTrackerSnapshot.Capture(context, [Entry(context, _node)]);
            entry.Property(value => value.OwnerId)
                .CurrentValue = _transient.Id;

            _node.OwnerId = _owner.Id;
            entry.Property(value => value.OwnerId)
                .IsModified = true;

            _owner.Nodes.Add(_node);
            _snapshot.RecordPersistedAddition(_ownerEntry, _navigation, _node);
            NestedSetInsertionContract.Instance.AddCollectionSnapshot(_ownerEntry, _navigation, _node);
        }
    }

    /// <summary>Checks the independent ordered CLR and reference-set native recovery contracts.</summary>
    private void ValidateRecovery()
    {
        var context = _rollbackOwner!.Context;
        var entry = context.Entry(_node!);
        var native = (ISet<object>)_ownerEntry!.GetRelationshipSnapshotValue(_navigation!)!;

        if (_result is null
            || !_owner!.Nodes.SequenceEqual(_expectedOrder, ReferenceEqualityComparer.Instance)
            || !native.SetEquals(_members)
            || _node!.OwnerId != _owner.Id
            || !ReferenceEquals(_node.Owner, _owner)
            || entry.Property(value => value.OwnerId)
                .IsModified
            || _transient!.Nodes.Count != 0
            || (Case.Operation == "SupplementalRestore"
                && !entry.Property(value => value.Name)
                    .IsModified))
        {
            throw new InvalidOperationException(
                "Relationship recovery did not preserve the original endpoint contract.");
        }
    }
}
