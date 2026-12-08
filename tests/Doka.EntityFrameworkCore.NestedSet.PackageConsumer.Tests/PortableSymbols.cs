namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Checks that a packed Portable PDB belongs to the packed assembly.</summary>
/// <remarks>
/// WHY: A symbol server finds a PDB by the CodeView identity of the assembly; a debugger accepts it only when the
/// deterministic checksum in the assembly matches the PDB bytes. Both are read from metadata without loading the
/// assembly.
/// </remarks>
internal static class PortableSymbols
{
    /// <summary>Lists every way the symbols deviate from the assembly.</summary>
    /// <param name="assembly">The bytes of the packed assembly.</param>
    /// <param name="pdb">The bytes of the packed Portable PDB.</param>
    /// <param name="packageId">The package ID, which is also the assembly name.</param>
    /// <returns>One entry per violation; empty when the symbols match.</returns>
    internal static IReadOnlyList<string> FindViolations(
        byte[] assembly,
        byte[] pdb,
        string packageId
    )
    {
        List<string> violations = [];
        using var assemblyStream = new MemoryStream(assembly, writable: false);
        using var peReader = new PEReader(assemblyStream);
        var reader = peReader.GetMetadataReader();

        if (reader.GetString(
                reader.GetAssemblyDefinition()
                    .Name)
            != packageId)
        {
            violations.Add("the assembly name differs from the package ID");
        }

        var entries = peReader.ReadDebugDirectory();
        var codeViews = entries
            .Where(static entry => entry is { Type: DebugDirectoryEntryType.CodeView, IsPortableCodeView: true })
            .ToArray();

        var checksums = entries
            .Where(static entry => entry.Type == DebugDirectoryEntryType.PdbChecksum)
            .ToArray();

        if (codeViews.Length != 1
            || checksums.Length != 1)
        {
            violations.Add("the assembly must contain one Portable CodeView identity and one PDB checksum");

            return violations;
        }

        var codeView = peReader.ReadCodeViewDebugDirectoryData(codeViews[0]);
        var checksum = peReader.ReadPdbChecksumDebugDirectoryData(checksums[0]);

        if (Path.GetFileName(codeView.Path.Replace('\\', '/')) != packageId + ".pdb"
            || !StringComparer.OrdinalIgnoreCase.Equals(checksum.AlgorithmName, "SHA256"))
        {
            violations.Add("the assembly names other symbols or another checksum algorithm");

            return violations;
        }

        using var provider = MetadataReaderProvider.FromPortablePdbImage(pdb.ToImmutableArray());
        var header = provider.GetMetadataReader()
            .DebugMetadataHeader;

        if (header is null
            || new BlobContentId(header.Id).Guid != codeView.Guid)
        {
            violations.Add("the Portable PDB identity differs from the assembly's CodeView identity");

            return violations;
        }

        // WHY: The deterministic checksum hashes the PDB with its own 20-byte content ID cleared.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(pdb.AsSpan(0, header.IdStartOffset));
        hash.AppendData(new byte[header.Id.Length]);
        hash.AppendData(pdb.AsSpan(header.IdStartOffset + header.Id.Length));

        if (!hash
            .GetHashAndReset()
            .AsSpan()
            .SequenceEqual(checksum.Checksum.AsSpan()))
        {
            violations.Add("the Portable PDB checksum does not match the assembly");
        }

        return violations;
    }
}
