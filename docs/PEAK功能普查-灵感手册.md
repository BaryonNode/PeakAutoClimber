# 🏔️ PEAK 游戏功能普查（模组玩法灵感手册）

> 基于对游戏程序集（Assembly-CSharp.dll，1525 个类型）的反编译分析整理。
> 以下都是游戏**自带**的系统/道具/机制，每一个都可能成为模组玩法的灵感来源。

---

## 一、移动 & 攀爬道具（可给玩家生成/强化的）

| 道具 | 类型 | 作用（根据代码推断） |
|---|---|---|
| `RopeShooter` 绳枪 | ItemComponent | 射出绳子锚点，队友可攀爬——**万能搭路工具** |
| `VineShooter` 藤蔓枪 | ItemComponent | 射出藤蔓，同上 |
| `ClimbingSpikeComponent` 攀岩钉 | ItemComponent | 岩钉，插墙当抓手（预览 + 锤击安装） |
| `JetpackItem` 喷气背包 | ItemComponent | 飞行道具（CharacterBackpackHandler 里也挂着 jetpack） |
| `Rocketpack` 火箭背包 | ItemComponent | 火箭动力推进（点燃倒计时，RPCA_Light） |
| `RocketFuse` 火箭引信 | MonoBehaviour | 火箭点火 |
| `Glider` 滑翔翼 | MonoBehaviour | 滑翔减速（ApplyGlider 拖曳） |
| `Parasol` 阳伞 | MonoBehaviour | 减速伞（ApplyParasolDrag） |
| `Parachute` 降落伞 | MonoBehaviour | 跳伞（自动展开） |
| `Balloon` 气球 | ItemComponent | 绑气球漂浮（有颜色变化） |
| `RescueHook` 救援钩 | ItemComponent | **能把队友拉过来/救走**（RPCA_RescueCharacter） |
| `MagicBeanVine` 魔法豆藤 | MonoBehaviour | 豆茎速生藤 |
| `BerryVine` 浆果藤 | Spawner | 长浆果的藤 |
| `JungleVine` 丛林藤 | CustomSpawnCondition | 可攀爬藤（GetSign 判定方向） |
| `SandStoneClimb` 砂岩爬 | MonoBehaviour | 特殊墙面攀爬 |
| `TurtleShell` 龟壳 | MonoBehaviour | 龟壳！（可能可以缩进去滑行？） |
| `InfiniteStamSphere` 无限体力球 | MonoBehaviour | **游戏里居然有"无限体力球"这种东西** |
| `CheckpointFlag` 旗帜 | MonoBehaviour | 插旗设重生点（有颜色状态） |
| `RopeClimbingAPI` 攀绳 API | MonoBehaviour | 绳上位置/角度计算 |

## 二、状态系统（CharacterAfflictions，15 种）

`Injury 受伤 / Hunger 饥饿 / Cold 寒冷 / Poison 中毒 / Crab 螃蟹 / Curse 诅咒 / Drowsy 困倦 / Weight 负重 / Hot 炎热 / Thorns 扎刺 / Spores 孢子 / Web 蛛网 / Arrow 箭 / Petrify 石化 / FlyTrap 捕蝇草`

- 每种状态有独立数值、恢复速度、视觉特效（颜色/粒子/SFX）
- 石化到 100% → 变成石像（队友可敲碎复活你）
- 状态有"上限"（statusCaps）和"增量/减量"两套
- 附魔类：`ClimbingChalk`（攀岩粉）等 Affliction 系统

## 三、敌人 & BOSS

| 敌人 | 特点 |
|---|---|
| `MushroomZombie` 蘑菇僵尸 | 会**爬墙追你**（ClimbTowards/WalkTowards 是它的 AI！）、传染尸化、有睡眠/苏醒/追击/扑击状态机 |
| `HandBoss` 巨手 | 大型 BOSS |
| `PatrolBoss` 巡逻 BOSS | 巡逻型 BOSS |
| `EarlyWorm` 蠕虫 | 早期敌人 |
| `SillyGrabber` 蠢萌抓取者 | 名字就很搞笑 |
| `ThornOnMe` 身上的刺 | 被刺扎中的表现 |
| `MushroomZombieSpawner` | 僵尸生成器 |

## 四、环境 & 事件系统（世界机制）

- `OrbFogHandler` 雾球（雾渐起、reveal）
- `LavaPost` 岩浆上升（末日事件！）
- `WaterZone` 水域（游泳状态机）
- `MovementModificationVolume` 移动修改区（减速/加速带）
- `GloomSafeZone` 幽暗安全区
- `BingBongTimeControl` **叮咚时间控制**（控制时间流速的系统！）
- `StupidRockPlacerHandler` 蠢石头放置器（随机地形生成）
- `DebugRopeSpawner` **调试用绳子生成器**（一键造绳！）
- `BotSpawner` **机器人生成器**（生成 AI 角色——`Bot` 类有完整的移动/导航/寻敌 AI）
- `CinemaCamera` 电影摄像机（可以运镜录像）
- `MountainProgressHandler` 山进度（到顶 % 跟踪）
- `PeakHandler` 登顶流程（结局演出）
- `MapHandler` 地图（分段加载）
- `SandStoneClimb` / `MovementModifier` 地形互动

## 五、多人交互

- `PlayerHandler` / `SteamLobbyHandler` 房间管理
- `CharacterCarrying` 背人（可以把队友背起来！）
- `CharacterGrabbing` 抓人/踢人（有踢击系统 KickCast）
- `RescueHook` 救援钩（远程拉队友）
- `CheckpointFlag` 队友插旗共享重生
- `CharacterInteractible` 交互系统（吃队友/被吃 🫣 Cannibalism）
- `CharacterSyncer` 状态同步（就是我们改假体力的地方）
- `BotToCharacterTranslator` 机器人→角色动作翻译（**官方"自动驾驶"管线**）

## 六、UI / 杂项

- `StaminaBar` 体力条（Numberry 显示数字的地方）
- `UIPlayerNames` 玩家名牌
- `Guidebook` 图鉴/教程书
- `AchievementManager` 成就（Steam + 单局内）
- `GamefeelHandler` 屏幕震动
- `Graphy` 帧率监控
- `ScreenshotRoutine` 截图

---

## 💡 玩法灵感（基于以上系统的脑洞）

1. **「幽灵队友」**：用 `BotSpawner` + `BotToCharacterTranslator` 生成一个 AI 分身帮你爬——朋友看到"第三个人"会惊掉下巴
2. **「人肉绳桥」**：给自己无限 `RopeShooter` 材料，朋友爬不动时你一路铺绳——**救援队长的浪漫**
3. **「时间暂停者」**：`BingBongTimeControl` 暂停时间，只有你能动（岩浆/僵尸全停），拍大片
4. **「攀岩粉作弊」**：给队友也发无限体力球 `InfiniteStamSphere`，假装"我找到隐藏道具了"
5. **「导演模式」**：`CinemaCamera` + 自由视角，录下朋友登顶瞬间
6. **「登顶竞速播报」**：`MountainProgressHandler` 实时播报你和朋友的进度百分比
7. **「恶作剧三连」**：石化队友 / 把他抓起来扔下山 / 用刺扎他（然后用 F10 只救自己 😈）
8. **「龟壳速降」**：TurtleShell 高速滑下山坡，和朋友的滑翔翼比赛
9. **「僵尸危机模式」**：把自己变 `MushroomZombie` 去追朋友（RPC_Zombify 是公开的！）
10. **「一键铺路」**：`DebugRopeSpawner` 指哪打哪生成绳子，**带朋友走捷径登顶**

---

## 📌 待定功能（随时可加）

- **F11 免摔死**：拦截坠落伤害判定（已确认实现方式，一行补丁的事）
- 自定义假体力数值范围 / 显示模式
- 热键可配置（改 BepInEx 配置文件）
- 「演技模式」一键组合（自动攀爬 + 体力锁 + 假同步）

想搞哪个跟我说！
