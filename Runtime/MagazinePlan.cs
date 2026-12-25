using System;
using System.Linq;
using System.Collections.Generic;

namespace Kare.Trio
{
    // A plan seeds new vehicles only. Subsequent reload, fire and restock use
    // the game's own feed and one-piece cartridge racks.
    internal sealed class MagazinePlan
    {
        internal const int Capacity = 42;
        internal static readonly string[] Racks = { "wet rack", "right hull rack", "left hull rack", "rear hull rack", "turret ready racks" };
        internal static readonly string[] Ammo55 = { "3BM25", "3BM8", "3BK17M", "BR-412D", "3D3", "9M117" };
        internal static readonly string[] Ammo62 = { "3BM28", "3BM21", "3BK15M", "3OF27", "9M117" };
        internal static string[] All(VehicleVariant v) => v.Is62 ? Ammo62 : Ammo55;
        internal static int[] Defaults(VehicleVariant v) => v.Is62
            ? new[] { 20, 0, 8, 10, 4 }
            : new[] { 22, 0, 12, 0, 4, 4 };

        // Recognise the old automatically generated quantities once per vehicle.
        // They are still a valid custom mix after the first migration.
        internal static bool IsLegacyDefault(VehicleVariant v, int[] counts) =>
            counts.SequenceEqual(v.Is62 ? new[] { 14, 6, 8, 10, 4 } : new[] { 14, 6, 8, 6, 4, 4 });

        static readonly string[] Penetrators55 = { "3BM25", "3BM8", "BR-412D" };
        static readonly string[] Penetrators62 = { "3BM28", "3BM21" };
        internal static string[] Choices(VehicleVariant v) => v.Is62 ? Penetrators62 : Penetrators55;
        internal static string Choice(VehicleVariant v, string name) =>
            Choices(v).FirstOrDefault(id => string.Equals(id, name?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? Choices(v)[0];

        internal static int[] Preset(VehicleVariant v, string primary)
        {
            int[] counts = Defaults(v);
            int slot = Array.IndexOf(All(v), Choice(v, primary));
            if (slot > 0)
            {
                counts[slot] = counts[0];
                counts[0] = 0;
            }
            return counts;
        }

        internal static bool Valid(int[] counts) =>
            counts != null && counts.All(n => n >= 0 && n <= Capacity) &&
            counts.Sum() >= 1 && counts.Sum() <= Capacity;
        internal readonly int[] Sizes, Counts;
        internal readonly string[] Types;
        internal readonly int[][] Layout;
        internal readonly string[][] Slots;
        internal readonly bool Fallback;
        internal int Total => Counts.Sum();
        static string[] Body(params int[] indices) => indices.Select(i => "ammo_body_" + i.ToString("00") + "_xray").ToArray();
        static string[][] Map(bool m1) => m1 ? new[]{
            Body(Enumerable.Range(25,16).ToArray()),Body(23,41),Body(24,42),
            Body(Enumerable.Range(3,20).ToArray()),Body(1,2)
        } : new[]{
            Body(Enumerable.Range(18,18).ToArray()),Body(1,2,3,4),Body(5,6),
            Body(Enumerable.Range(7,11).Concat(new[]{36}).ToArray()),
            Enumerable.Range(1,6).Select(i=>"ammo_turret_"+i.ToString("00")+"_xray").ToArray()
        };
        internal MagazinePlan(VehicleVariant vehicle, int[] input, string primary = null)
        {
            var all = All(vehicle);
            if (!Valid(input) || input.Length != all.Length)
            {
                Fallback = true;
                input = Defaults(vehicle);
            }
            // Selected AP round must still be first when the 55 uses BR-412D.
            var selected = Enumerable.Range(0, all.Length).Where(i => input[i] > 0)
                .OrderByDescending(i => all[i] == primary).ToArray();
            Types = selected.Select(i => all[i]).ToArray();
            Counts = selected.Select(i => input[i]).ToArray();
            Slots = Map(vehicle.Is62);
            Sizes = Slots.Select(a => a.Length).ToArray();
            if (Sizes.Sum() != Capacity || Slots.SelectMany(a => a).Distinct().Count() != Capacity)
                throw new InvalidOperationException("Invalid seat map");
            Layout = new int[Sizes.Length][];
            int[] remaining = (int[])Counts.Clone();
            // Seed a first and a follow-up round of each stocked type, where
            // available. Both passes fit the wet rack even with all types selected.
            // Remaining slots use proportional allocation across all racks.
            var selectedTypes = Enumerable.Range(0, Counts.Length).ToArray();
            var firstSlots = selectedTypes.Concat(selectedTypes.Where(i => Counts[i] > 1)).ToArray();
            if (firstSlots.Length > Sizes[0])
                throw new InvalidOperationException("Ready rack has too few slots");
            int used = 0;
            for (int r = 0; r < Sizes.Length; r++)
            {
                int n = Math.Min(Total - used, Sizes[r]);
                var row = Layout[r] = new int[n];
                for (int j = 0; j < n; j++, used++)
                {
                    int best = -1, weight = int.MinValue;
                    for (int i = 0; i < remaining.Length; i++)
                        if (remaining[i] > 0)
                        {
                            int w = Counts[i] * (used + 1) - (Counts[i] - remaining[i]) * Total;
                            if (w > weight)
                            {
                                weight = w;
                                best = i;
                            }
                        }
                    if (used < firstSlots.Length)
                        best = firstSlots[used];
                    row[j] = best;
                    remaining[best]--;
                }
            }
            if (remaining.Any(n => n != 0))
                throw new InvalidOperationException("Incomplete seat plan");
        }
    }
}
