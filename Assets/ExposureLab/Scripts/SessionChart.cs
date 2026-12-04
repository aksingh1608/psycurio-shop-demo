using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Draws <see cref="SessionChartData"/> into a texture: SUDS as a line with points (0 to 100,
    /// left axis), the ladder level as a step line (right axis), dashed markers where a suggestion
    /// was applied and faint lines at the low and high thresholds. Labels use a small built-in
    /// pixel font so the saved PNG is readable on its own.
    /// </summary>
    public static class SessionChart
    {
        public const int Width = 1000;
        public const int Height = 500;

        private const int Left = 70, Right = 110, Top = 60, Bottom = 56;

        private static readonly Color Background = new(0.14f, 0.18f, 0.22f, 1f);
        private static readonly Color Grid = new(0.24f, 0.29f, 0.34f, 1f);
        private static readonly Color Axis = new(0.62f, 0.69f, 0.74f, 1f);
        private static readonly Color SudsColor = new(0.17f, 0.70f, 0.64f, 1f);
        private static readonly Color LevelColor = new(0.89f, 0.70f, 0.25f, 1f);
        private static readonly Color MarkerColor = new(0.93f, 0.95f, 0.96f, 1f);
        private static readonly Color Threshold = new(0.17f, 0.70f, 0.64f, 0.35f);

        public static Texture2D Render(SessionChartData data)
        {
            var px = new Color32[Width * Height];
            Fill(px, Background);
            int plotW = Width - Left - Right, plotH = Height - Top - Bottom;

            int X(double t) => Left + (int)Math.Round(plotW * Math.Min(1.0, Math.Max(0.0, t / data.Duration)));
            int YSuds(int v) => Bottom + (int)Math.Round(plotH * v / 100.0);
            int levels = Math.Max(1, data.Ladder.Count - 1);
            int YLevel(int l) => Bottom + (int)Math.Round(plotH * (double)l / levels);

            // Grid and SUDS axis labels.
            for (int v = 0; v <= 100; v += 25)
            {
                HLine(px, Left, Left + plotW, YSuds(v), Grid);
                Text(px, v.ToString(), Left - 10 - TextWidth(v.ToString(), 2), YSuds(v) - 7, 2, Axis);
            }
            DashedH(px, Left, Left + plotW, YSuds(data.Low), Threshold);
            DashedH(px, Left, Left + plotW, YSuds(data.High), Threshold);

            // Ladder labels on the right.
            for (int l = 0; l < data.Ladder.Count; l++)
            {
                LadderStep s = data.Ladder[l];
                string label = s.manner == ShopkeeperManner.Friendly ? $"Q{s.queue}" : $"Q{s.queue} {s.manner.ToString()[0]}";
                Text(px, label.ToUpperInvariant(), Left + plotW + 12, YLevel(l) - 7, 2, LevelColor);
            }

            // Time labels.
            foreach (double f in new[] { 0.0, 0.5, 1.0 })
            {
                string t = Clock(data.Duration * f);
                int w = TextWidth(t, 2);
                Text(px, t, Mathf.Clamp(X(data.Duration * f) - w / 2, 0, Width - w), Bottom - 30, 2, Axis);
            }

            // Applied suggestions.
            foreach (double t in data.AppliedSuggestions)
                for (int y = Bottom; y <= Bottom + plotH; y += 10) VLine(px, X(t), y, Math.Min(y + 5, Bottom + plotH), MarkerColor);

            // Ladder level as a step line.
            for (int i = 0; i < data.Levels.Count; i++)
            {
                SessionChartData.Point p = data.Levels[i];
                if (p.Value < 0) continue;
                double end = i + 1 < data.Levels.Count ? data.Levels[i + 1].Time : data.Duration;
                int y = YLevel(p.Value);
                ThickLine(px, X(p.Time), y, X(end), y, 2, LevelColor);
                if (i + 1 < data.Levels.Count && data.Levels[i + 1].Value >= 0)
                    ThickLine(px, X(end), y, X(end), YLevel(data.Levels[i + 1].Value), 2, LevelColor);
            }

            // SUDS line and points.
            for (int i = 1; i < data.Suds.Count; i++)
                ThickLine(px, X(data.Suds[i - 1].Time), YSuds(data.Suds[i - 1].Value),
                    X(data.Suds[i].Time), YSuds(data.Suds[i].Value), 2, SudsColor);
            foreach (SessionChartData.Point p in data.Suds)
            {
                Disc(px, X(p.Time), YSuds(p.Value), 8, Background);
                Disc(px, X(p.Time), YSuds(p.Value), 6, SudsColor);
            }

            // Legend.
            int lx = Left;
            lx = Legend(px, lx, "SUDS", SudsColor);
            lx = Legend(px, lx, "LEVEL", LevelColor);
            Legend(px, lx, "APPLIED", MarkerColor);

            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { name = "SessionChart" };
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Writes the chart as session_&lt;id&gt;_chart.png into the folder; returns the path.</summary>
        public static string SavePng(Texture2D chart, string folder, string sessionId)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"session_{sessionId}_chart.png");
            File.WriteAllBytes(path, chart.EncodeToPNG());
            return path;
        }

        private static string Clock(double seconds)
        {
            int s = Math.Max(0, (int)Math.Floor(seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }

        private static int Legend(Color32[] px, int x, string label, Color color)
        {
            int y = Height - 38;
            for (int dy = 0; dy < 14; dy++) HLine(px, x, x + 24, y + dy, color);
            Text(px, label, x + 34, y, 2, Axis);
            return x + 34 + TextWidth(label, 2) + 36;
        }

        // Drawing primitives (origin bottom left, as in Texture2D) ---------------------------

        private static void Fill(Color32[] px, Color c)
        {
            Color32 c32 = c;
            for (int i = 0; i < px.Length; i++) px[i] = c32;
        }

        private static void Plot(Color32[] px, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            int i = y * Width + x;
            if (c.a >= 0.999f) { px[i] = c; return; }
            Color under = px[i];
            px[i] = Color.Lerp(under, new Color(c.r, c.g, c.b, 1f), c.a);
        }

        private static void HLine(Color32[] px, int x0, int x1, int y, Color c)
        {
            for (int x = x0; x <= x1; x++) Plot(px, x, y, c);
        }

        private static void VLine(Color32[] px, int x, int y0, int y1, Color c)
        {
            for (int y = y0; y <= y1; y++) { Plot(px, x, y, c); Plot(px, x + 1, y, c); }
        }

        private static void DashedH(Color32[] px, int x0, int x1, int y, Color c)
        {
            for (int x = x0; x <= x1; x += 12) HLine(px, x, Math.Min(x + 6, x1), y, c);
        }

        private static void Disc(Color32[] px, int cx, int cy, int r, Color c)
        {
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                    if (x * x + y * y <= r * r) Plot(px, cx + x, cy + y, c);
        }

        private static void ThickLine(Color32[] px, int x0, int y0, int x1, int y1, int r, Color c)
        {
            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0 : (float)i / steps;
                Disc(px, Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), r, c);
            }
        }

        // 5x7 pixel font for the few characters the chart needs ------------------------------

        private static readonly Dictionary<char, string[]> Glyphs = new()
        {
            ['0'] = new[] { ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###." },
            ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
            ['2'] = new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" },
            ['3'] = new[] { "#####", "...#.", "..#..", "...#.", "....#", "#...#", ".###." },
            ['4'] = new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." },
            ['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
            ['6'] = new[] { "..##.", ".#...", "#....", "####.", "#...#", "#...#", ".###." },
            ['7'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." },
            ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
            ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.." },
            [':'] = new[] { ".....", "..#..", "..#..", ".....", "..#..", "..#..", "....." },
            ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
            ['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
            ['I'] = new[] { ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###." },
            ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
            ['N'] = new[] { "#...#", "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#" },
            ['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
            ['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" },
            ['S'] = new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." },
            ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['V'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." },
        };

        private static int TextWidth(string s, int scale) => s.Length * 6 * scale - scale;

        /// <summary>Draws text with its bottom left corner at (x, y). Unknown characters leave a gap.</summary>
        private static void Text(Color32[] px, string s, int x, int y, int scale, Color c)
        {
            foreach (char ch in s)
            {
                if (Glyphs.TryGetValue(ch, out string[] rows))
                    for (int row = 0; row < 7; row++)
                        for (int col = 0; col < 5; col++)
                            if (rows[row][col] == '#')
                                for (int sy = 0; sy < scale; sy++)
                                    for (int sx = 0; sx < scale; sx++)
                                        Plot(px, x + col * scale + sx, y + (6 - row) * scale + sy, c);
                x += 6 * scale;
            }
        }
    }
}
