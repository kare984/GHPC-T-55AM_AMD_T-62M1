using System;
using System.IO;
using System.Linq;
using MelonLoader;
using MelonLoader.Utils;
using Tomlet;
using Entry = MelonLoader.MelonPreferences_Entry<int>;
using TextEntry = MelonLoader.MelonPreferences_Entry<string>;

namespace Kare.Trio
{
    internal static class ReplacementSettings
    {
        internal static int[,] Read() => new int[,] { { Percent(0), Percent(1) }, { Percent(2), 0 } };
        static int Percent(int n) => PlatoonPlan.Clamp(Settings.Chances[n].Value);
        internal static bool Enabled(int row) => row >= 0 && PlatoonPlan.Has(Read(), row);
    }

    internal static class Settings
    {
        const string Name = "T55AM_AMD_T62M1";
        const string Preset = "preset", Custom = "custom";
        internal static readonly Entry[] Chances = new Entry[3];
        static readonly Entry[][] quantities = new Entry[3][];
        static readonly TextEntry[] modes = new TextEntry[3], primaries = new TextEntry[3];
        static MelonPreferences_Category group;
        static string FilePath => Path.Combine(MelonEnvironment.UserDataDirectory, "MelonPreferences.cfg");
        static bool CustomMode(int index) =>
            string.Equals(modes[index].Value?.Trim(), Custom, StringComparison.OrdinalIgnoreCase);
        static int[] CustomCounts(int index) => quantities[index].Select(e => e.Value).ToArray();

        internal static MagazinePlan PlanFor(VehicleVariant v)
        {
            int i = v.Index;
            var primary = MagazinePlan.Choice(v, primaries[i].Value);
            if (CustomMode(i))
            {
                int[] counts = CustomCounts(i);
                if (MagazinePlan.Valid(counts))
                    return new MagazinePlan(v, counts);
                MelonLogger.Warning("[Trio] " + v.Key + " invalid custom count, using current preset");
            }
            return new MagazinePlan(v, MagazinePlan.Preset(v, primary), primary);
        }

        internal static void Register()
        {
            if (group != null)
                return;
            group = MelonPreferences.CreateCategory(Name);
            foreach (var v in VehicleVariant.All)
            {
                int index = v.Index;
                Wardrobe.Register(v.Key,group,v.Key+" ");
                Chances[index] = group.CreateEntry(v.Template + " to " + v.Key, 100,
                    description: v.Display + " 任务替换百分比 0-100。0 仍允许独立生成。两型 T-55 均为 100 时同排尽量各留一辆。");
                modes[index] = group.CreateEntry(v.Key + " Ammo Mode", Preset,
                    description: v.Display + " 选 preset 使用四种预设，选 custom 按下方各弹种发数装车。仅影响新车。");
                primaries[index] = group.CreateEntry(v.Key + " Preset AP", MagazinePlan.Choices(v)[0],
                    description: (v.Is62 ? "预设穿甲 20 发、3BK15M 8 发、3OF27 10 发、9M117 4 发。"
                        : "预设穿甲 22 发、3BK17M 12 发、3D3 4 发、9M117 4 发。")
                        + "穿甲可选 " + string.Join("、", MagazinePlan.Choices(v)) + "。");
                int[] defaults = MagazinePlan.Defaults(v);
                quantities[index] = MagazinePlan.All(v).Select((id, i) =>
                    group.CreateEntry(v.Key + " " + id, defaults[i], description: i == 0
                        ? v.Display + " 仅 custom 生效，含膛内弹。总数 1 到 42，单项 0 表示不携带。越界时回退到预设。"
                        : "custom " + id + " 发数")).ToArray();
            }
            ProtectionSettings.Register(group);
            try
            {
                var file = File.Exists(FilePath) ? TomlParser.ParseFile(FilePath) : Tomlet.Models.TomlDocument.CreateEmpty();
                var current = file.ContainsKey(Name) ? file.GetSubTable(Name) : null;
                if (current != null)
                {
                    foreach (var v in VehicleVariant.All)
                    {
                        int i = v.Index;
                        var row = quantities[i];
                        if (current.ContainsKey(modes[i].Identifier) || !row.Any(e => current.ContainsKey(e.Identifier)))
                            continue;
                        // 0.1.0 had no mode. Preserve player edits and upgrade only a complete stock row.
                        if (row.All(e => current.ContainsKey(e.Identifier)) && MagazinePlan.IsLegacyDefault(v, CustomCounts(i)))
                        {
                            var updated = MagazinePlan.Defaults(v);
                            for (int j = 0; j < row.Length; ++j)
                                row[j].Value = updated[j];
                            modes[i].Value = Preset;
                        }
                        else
                            modes[i].Value = Custom;
                        MelonLogger.Msg("[Trio] " + v.Key + " migrated loadout to " + modes[i].Value);
                    }
                }
                if (current == null || group.Entries.Any(e => !current.ContainsKey(e.Identifier)))
                    Save();
            }
            catch (Exception ex) { MelonLogger.Warning("[Trio] settings " + ex.Message); }
        }

        static void Save()
        {
            group.SaveToFile(false);
            var current = TomlParser.ParseFile(FilePath).GetSubTable(Name);
            foreach (var e in group.Entries)
                if (!current.ContainsKey(e.Identifier))
                    throw new IOException("Missing setting " + e.Identifier);
        }
    }
}
