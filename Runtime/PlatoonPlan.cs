using System;
using System.Collections.Generic;

namespace Kare.Trio
{
    // Pure planning. The mission's saved key array and Unity's random state
    // are left alone. Only a new list passed to the spawner can change.
    internal static class PlatoonPlan
    {
        internal static readonly string[] Keys = { "T55A", "T62" };
        internal const int DefaultChance = 100;
        internal static int Row(string key) => Array.IndexOf(Keys, key);
        internal static bool Has(int[,] settings, int row) => row >= 0 && (settings[row, 0] > 0 || settings[row, 1] > 0);
        internal static int Clamp(int value) => Math.Max(0, Math.Min(100, value));

        internal static string[] Assign(string[] input, int[,] settings, Random random)
        {
            if (input == null || input.Length == 0)
                return input;
            string[] result = null;
            List<int> flexible = null;
            string a = VehicleVariant.AM.Key, b = VehicleVariant.AMD.Key;
            bool haveA = false, haveB = false;
            for (int i = 0; i < input.Length; i++)
            {
                string key = input[i];
                if (key == a)
                {
                    haveA = true;
                    continue;
                }
                if (key == b)
                {
                    haveB = true;
                    continue;
                }
                int row = Row(key);
                if (!Has(settings, row))
                    continue;
                if (row == 1)
                {
                    if (random.Next(100) < Clamp(settings[1, 0]))
                    {
                        if (result == null)
                            result = (string[])input.Clone();
                        result[i] = VehicleVariant.M1.Key;
                    }
                    continue;
                }
                // Independent chances per source model. When both rolls
                // succeed this slot can supply either T-55, never two units.
                bool early = random.Next(100) < Clamp(settings[row, 0]);
                bool late = random.Next(100) < Clamp(settings[row, 1]);
                if (!early && !late)
                    continue;
                if (result == null)
                    result = (string[])input.Clone();
                if (early && late)
                {
                    if (flexible == null)
                        flexible = new List<int>();
                    flexible.Add(i);
                }
                else
                {
                    result[i] = early ? a : b;
                    haveA |= early;
                    haveB |= late;
                }
            }
            if (flexible != null)
            {
                // Draw without replacement to avoid tying the force leader to
                // a specific model. Credit explicit choices and one-sided rolls.
                int left = flexible.Count;
                // A mixed group may already list explicit AM and AMD units.
                // Keep the guaranteed pair in the replacement pool as well.
                if (left >= 2 && settings[0, 0] >= 100 && settings[0, 1] >= 100)
                    haveA = haveB = false;
                int Take()
                {
                    int i = random.Next(left);
                    int selected = flexible[i];
                    flexible[i] = flexible[--left];
                    return selected;
                }
                if (!haveA && !haveB && left == 1)
                    result[Take()] = random.Next(2) == 0 ? a : b;
                else
                {
                    if (!haveA && left > 0)
                        result[Take()] = a;
                    if (!haveB && left > 0)
                        result[Take()] = b;
                    while (left > 0)
                        result[Take()] = random.Next(2) == 0 ? a : b;
                }
            }
            return result ?? input;
        }
    }
}
