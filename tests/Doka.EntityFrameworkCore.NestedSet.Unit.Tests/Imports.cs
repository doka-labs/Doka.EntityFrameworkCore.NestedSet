extern alias UserGroupsSample;
global using System;
global using System.Collections.Generic;
global using System.Data;
global using System.Diagnostics;
global using System.Diagnostics.Metrics;
global using System.IO;
global using System.Linq;
global using System.Reflection;
global using System.Reflection.Emit;
global using System.Threading;
global using System.Threading.Tasks;
global using Doka.EntityFrameworkCore.MySql;
global using Doka.EntityFrameworkCore.NestedSet.Execution;
global using Doka.EntityFrameworkCore.NestedSet.Features.BulkImport;
global using Doka.EntityFrameworkCore.NestedSet.Features.Maintenance;
global using Doka.EntityFrameworkCore.NestedSet.Features.Ordering;
global using Doka.EntityFrameworkCore.NestedSet.Mapping;
global using Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;
global using Doka.EntityFrameworkCore.NestedSet.Shared.Structural;
global using Doka.EntityFrameworkCore.NestedSet.Storage;
global using Doka.EntityFrameworkCore.NestedSet.Testing;
global using Doka.NestedSet;
global using JetBrains.Annotations;
global using Microsoft.Data.Sqlite;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore.ChangeTracking;
global using Microsoft.EntityFrameworkCore.Infrastructure;
global using Microsoft.EntityFrameworkCore.Metadata;
global using Microsoft.EntityFrameworkCore.Metadata.Builders;
global using Microsoft.EntityFrameworkCore.Migrations;
global using Microsoft.Extensions.DependencyInjection;
global using MySqlConnector;
global using Xunit;
global using Xunit.Sdk;
global using Xunit.v3;

// WHY: Each standalone sample links the same internal setup source. Select one actual sample assembly
// explicitly so tests exercise its binary without copying setup code or introducing ambiguous types.
global using SampleCommand = UserGroupsSample::Doka.EntityFrameworkCore.NestedSet.Samples.SampleCommand;
global using SampleDatabase = UserGroupsSample::Doka.EntityFrameworkCore.NestedSet.Samples.SampleDatabase;
global using SampleDatabaseConfiguration =
    UserGroupsSample::Doka.EntityFrameworkCore.NestedSet.Samples.SampleDatabaseConfiguration;
global using SampleProvider = UserGroupsSample::Doka.EntityFrameworkCore.NestedSet.Samples.SampleProvider;
