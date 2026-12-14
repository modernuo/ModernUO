using System;

namespace Server.Tests
{
    public static class AssertThat
    {
        // TODO: Swap actual and expected to match Assert
        public static void Equal(ReadOnlySpan<byte> actual, ReadOnlySpan<byte> expected) =>
            Xunit.Assert.True(
                expected.SequenceEqual(actual),
                $"Expected does not match actual.\nExpected:\t{ToDelimitedHex(expected)}\nActual:\t\t{ToDelimitedHex(actual)}"
            );

        private static string ToDelimitedHex(ReadOnlySpan<byte> bytes)
        {
            var hex = Convert.ToHexString(bytes);
            var parts = new string[bytes.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                parts[i] = hex.Substring(i * 2, 2);
            }

            return $"[{string.Join(", ", parts)}]";
        }
    }
}
