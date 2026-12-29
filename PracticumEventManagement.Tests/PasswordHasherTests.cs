using Microsoft.Extensions.DependencyInjection;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Infrastructure;
using PracticumEventManagement.Infrastructure.Security;

namespace PracticumEventManagement.Tests;

public class PasswordHasherTests
{
    private const string Password = "Тестовый пароль 42!";
    private readonly IPasswordHasher _hasher = new PasswordHasher();

    [Fact]
    public void Hash_ShouldNotStorePlainText()
    {
        var hash = _hasher.Hash(Password);

        Assert.False(string.IsNullOrWhiteSpace(hash));
        Assert.NotEqual(Password, hash);
    }

    [Fact]
    public void Hash_ShouldGenerateDifferentHashesForSamePassword()
    {
        var first = _hasher.Hash(Password);
        var second = _hasher.Hash(Password);

        Assert.NotEqual(first, second);
        Assert.True(_hasher.Verify(Password, first));
        Assert.True(_hasher.Verify(Password, second));
    }

    [Fact]
    public void Verify_ShouldAcceptCorrectPasswordAcrossInstances()
    {
        var hash = _hasher.Hash(Password);

        Assert.True(new PasswordHasher().Verify(Password, hash));
    }

    [Fact]
    public void Verify_ShouldRejectWrongPassword()
    {
        var hash = _hasher.Hash(Password);

        Assert.False(_hasher.Verify("Wrong password", hash));
    }

    [Fact]
    public void Verify_ShouldPreserveSpacesInPassword()
    {
        var hash = _hasher.Hash($" {Password} ");

        Assert.False(_hasher.Verify(Password, hash));
        Assert.True(_hasher.Verify($" {Password} ", hash));
    }

    [Fact]
    public void Verify_ShouldRejectMalformedHash()
    {
        Assert.False(_hasher.Verify(Password, "invalid-base64!"));
    }

    [Fact]
    public void Hash_ShouldRejectBlankPassword()
    {
        Assert.Throws<ArgumentException>(() => _hasher.Hash("   "));
    }

    [Fact]
    public void Verify_ShouldRejectEmptyInput()
    {
        Assert.False(_hasher.Verify("", _hasher.Hash(Password)));
        Assert.False(_hasher.Verify(Password, ""));
    }

    [Fact]
    public void AddSecurityServices_ShouldRegisterPasswordHasher()
    {
        var services = new ServiceCollection();

        services.AddSecurityServices();
        using var provider = services.BuildServiceProvider();

        Assert.IsType<PasswordHasher>(provider.GetRequiredService<IPasswordHasher>());
    }
}
