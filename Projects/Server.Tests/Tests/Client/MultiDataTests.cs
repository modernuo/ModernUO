using System;
using System.Buffers.Binary;
using Xunit;

namespace Server.Tests.Client;

public class MultiDataTests
{
    [Theory]
    [InlineData(0x000, TileFlag.Background)]
    [InlineData(0x100, TileFlag.Background)]
    [InlineData(0x001, TileFlag.None)]
    [InlineData(0x101, TileFlag.None)]
    public void UOPLowFlagByteHidesComponent(ushort flagValue, TileFlag expected) =>
        Assert.Equal(expected, MultiData.UOPComponentFlags(flagValue));

    [Theory]
    [InlineData(1u, 0u, TileFlag.Background)]
    [InlineData(1u, 1u, TileFlag.Background)]
    [InlineData(0u, 0u, TileFlag.None)]
    [InlineData(0u, 1u, TileFlag.None)]
    public void PostHSMulSecondWordIsNotAFlag(uint flags, uint second, TileFlag expected)
    {
        var record = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(8), flags);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(12), second);

        Assert.Equal(expected, MultiData.MulComponentFlags(record));
    }
}
