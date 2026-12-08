using System.Runtime.CompilerServices;

// WHY: The sample tests call the same entry method as Main, in the test process.
[assembly: InternalsVisibleTo("Doka.EntityFrameworkCore.NestedSet.Samples.Tests")]
