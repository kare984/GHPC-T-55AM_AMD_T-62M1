using System;
using MelonLoader;
using UnityEngine;
using Entry = MelonLoader.MelonPreferences_Entry<int>;

namespace Kare.Trio
{
    internal static class ProtectionSettings
    {
        static MelonPreferences_Entry<bool> on, effects;
        static MelonPreferences_Entry<string> mode;
        static Entry horizontal, vertical, center, detect, intercept, miss, caliber, low, high, rate;
        static readonly Entry[,] bands = new Entry[3, 3];
        internal static void Register(MelonPreferences_Category group)
        {
            Entry Number(string name, int value, string desc) => group.CreateEntry("AMD APS " + name, value, description: desc);
            on = group.CreateEntry("AMD APS Enabled", true, description: "仅 T-55AMD，使用模型上八个独立发射口。");
            effects = group.CreateEntry("AMD APS Effects", true, description: "显示游戏拦截效果。");
            mode = group.CreateEntry("AMD APS Mode", "Bands", description: "Range 使用统一速度区间与概率。Bands 按三档速度分别判定。以下参数均为本模组游戏预设。");
            horizontal = Number("HorizontalHalfAngle", 10, "单组发射管模型轴线左右的半角，单位度。");
            vertical = Number("VerticalHalfAngle", 16, "管轴上下的半角，单位度。");
            center = Number("VerticalCenterElevation", 0, "相对模型管轴的俯仰偏移，单位度。");
            detect = Number("DetectionRadius", 45, "检测半径，单位米。");
            intercept = Number("InterceptRadius", 10, "触发半径，单位米。");
            miss = Number("MaximumMissDistance", 3, "游戏内来弹轨迹允许偏差，单位米。");
            caliber = Number("MinimumCaliberMm", 40, "游戏弹种筛选下限，单位毫米。");
            low = Number("MinSpeed", 70, "Range 最低速度，单位米每秒。");
            high = Number("MaxSpeed", 700, "Range 最高速度，单位米每秒。");
            rate = Number("Chance", 90, "Range 拦截概率，0 到 100。");
            int[,] defaults = { { 70, 180, 80 }, { 180, 450, 90 }, { 450, 700, 65 } };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    bands[i, j] = Number("Band" + (i + 1) + " " + new[] { "Min", "Max", "Chance" }[j], defaults[i, j], j == 2 ? "分档概率 0 到 100。" : "速度米每秒，含下限，仅最后一档含上限。");
        }
        internal static bool Enabled => on.Value;
        internal static bool Effects => effects.Value;
        internal static float Width => Mathf.Clamp(horizontal.Value, 0, 90);
        internal static float Height => Mathf.Clamp(vertical.Value, 0, 90);
        internal static float Center => Mathf.Clamp(center.Value, -90, 90);
        internal static float Detect => Mathf.Clamp(detect.Value, 2, 250);
        internal static float Intercept => Mathf.Clamp(intercept.Value, 1, Detect);
        internal static float Miss => Mathf.Clamp(miss.Value, 0, 10);
        internal static float Caliber => Math.Max(0, caliber.Value);
        internal static float Chance(float speed)
        {
            if (string.Equals(mode.Value, "Range", StringComparison.OrdinalIgnoreCase))
                return speed >= low.Value && speed <= high.Value ? Mathf.Clamp01(rate.Value * .01f) : 0;
            for (int i = 0; i < 3; i++)
                if (speed >= bands[i, 0].Value && (speed < bands[i, 1].Value || i == 2 && speed == bands[i, 1].Value))
                    return Mathf.Clamp01(bands[i, 2].Value * .01f);
            return 0;
        }
    }
}
