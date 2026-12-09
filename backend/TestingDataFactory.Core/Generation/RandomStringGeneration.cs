using System.Numerics;
using TestingDataFactory.Core.Specifications.Model;

namespace TestingDataFactory.Core.Generation;

internal static class RandomStringGeneration
{
    private const int DefaultLength = 12;
    private const string Alphabet = "0123456789abcdef";
    internal const int MaxLength = 4096;

    internal static (int Min, int Max) Bounds(FieldDefinition field)
    {
        var min = field.MinLength ?? Math.Min(DefaultLength, field.MaxLength ?? DefaultLength);
        var max = Math.Min(MaxLength, field.MaxLength ?? Math.Max(DefaultLength, min));
        return (min, max);
    }

    internal static BigInteger BlockSize(int length) => BigInteger.One << (4 * length);

    internal static BigInteger Capacity((int Min, int Max) bounds) =>
        (BlockSize(bounds.Max + 1) - BlockSize(bounds.Min)) / (Alphabet.Length - 1);

    internal static string Create(Random random, (int Min, int Max) bounds) =>
        string.Create(random.Next(bounds.Min, bounds.Max + 1), random,
            static (characters, source) => source.GetItems(Alphabet.AsSpan(), characters));

    internal static string FromOrdinal(BigInteger ordinal, BigInteger firstBlockSize)
    {
        // Перечисляем строки по длине. Для каждой длины L доступно 16^L значений.
        var length = (int)((ordinal * (Alphabet.Length - 1) + firstBlockSize).GetBitLength() - 1) / 4;
        if (length == 0) return string.Empty;

        var firstOrdinal = (BlockSize(length) - firstBlockSize) / (Alphabet.Length - 1);
        var bytes = (ordinal - firstOrdinal).ToByteArray(isUnsigned: true, isBigEndian: true);
        var digits = Convert.ToHexStringLower(bytes);
        return digits.Length >= length ? digits[^length..] : digits.PadLeft(length, '0');
    }
}
