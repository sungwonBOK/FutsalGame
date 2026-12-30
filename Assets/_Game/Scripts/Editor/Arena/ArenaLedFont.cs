using System;
using System.Collections.Generic;

/// <summary>전광판 문구에 쓰는 5×7 점 글꼴. 필요한 글자만 있다.</summary>
public static class ArenaLedFont
{
    private static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
    {
        ['A'] = "01110 10001 10001 11111 10001 10001 10001",
        ['B'] = "11110 10001 10001 11110 10001 10001 11110",
        ['F'] = "11111 10000 10000 11110 10000 10000 10000",
        ['L'] = "10000 10000 10000 10000 10000 10000 11111",
        ['R'] = "11110 10001 10001 11110 10100 10010 10001",
        ['S'] = "01111 10000 10000 01110 00001 00001 11110",
        ['T'] = "11111 00100 00100 00100 00100 00100 00100",
        ['U'] = "10001 10001 10001 10001 10001 10001 01110",
        ['W'] = "10001 10001 10001 10101 10101 11011 10001",
        [' '] = "00000 00000 00000 00000 00000 00000 00000"
    };

    /// <summary>왼쪽 아래를 원점으로, 켜야 하는 점마다 plot을 부른다.</summary>
    public static void Write(string text, int left, int bottom, int scale, Action<int, int> plot)
    {
        foreach (char letter in text)
        {
            string[] rows = Glyphs[letter].Split(' ');
            for (int row = 0; row < 7 * scale; row++)
                for (int column = 0; column < 5 * scale; column++)
                    if (rows[6 - row / scale][column / scale] == '1')
                        plot(left + column, bottom + row);
            left += 6 * scale;
        }
    }
}
