using Microsoft.EntityFrameworkCore;
using Npgsql;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Infrastructure.DataAccess.Repositories;
using PracticumEventManagement.IntegrationTests.Fixtures;

namespace PracticumEventManagement.IntegrationTests.Repositories;

[Collection("PostgreSQL")]
public class UserRepositoryTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture;

    public UserRepositoryTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetByLoginAsync_ShouldLoadSavedUserWithoutTracking()
    {
        var user = new User("  alice  ", "test-hash", UserRole.Admin);
        await SaveUserAsync(user);

        await using var context = _fixture.CreateDbContext();
        var repository = new UserRepository(context);
        var saved = await repository.GetByLoginAsync(" alice ");

        Assert.NotNull(saved);
        Assert.Equal(user.Id, saved.Id);
        Assert.Equal("alice", saved.Login);
        Assert.Equal(user.PasswordHash, saved.PasswordHash);
        Assert.Equal(UserRole.Admin, saved.Role);
        Assert.Empty(context.ChangeTracker.Entries<User>());
    }

    [Fact]
    public async Task GetByLoginAsync_ShouldReturnNull_WhenLoginDoesNotExist()
    {
        await using var context = _fixture.CreateDbContext();
        var repository = new UserRepository(context);

        Assert.Null(await repository.GetByLoginAsync("missing"));
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldRejectDuplicateLoginInPostgreSql()
    {
        await SaveUserAsync(new User("alice", "first-hash"));

        await using var context = _fixture.CreateDbContext();
        var repository = new UserRepository(context);
        await repository.AddAsync(new User(" alice ", "second-hash", UserRole.Admin));

        var error = await Assert.ThrowsAsync<DbUpdateException>(
            () => repository.SaveChangesAsync());

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("ux_users_login", postgres.ConstraintName);
    }

    private async Task SaveUserAsync(User user)
    {
        await using var context = _fixture.CreateDbContext();
        var repository = new UserRepository(context);
        await repository.AddAsync(user);
        await repository.SaveChangesAsync();
    }
}
