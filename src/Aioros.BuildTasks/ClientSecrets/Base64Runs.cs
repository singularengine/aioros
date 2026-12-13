using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// The printable text hidden in a text's base64 runs, as gitleaks decodes base64 to look for secrets in it: every run, of
/// any length, is decoded once, quartet by quartet and without allocating per character, and each stretch of at least 24
/// printable bytes is handed over in pieces of at most 64 KB that overlap by 4 KB, so a secret is found wherever it sits in
/// a run, past binary bytes or past the first 64 KB, with the memory held bounded.
/// </summary>
internal static class Base64Runs
{
    private const int Shortest = 24;

    private const int Piece = 65536;

    private const int Kept = 4096;

    private static readonly byte[] Digits = Alphabet();

    private static readonly bool[] Printables = [.. Enumerable.Range(0, 256).Select(value => value is >= 32 and < 127 or '\t' or '\r' or '\n')];

    /// <summary>Whether a character belongs to the standard or the URL-safe base64 alphabet.</summary>
    public static bool IsDigit(char character) => character < 128 && Digits[character] != 0xFF;

    /// <summary>
    /// The printable stretches decoded from the runs that start before <paramref name="limit"/>, with the index each starts
    /// at; <paramref name="phase"/> is the number of run characters before the text, modulo 4, so a run carried over from an
    /// earlier chunk is decoded on its own quartets.
    /// </summary>
    public static List<(int Index, string Text)> Decoded(string text, int limit, int phase)
    {
        var stretch = new Stretch(limit);
        var index = 0;
        while (index < limit)
        {
            if (!IsDigit(text[index]))
            {
                index++;
                continue;
            }

            var end = index;
            while (end < text.Length && IsDigit(text[end]))
            {
                end++;
            }

            var from = index == 0 ? (4 - phase) % 4 : index;
            if (end - from >= 32)
            {
                Decode(text, from, end, stretch);
            }

            index = end;
        }

        return stretch.Found;
    }

    /// <summary>
    /// Decodes a run, sampling one quartet in seven while no stretch is open: a stretch of 24 printable bytes holds seven
    /// whole printable quartets in a row, so a sample that is not one rules out the six before it, and a sample that is
    /// one is walked back to where its stretch starts, each character being read at most twice.
    /// </summary>
    private static void Decode(string text, int from, int end, Stretch stretch)
    {
        var pending = 0;
        var start = 0;
        var floor = from;
        var until = from;
        var quartet = from;
        while (quartet + 4 <= end)
        {
            if (pending == 0 && quartet >= until)
            {
                if (!Whole(Bits(text, quartet)))
                {
                    quartet += 28;
                    continue;
                }

                until = quartet + 4;
                quartet = Back(text, quartet, floor);
            }

            var bits = Bits(text, quartet);
            var number = (quartet - from) / 4 * 3;
            Step(text, from, number, bits >> 16, stretch, ref pending, ref start);
            Step(text, from, number + 1, (bits >> 8) & 0xFF, stretch, ref pending, ref start);
            Step(text, from, number + 2, bits & 0xFF, stretch, ref pending, ref start);
            quartet += 4;
            floor = quartet;
        }

        if (pending == Shortest)
        {
            stretch.End();
        }
    }

    private static bool Whole(int bits) => Printables[bits >> 16] && Printables[(bits >> 8) & 0xFF] && Printables[bits & 0xFF];

    private static int Back(string text, int quartet, int floor)
    {
        while (quartet - 4 >= floor && Whole(Bits(text, quartet - 4)))
        {
            quartet -= 4;
        }

        return quartet - 4 >= floor ? quartet - 4 : quartet;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Step(string text, int from, int number, int value, Stretch stretch, ref int pending, ref int start)
    {
        if (!Printables[value])
        {
            if (pending == Shortest)
            {
                stretch.End();
            }

            pending = 0;
            return;
        }

        if (pending == Shortest)
        {
            stretch.Append(from + (number / 3 * 4), (char)value);
            return;
        }

        if (pending++ == 0)
        {
            start = number;
        }

        if (pending == Shortest)
        {
            stretch.Begin(from + (start / 3 * 4) + (start % 3), Head(text, from, start));
        }
    }

    private static int Bits(string text, int quartet) =>
        (Digits[text[quartet]] << 18) | (Digits[text[quartet + 1]] << 12) | (Digits[text[quartet + 2]] << 6) | Digits[text[quartet + 3]];

    private static char[] Head(string text, int from, int start)
    {
        var head = new char[Shortest];
        for (var index = 0; index < Shortest; index++)
        {
            var number = start + index;
            head[index] = (char)((Bits(text, from + (number / 3 * 4)) >> (16 - (number % 3 * 8))) & 0xFF);
        }

        return head;
    }

    /// <summary>The printable stretch being decoded, at least 24 bytes long, handed over when a byte that is not printable ends it or when it fills a piece.</summary>
    private sealed class Stretch(int limit)
    {
        private readonly StringBuilder _text = new();

        private int _at;

        public List<(int Index, string Text)> Found { get; } = [];

        public void Begin(int at, char[] head)
        {
            _at = at;
            _text.Clear().Append(head);
        }

        public void Append(int at, char value)
        {
            _text.Append(value);
            if (_text.Length == Piece)
            {
                Hand();
                _text.Remove(0, Piece - Kept);
                _at = at - (Kept / 3 * 4);
            }
        }

        public void End() => Hand();

        private void Hand()
        {
            if (_at < limit)
            {
                Found.Add((_at, _text.ToString()));
            }
        }
    }

    private static byte[] Alphabet()
    {
        var digits = Enumerable.Repeat((byte)0xFF, 128).ToArray();
        const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        for (var index = 0; index < Letters.Length; index++)
        {
            digits[Letters[index]] = (byte)index;
        }

        digits['+'] = digits['-'] = 62;
        digits['/'] = digits['_'] = 63;
        return digits;
    }
}
