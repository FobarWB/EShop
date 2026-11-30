using EShop.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EShop.Messaging.Tests.Integration;

// The tests act with the services' rights (#86): DDL must be refused, or they would not catch code that needs it.
public class ApplicationRoleTests
{
    private readonly MessagingDatabase _database;
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public ApplicationRoleTests(MessagingDatabase database)
    {
        _database = database;
    }

    [Theory]
    [InlineData("CREATE TABLE denied (id int)")]
    [InlineData("DROP TABLE outbox_messages")]
    [InlineData("CREATE TEMP TABLE denied (id int)")]
    public async Task CreateContext_Ddl_IsRefused(string ddl)
    {
        // A server from ConnectionStrings__EShopTests keeps its own role, the owner of the test database.
        Assert.SkipWhen(
            Environment.GetEnvironmentVariable(
                TestDatabase<MessagingTestDbContext>.OverrideVariable
            )
                is not null,
            "Runs on the test container only"
        );
        await using var db = _database.CreateContext();

        var error = await Should.ThrowAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync(ddl, _cancellationToken)
        );

        error.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }
}
