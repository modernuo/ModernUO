using System;
using Server.Accounting;
using Server.Accounting.Security;
using Xunit;

namespace Server.Tests.Accounting.Security;

public class PasswordProtectionTest
{
    private const string plainPassword = "hello-good-sir";

    [Theory]
    [InlineData(typeof(Argon2PasswordProtection), null)]
    [InlineData(typeof(PBKDF2PasswordProtection), null)]
    [InlineData(typeof(HashAlgorithmPasswordProtection), "MD5")]
    [InlineData(typeof(HashAlgorithmPasswordProtection), "SHA1")]
    [InlineData(typeof(HashAlgorithmPasswordProtection), "SHA2")]
    public void TestValidates(Type protectionType, string algorithmType)
    {
        IPasswordProtection passwordProtection;
        if (protectionType == typeof(HashAlgorithmPasswordProtection))
        {
            passwordProtection = algorithmType switch
            {
                "SHA1" => HashAlgorithmPasswordProtection.SHA1Instance,
                "SHA2" => HashAlgorithmPasswordProtection.SHA2Instance,
                _      => HashAlgorithmPasswordProtection.MD5Instance,
            };
        }
        else
        {
            passwordProtection = Activator.CreateInstance(protectionType) as IPasswordProtection;
        }

        if (passwordProtection == null)
        {
            Assert.Fail($"{protectionType.Name} is not an IPasswordProtection.");
        }

        var encryptedPassword = passwordProtection.EncryptPassword(plainPassword);

        Assert.True(passwordProtection.ValidatePassword(encryptedPassword, plainPassword));
    }

    [Theory]
    [InlineData(typeof(Argon2PasswordProtection), null)]
    [InlineData(typeof(PBKDF2PasswordProtection), null)]
    [InlineData(typeof(HashAlgorithmPasswordProtection), "MD5")]
    [InlineData(typeof(HashAlgorithmPasswordProtection), "SHA1")]
    [InlineData(typeof(HashAlgorithmPasswordProtection), "SHA2")]
    public void TestPasswordDoesNotValidate(Type protectionType, string algorithmType)
    {
        IPasswordProtection passwordProtection;
        if (protectionType == typeof(HashAlgorithmPasswordProtection))
        {
            passwordProtection = algorithmType switch
            {
                "SHA1" => HashAlgorithmPasswordProtection.SHA1Instance,
                "SHA2" => HashAlgorithmPasswordProtection.SHA2Instance,
                _      => HashAlgorithmPasswordProtection.MD5Instance,
            };
        }
        else
        {
            passwordProtection = Activator.CreateInstance(protectionType) as IPasswordProtection;
        }

        if (passwordProtection == null)
        {
            Assert.Fail($"{protectionType.Name} is not an IPasswordProtection.");
        }

        var encryptedPassword = passwordProtection.EncryptPassword(plainPassword);

        Assert.False(passwordProtection.ValidatePassword(encryptedPassword, "Not the same password"));
    }

    /// <summary>
    /// Literal digests of <see cref="plainPassword"/>, so the stored format cannot drift: these
    /// strings are what every account database already holds, and an encoding change would lock out
    /// every SHA and MD5 account on the shard at once.
    /// </summary>
    [Theory]
    [InlineData("MD5", "52284053181040AC90DBDE74A0E7FF5E")]
    [InlineData("SHA1", "9AC635509803AAE2D8312BA1879289259A50C5F0")]
    [InlineData(
        "SHA2",
        "5A727BFF8F8E08A24BDF6B0CD5065F30A1F8E0060B857BB8AFD6955BE0ACBC489DA63F19B8F4CF08D73DE4069CF4B" +
        "29D94B353F31513B2FB2D9382EFE15AE975"
    )]
    public void HashAlgorithm_StoredFormatIsStable(string algorithmType, string expected)
    {
        var protection = algorithmType switch
        {
            "SHA1" => HashAlgorithmPasswordProtection.SHA1Instance,
            "SHA2" => HashAlgorithmPasswordProtection.SHA2Instance,
            _      => HashAlgorithmPasswordProtection.MD5Instance,
        };

        Assert.Equal(expected, protection.EncryptPassword(plainPassword));
        Assert.True(protection.ValidatePassword(expected, plainPassword));
    }

    // A stored value that is not this protector's exact hex encoding is a mismatch, not an exception
    [Theory]
    [InlineData("")]
    [InlineData("52284053181040AC90DBDE74A0E7FF")]
    [InlineData("52284053181040AC90DBDE74A0E7FF5E00")]
    [InlineData("ZZ284053181040AC90DBDE74A0E7FF5E")]
    public void HashAlgorithm_RejectsMalformedStoredValue(string stored)
    {
        Assert.False(HashAlgorithmPasswordProtection.MD5Instance.ValidatePassword(stored, plainPassword));
    }

    [Fact]
    public void PBKDF2_RejectsMalformedStoredValue()
    {
        var protection = PBKDF2PasswordProtection.Instance;
        var stored = protection.EncryptPassword(plainPassword);

        Assert.False(protection.ValidatePassword("", plainPassword));
        Assert.False(protection.ValidatePassword(stored[..^2], plainPassword));
        Assert.False(protection.ValidatePassword(stored + "00", plainPassword));
        Assert.False(protection.ValidatePassword("ZZ" + stored[2..], plainPassword));

        // Iteration count is the leading little-endian ushort; zero would make Pbkdf2 throw
        Assert.False(protection.ValidatePassword("0000" + stored[4..], plainPassword));
    }

    // The shipping default before this change, as a literal so it cannot drift with the configured
    // defaults. Password: "hunter2".
    private const string LegacyArgon2iHash =
        "$argon2i$v=19$m=8192,t=3,p=1$LD1XJz7P3wQmIJ+Tu6ScgA$NO5hBABsHQ172C5nDO2X4gWnB4jDef3x6WhLdVE2LFw";

    [Fact]
    public void Argon2_ValidatesLegacyArgon2iHash()
    {
        Assert.True(Argon2PasswordProtection.Instance.ValidatePassword(LegacyArgon2iHash, "hunter2"));
        Assert.False(Argon2PasswordProtection.Instance.ValidatePassword(LegacyArgon2iHash, "wrong"));
    }

    private const string SaltAndDigest = "LD1XJz7P3wQmIJ+Tu6ScgA$NO5hBABsHQ172C5nDO2X4gWnB4jDef3x6WhLdVE2LFw";

    [Fact]
    public void Argon2_NeedsRehash_IsFalseForCurrentParameters()
    {
        var hash = Argon2TestParameters.CurrentPrefix + SaltAndDigest;

        Assert.False(Argon2PasswordProtection.Instance.NeedsRehash(hash));
    }

    // Each case differs from the configured parameters in exactly one field, so the test holds
    // whatever cost a shard configures.
    [Theory]
    [InlineData("type")]
    [InlineData("memory")]
    [InlineData("time")]
    [InlineData("parallelism")]
    public void Argon2_NeedsRehash_ComparesTypeAndCost(string staleField)
    {
        var type = Argon2TestParameters.Type;
        var memory = Argon2TestParameters.Memory;
        var time = Argon2TestParameters.Time;
        var parallelism = Argon2TestParameters.Parallelism;
        var otherType = type == "argon2id" ? "argon2i" : "argon2id";

        (type, memory, time, parallelism) = staleField switch
        {
            "type"   => (otherType, memory, time, parallelism),
            "memory" => (type, memory * 2, time, parallelism),
            "time"   => (type, memory, time + 1, parallelism),
            _        => (type, memory, time, parallelism + 1)
        };

        var hash = Argon2TestParameters.BuildPrefix(type, memory, time, parallelism) + SaltAndDigest;

        Assert.True(Argon2PasswordProtection.Instance.NeedsRehash(hash));
    }

    [Fact]
    public void Argon2_NeedsRehash_IsTrueForLegacyShippingDefault()
    {
        Assert.True(Argon2PasswordProtection.Instance.NeedsRehash(LegacyArgon2iHash));
    }

    // Digest and salt lengths are decoded base64 sizes rather than parameter-list entries, so they
    // need their own literals. Current type and cost throughout; only a length differs.
    [Theory]
    // 16-byte digest: 22 base64 chars instead of the 43 a 32-byte digest encodes to.
    [InlineData("LD1XJz7P3wQmIJ+Tu6ScgA$NO5hBABsHQ172C5nDO2X4g")]
    // 8-byte salt: 11 base64 chars instead of the 22 a 16-byte salt encodes to.
    [InlineData("LD1XJz7P3wQ$NO5hBABsHQ172C5nDO2X4gWnB4jDef3x6WhLdVE2LFw")]
    public void Argon2_NeedsRehash_ComparesSaltAndDigestLengths(string saltAndDigest)
    {
        Assert.True(Argon2PasswordProtection.Instance.NeedsRehash(Argon2TestParameters.CurrentPrefix + saltAndDigest));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    public void Argon2_NeedsRehash_IsTrueForUnparseableHashes(string hash)
    {
        Assert.True(Argon2PasswordProtection.Instance.NeedsRehash(hash));
    }
}
