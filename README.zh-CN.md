# PeakAutoClimber（山顶恶霸）🏔️😈

一个基于 [BepInEx 5](https://docs.bepinex.dev/) 的 **PEAK**（Steam AppID 3527290，Landfall / Aggro Crab 出品）模组。

自动攀爬辅助 + 联机工具箱：无限体力（带假数据防窥视）、会追朋友的僵尸、恶作剧三连、道具生成等等。

> ⚠️ **公平游戏声明**：PEAK 是 PvE 合作游戏，**没有反作弊**。本模组仅供**单机 / 好友私房**使用；
> 在公开联机房里使用可能会影响其他玩家的体验，请自行斟酌。

---

## 功能一览

| 按键 | 功能 |
|---|---|
| `F4` | 生成**童军雕像**道具（先精确匹配 Statue，不会再给你童军饼干了 😄） |
| `F5` | 开关**体力消耗减免** —— 循环 关 → `x0.7` → `x0.5` → `x0.3`，作用于**所有消耗体力的动作**（爬墙/冲刺/跳跃/滑翔…；绝不碰食物/恢复；F9 体力锁开启时自动忽略；屏幕 HUD 实时显示） |
| `Y` | 循环**速度倍率** —— 走路/奔跑：`x1` → `x1.2` → `x3` → `x6` → `x1`；**喷气背包上升**独立加成：对应档位 `x5` / `x10` / `x20`（HUD 同时显示两者） |
| `P` | 生成**曲迁菇**（丢出去后长按使用键传送过去） |
| `F6` | 开关**自动攀爬** —— 自动抓墙、爬绳、爬藤 |
| `F8` | 生成一个**无限燃料喷气背包**到背包 |
| `F9` | 开关**体力锁** —— 体力永不消耗、条始终满格；同时向队友同步一条**仿真假体力曲线**（他们看到的是正常消耗/恢复的体力条，永远不知道你开挂） |
| `F10`（长按 ≥0.6秒） | 生成**无限救援钩爪**（钩索式移动神器） |
| `F10`（短按） | **清除全部负面状态**（受伤/中毒/蛛网/刺/石化…）+ 体力回满 + 晕厥唤醒 —— **保留诅咒、负重、额外体力条和无敌状态**，朋友看不出端倪 |
| `F11` | 瞄准队友点按：**生成僵尸追杀他**（唤醒、会爬墙、每 2 秒重新锁目标）。再按一次：销毁僵尸 |
| `F12` | 生成**万灵药**（清除异常状态道具）；找不到时自动把所有道具名打印到日志 |
| `U` | **石化** / 解除瞄准的队友（变成石像！任意房间都生效） |
| `I` | 瞄准队友：**倒地的队友 → 背起来**（救援）；**活蹦乱跳的 → 直接发射上天** 🚀（无守卫 RPC，必中） |
| `O` | 给瞄准的队友上**刺+蛛网**状态 / 解除（状态推送**需要你是房主**才生效） |
| `F7` | 转储调试状态 + **全部道具名清单**到日志 |

### 配套模组：NumberryHide（看什么看 😂）

如果你的朋友装了 **Numberry**（数字显示体力值）模组，把 `NumberryHide.dll` 发给他：

- 他**观战你**（或任何非本人角色）时，你的体力数字会变成一句搞笑的文字，而不是真实数值；
- 你自己的 Numberry 保持原样，你依然能看到朋友的数值；
- 需要先安装原版 Numberry 模组（本插件是挂接在它上面的）。

---

## 环境要求

- Windows 版 PEAK（Steam）。已在 `2.0.a`（Unity `6000.3.15`）+ BepInEx `5.4.23.3` 上测试。
- 游戏目录里已装好 [BepInEx 5](https://github.com/BepInEx/BepInEx/releases)（x64，Mono 版）。
- （可选）[Numberry](https://thunderstore.io/) 数字显示模组 —— 仅构建/使用 `NumberryHide.dll` 时需要。

## 安装步骤

1. **安装 BepInEx**（如果还没装）：把 BepInEx 5 x64 压缩包解压到
   `<Steam库>\steamapps\common\PEAK\`，保证游戏根目录下有 `winhttp.dll`、
   `doorstop_config.ini` 和 `BepInEx\` 文件夹。
2. **放入模组**：把 `dist\PeakAutoClimber.dll` 复制到 `<PEAK>\BepInEx\plugins\`。
3. **从 Steam 启动游戏**。检查日志 `<PEAK>\BepInEx\LogOutput.log` 是否出现
   `[PeakAutoClimber] v4 loaded`。
4. **朋友**（可选）：把 `dist\NumberryHide.dll` 发给他，同样放进 `BepInEx\plugins\`。

## 使用方法

- 游戏内按 `F6` 后面对一面墙——角色自动开爬；绳子/藤蔓自动抓取（自动模拟交互键），
  自动攀爬期间体力锁自动生效。
- `F5` 让攀爬时的体力消耗减半——朋友只会觉得你"体力管理很好"；`F9`（体力锁）开启时优先生效。
- `F11` 需要把朋友放进准星（30 米内射线检测）。僵尸会在他身后 3 米处出现、苏醒并追杀他——
  **包括爬墙追**。再按 `F11` 回收。
- `U` / `I` / `O` 同样以准星指向的角色为目标，都是开关式：再按一次撤销
  （石化⇄解除、举⇄放、扎刺⇄拔刺）。
- `F12` / `F10` 长按用游戏自带的调试生成器在你的瞄准点生成道具并自动入手。道具名从运行时
  `ItemDatabase` 解析——就算游戏更新改了预制体名也能自适应；找不到时会打印全部道具名，平时按 `F7` 也能随时看。

## 从源码构建

不需要 .NET SDK——用的是 Windows 自带的 .NET Framework 编译器。

```
powershell -ExecutionPolicy Bypass -File build\build.ps1
```

- 如果你的 PEAK 不在默认路径，修改 `build\build.ps1` 顶部的 `$gameDir`。
- 脚本直接引用你本机的游戏程序集和 BepInEx，因此**游戏更新导致 API 变化时会在编译期报错**，按错误修即可。
- 产物输出到 `dist\`（`PeakAutoClimber.dll`、`NumberryHide.dll`）。

## 实现原理（简述）

- **输入注入**：Harmony Postfix 挂在 `CharacterInput.Sample` 上，在游戏采样键盘后强制覆盖输入字段
  （`movementInput`、`interactWasPressed` 等）。
- **爬墙**：游戏每帧本来就会尝试抓墙；通过反射以 `forceAttempt/botGrab` 调用
  `TryToStartWallClimb`，并用 `movementInput.y` 驱动上升。
- **体力锁**：补丁 `Character.UseStamina` 使其永远成功，并在每次 FixedUpdate 把
  `currentStamina`/`extraStamina` 钳制在上限内（不再暴涨）。
- **假体力同步**：补丁 `CharacterSyncer.GetDataToWrite`，把同步包里的
  `stammina`/`extraStammina` 替换成模拟曲线。
- **僵尸**：`PhotonNetwork.Instantiate("MushroomZombie_Player", …)` + `RPC_Arise` 唤醒，
  之后每 2 秒反射重锁 `SetCurrentTarget(朋友, 15)` 并把 AI 状态强制为 `Chasing`。
- **道具**：从运行时 `ItemDatabase` 按名字/组件查找，再调用游戏自带的 `ItemDatabase.Add(item)` 调试生成器。
- **恶作剧**：状态修改走游戏自带的 `RPC_ApplyStatusesFromFloatArray` 网络通道，保证所有客户端一致；
  举人用原生 `RPCA_StartCarry` / `RPCA_Drop`。

## 常见问题

- **模组没加载** → 看 `<PEAK>\BepInEx\LogOutput.log`；确认 `winhttp.dll` 和 `BepInEx\` 直接在游戏根目录，
  且用的是 BepInEx 5（不是 6）。
- **道具没生成** → 按 `F7` 把日志发我——道具清单里就是当前版本的真实预制体名。
- **按键冲突** → `U`/`I`/`O` 默认无绑定；`F11`/`F12` 可能与 Steam 截图键冲突（可在 Steam 设置里改截图键）。

## 文档

- [`docs/PEAK功能普查-灵感手册.md`](docs/PEAK功能普查-灵感手册.md) —— 基于反编译的 PEAK 内部系统普查
  （中文），本模组的功能灵感来源。

## 免责声明

与 Landfall / Aggro Crab 无关。PEAK 商标归其各自所有者所有。
