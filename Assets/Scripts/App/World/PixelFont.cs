using System.Collections.Generic;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// Lettering made of little squares, 5 wide and 7 tall, for signs and speech
    /// bubbles in the world. It is plain geometry, so it needs no font file and
    /// looks the same on every device.
    /// </summary>
    public static class PixelFont
    {
        static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            { '0', "01110 10001 10011 10101 11001 10001 01110" },
            { '1', "00100 01100 00100 00100 00100 00100 01110" },
            { '2', "01110 10001 00001 00010 00100 01000 11111" },
            { '3', "11110 00001 00001 01110 00001 00001 11110" },
            { '4', "00010 00110 01010 10010 11111 00010 00010" },
            { '5', "11111 10000 11110 00001 00001 10001 01110" },
            { '6', "00110 01000 10000 11110 10001 10001 01110" },
            { '7', "11111 00001 00010 00100 01000 01000 01000" },
            { '8', "01110 10001 10001 01110 10001 10001 01110" },
            { '9', "01110 10001 10001 01111 00001 00010 01100" },
            { 'A', "01110 10001 10001 11111 10001 10001 10001" },
            { 'B', "11110 10001 10001 11110 10001 10001 11110" },
            { 'C', "01110 10001 10000 10000 10000 10001 01110" },
            { 'D', "11110 10001 10001 10001 10001 10001 11110" },
            { 'E', "11111 10000 10000 11110 10000 10000 11111" },
            { 'F', "11111 10000 10000 11110 10000 10000 10000" },
            { 'G', "01110 10001 10000 10111 10001 10001 01111" },
            { 'H', "10001 10001 10001 11111 10001 10001 10001" },
            { 'I', "01110 00100 00100 00100 00100 00100 01110" },
            { 'J', "00111 00010 00010 00010 00010 10010 01100" },
            { 'K', "10001 10010 10100 11000 10100 10010 10001" },
            { 'L', "10000 10000 10000 10000 10000 10000 11111" },
            { 'M', "10001 11011 10101 10101 10001 10001 10001" },
            { 'N', "10001 11001 10101 10011 10001 10001 10001" },
            { 'O', "01110 10001 10001 10001 10001 10001 01110" },
            { 'P', "11110 10001 10001 11110 10000 10000 10000" },
            { 'Q', "01110 10001 10001 10001 10101 10010 01101" },
            { 'R', "11110 10001 10001 11110 10100 10010 10001" },
            { 'S', "01111 10000 10000 01110 00001 00001 11110" },
            { 'T', "11111 00100 00100 00100 00100 00100 00100" },
            { 'U', "10001 10001 10001 10001 10001 10001 01110" },
            { 'V', "10001 10001 10001 10001 10001 01010 00100" },
            { 'W', "10001 10001 10001 10101 10101 11011 10001" },
            { 'X', "10001 10001 01010 00100 01010 10001 10001" },
            { 'Y', "10001 10001 01010 00100 00100 00100 00100" },
            { 'Z', "11111 00001 00010 00100 01000 10000 11111" },
            { '.', "00000 00000 00000 00000 00000 01100 01100" },
            { ',', "00000 00000 00000 00000 01100 00100 01000" },
            { '!', "00100 00100 00100 00100 00100 00000 00100" },
            { '-', "00000 00000 00000 11111 00000 00000 00000" },
            { ':', "00000 01100 01100 00000 01100 01100 00000" },
            { '%', "11001 11010 00010 00100 01000 01011 10011" },
        };

        /// <summary>Width of a line of text for a given square size.</summary>
        public static float Width(string text, float pixel)
        {
            return text.Length * 6 * pixel - pixel;
        }

        /// <summary>
        /// Draws text centred on a point. "right" and "up" are the directions of the
        /// writing; "facing" is the side it is read from.
        /// </summary>
        public static void Draw(MeshBuilder m, string text, Vector3 center, Vector3 right, Vector3 up, Vector3 facing, float pixel, Color32 color)
        {
            text = text.ToUpperInvariant();
            float width = Width(text, pixel);
            Vector3 origin = center - right * (width * 0.5f) + up * (3.5f * pixel);
            for (int i = 0; i < text.Length; i++)
            {
                string rows;
                if (!Glyphs.TryGetValue(text[i], out rows)) continue;
                Vector3 at = origin + right * (i * 6 * pixel);
                for (int r = 0; r < 7; r++)
                {
                    for (int c = 0; c < 5; c++)
                    {
                        if (rows[r * 6 + c] != '1') continue;
                        Vector3 p = at + right * (c * pixel) - up * (r * pixel);
                        m.Quad(p, p + right * pixel, p + right * pixel - up * pixel, p - up * pixel, color, facing);
                    }
                }
            }
        }
    }
}
