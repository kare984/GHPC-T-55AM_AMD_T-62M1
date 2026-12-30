# T-55AM / T-55AMD / T-62M1

[English](README.md) · [简体中文](README.zh-CN.md) · [Releases](https://github.com/kare984/GHPC-T-55AM_AMD_T-62M1/releases)

## v0.1.9

- 三辆车各有一套按车形裁剪的季节伪装网、炮管网套和磨损冬漆。T-55AMD 让开了“鸫”系统，T-62M1 绕开炮塔观瞄，尾网系在帆布卷的束带上。
- 重新安排挂点和绳扣，避开观瞄和设备。行驶、转向和刹车时下摆和碎布会摆动，炮管网套的绑带保持收紧。

- Each tank now has its own seasonal net, barrel wrap and worn winter finish. The T-55AMD leaves the Drozd equipment exposed. The T-62M1 net is cut around the turret optics and lashed to the straps on the rear roll.
- Repositioned ties and keepers clear of the optics and equipment. Hems and fabric tabs sway with movement, steering and braking. The straps around the barrel stay tight.

## v0.1.8

- 多辆车同时出场时，各车错开检查模型的时间。观察、射击和查看内构时，游戏只复查本次重新启用的那组碰撞体。
- 弹药模型被游戏回收再用时会解除原车的隐藏状态。装甲、配弹、伤害和原有配置保持不变。

- Vehicles now stagger periodic model checks. When a sight, shot or inspection activates a group of colliders, only that group needs a fresh check.
- Reused ammunition models shed the previous vehicle’s visibility settings. Armor, loadouts, damage and preferences are unchanged.

## v0.1.7

- 车辆行驶和转塔时，在游戏处理弹丸前同步受击模型，修复命中位置滞后一帧的问题。装甲参数、伤害规则和配弹保持不变。

- Hitboxes now follow hull and turret movement before the game checks each batch of impacts. This fixes a one-frame delay. Armor values, damage rules and ammunition settings are unchanged.

## v0.1.6

- T-55AM、T-55AMD、T-62M1 的炮塔与火炮随游戏判定的殉爆分离移动，战后回放可查看分离前后状态。
- 增加三款车的漆面磨损。配弹、替换率和 T-55AMD 拦截配置保留。

- The T-55AM, T-55AMD and T-62M1 turrets and guns now follow in-game turret separation during a cook-off and in the after-action review.
- Weathered the painted surfaces on all three tanks. Loadouts, replacement rates and T-55AMD interception settings are preserved.

## v0.1.5

- T-55AM、T-55AMD 和 T-62M1 的红外大灯现在各有贴合模型的命中面，随灯体俯仰，命中会损坏对应车辆的大灯。

- The IR searchlights on the T-55AM, T-55AMD and T-62M1 now have individual hit surfaces that follow the moving lamp and pass damage on to the correct spotlight.

## v0.1.4

- 按每辆车的外形重新对齐车体、炮塔、炮盾、炮管、裙板和履带的命中区域，履带命中面随悬挂起伏。各车型的复合装甲数值不变。
- T-55AMD 的“鸫”对同一枚来弹只消耗一发拦截弹。首次拦截落空、跨车重复检测和同一枚弹的破片都不会再消耗弹药。同一帧的不同来弹仍分别处理。原有 `AMD APS` 设置继续生效。
- 在当前瞄具中按 **分划照明**（`Reticle Illumination`，默认 `I`）切换黑色和亮红色分划。夜间默认点亮，白天默认关闭。各瞄具独立记忆开关状态，按键跟随游戏设置。

- Realigned the hull, turret, mantlet, barrel, skirts and tracks to each vehicle’s model. Track hit surfaces move with the suspension. Composite ratings are unchanged.
- Drozd expends one round per incoming projectile, even if several T-55AMDs detect it. A miss, repeat detection by another T-55AMD or fragments from the same shot cannot trigger a second launch. Separate projectiles are still handled independently, even in one frame. Existing `AMD APS` settings still apply.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

## v0.1.3

Select the T-55AM, T-55AMD or T-62M1 individually, or see all three together on the range. Each vehicle has its own replacement chance and loadout of up to 42 rounds. Both T-55 presets include 3D3 smoke. The T-55AMD has eight working Drozd launchers and separate settings for interception effects.

This build improves the visibility of composite armour in X-ray view while keeping the crew and ammunition visible through the inner layers.

### 中文

T-55AM、T-55AMD、T-62M1 可独立选择，也能在展示场同排出现。每辆车单独配置任务替换率与配弹，上限 42 发。两辆 T-55 的默认配弹含 3D3 烟雾弹。T-55AMD 配有 8 个独立拦截发射口，可单独开关拦截特效。

这版加强了 X 光下的复合装甲轮廓，仍能透过夹层看到乘员和弹药。
