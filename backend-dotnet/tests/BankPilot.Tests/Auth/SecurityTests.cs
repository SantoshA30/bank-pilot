using System.Text.RegularExpressions;
using BankPilot.Auth.Security;

namespace BankPilot.Tests.Auth;

public class ApiKeyGeneratorTests
{
    private readonly ApiKeyGenerator _generator = new();

    [Fact]
    public void GeneratesPrefixedLowercaseHexKey() =>
        Assert.Matches("^bp_[0-9a-f]{32}$", _generator.Generate());

    [Fact]
    public void GeneratedKeysAreUnique() =>
        Assert.Equal(1000, Enumerable.Range(0, 1000).Select(_ => _generator.Generate()).ToHashSet().Count);
}

public class ApiKeyHasherTests
{
    private readonly ApiKeyHasher _hasher = new();

    [Fact]
    public void HashIsDeterministicSha256Hex()
    {
        const string key = "bp_3f9c1d7e5a2b4c8d9e0f1a2b3c4d5e6f";
        Assert.Equal(_hasher.Hash(key), _hasher.Hash(key));
        Assert.Matches("^[0-9a-f]{64}$", _hasher.Hash(key));
    }

    [Fact]
    public void HashMatchesKnownSha256Vector() =>
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", _hasher.Hash("abc"));

    [Fact]
    public void HashDiffersFromKeyAndBetweenKeys()
    {
        Assert.NotEqual("bp_a", _hasher.Hash("bp_a"));
        Assert.NotEqual(_hasher.Hash("bp_b"), _hasher.Hash("bp_a"));
    }
}

public class PasswordEncoderTests
{
    private readonly BCryptPasswordEncoder _encoder = new();

    [Fact]
    public void EncodesAndMatches()
    {
        string hash = _encoder.Encode("Pass@1234");
        Assert.StartsWith("$2", hash);
        Assert.True(_encoder.Matches("Pass@1234", hash));
        Assert.False(_encoder.Matches("other", hash));
    }

    [Fact]
    public void InvalidHashDoesNotMatchInsteadOfThrowing() =>
        Assert.False(_encoder.Matches("Pass@1234", "not-a-bcrypt-hash"));
}
