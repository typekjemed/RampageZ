using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ZombieSurvival
{
    /// <summary>
    /// Tiny built-in 5x7 bitmap font drawn with rectangles, so the HUD
    /// works without a SpriteFont / content pipeline.
    /// </summary>
    public static class PixelFont
    {
        static readonly Dictionary<char, int[]> Glyphs = new Dictionary<char, int[]>();

        static PixelFont()
        {
            Add('A', "01110 10001 10001 11111 10001 10001 10001");
            Add('B', "11110 10001 10001 11110 10001 10001 11110");
            Add('C', "01110 10001 10000 10000 10000 10001 01110");
            Add('D', "11110 10001 10001 10001 10001 10001 11110");
            Add('E', "11111 10000 10000 11110 10000 10000 11111");
            Add('F', "11111 10000 10000 11110 10000 10000 10000");
            Add('G', "01110 10001 10000 10111 10001 10001 01111");
            Add('H', "10001 10001 10001 11111 10001 10001 10001");
            Add('I', "01110 00100 00100 00100 00100 00100 01110");
            Add('J', "00111 00010 00010 00010 00010 10010 01100");
            Add('K', "10001 10010 10100 11000 10100 10010 10001");
            Add('L', "10000 10000 10000 10000 10000 10000 11111");
            Add('M', "10001 11011 10101 10101 10001 10001 10001");
            Add('N', "10001 11001 10101 10011 10001 10001 10001");
            Add('O', "01110 10001 10001 10001 10001 10001 01110");
            Add('P', "11110 10001 10001 11110 10000 10000 10000");
            Add('Q', "01110 10001 10001 10001 10101 10010 01101");
            Add('R', "11110 10001 10001 11110 10100 10010 10001");
            Add('S', "01111 10000 10000 01110 00001 00001 11110");
            Add('T', "11111 00100 00100 00100 00100 00100 00100");
            Add('U', "10001 10001 10001 10001 10001 10001 01110");
            Add('V', "10001 10001 10001 10001 10001 01010 00100");
            Add('W', "10001 10001 10001 10101 10101 11011 10001");
            Add('X', "10001 10001 01010 00100 01010 10001 10001");
            Add('Y', "10001 10001 01010 00100 00100 00100 00100");
            Add('Z', "11111 00001 00010 00100 01000 10000 11111");

            Add('0', "01110 10001 10011 10101 11001 10001 01110");
            Add('1', "00100 01100 00100 00100 00100 00100 01110");
            Add('2', "01110 10001 00001 00010 00100 01000 11111");
            Add('3', "11110 00001 00001 01110 00001 00001 11110");
            Add('4', "00010 00110 01010 10010 11111 00010 00010");
            Add('5', "11111 10000 11110 00001 00001 10001 01110");
            Add('6', "00110 01000 10000 11110 10001 10001 01110");
            Add('7', "11111 00001 00010 00100 01000 01000 01000");
            Add('8', "01110 10001 10001 01110 10001 10001 01110");
            Add('9', "01110 10001 10001 01111 00001 00010 01100");

            Add('/', "00001 00001 00010 00100 01000 10000 10000");
            Add(':', "00000 00100 00100 00000 00100 00100 00000");
            Add('.', "00000 00000 00000 00000 00000 01100 01100");
            Add(',', "00000 00000 00000 00000 00110 00100 01000");
            Add('-', "00000 00000 00000 11111 00000 00000 00000");
            Add('!', "00100 00100 00100 00100 00100 00000 00100");
            Add('+', "00000 00100 00100 11111 00100 00100 00000");
            Add('[', "01110 01000 01000 01000 01000 01000 01110");
            Add(']', "01110 00010 00010 00010 00010 00010 01110");
            Add('(', "00010 00100 01000 01000 01000 00100 00010");
            Add(')', "01000 00100 00010 00010 00010 00100 01000");
        }

        static void Add(char c, string rows)
        {
            string[] parts = rows.Split(' ');
            int[] g = new int[7];
            for (int i = 0; i < 7; i++) g[i] = Convert.ToInt32(parts[i], 2);
            Glyphs[c] = g;
        }

        public static int Width(string text, int scale)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return text.Length * 6 * scale - scale;
        }

        public static void Draw(SpriteBatch sb, Texture2D pixel, string text, int x, int y, int scale, Color color)
        {
            DrawRaw(sb, pixel, text, x + scale, y + scale, scale, Color.Black * 0.6f); // drop shadow
            DrawRaw(sb, pixel, text, x, y, scale, color);
        }

        static void DrawRaw(SpriteBatch sb, Texture2D pixel, string text, int x, int y, int scale, Color color)
        {
            int cx = x;
            foreach (char raw in text)
            {
                char ch = char.ToUpperInvariant(raw);
                int[] g;
                if (ch != ' ' && Glyphs.TryGetValue(ch, out g))
                {
                    for (int row = 0; row < 7; row++)
                        for (int col = 0; col < 5; col++)
                            if (((g[row] >> (4 - col)) & 1) != 0)
                                sb.Draw(pixel, new Rectangle(cx + col * scale, y + row * scale, scale, scale), color);
                }
                cx += 6 * scale;
            }
        }
    }
}
