# Alice in Cradle 中文作弊菜单（macOS）

一个面向 macOS 版《Alice in Cradle》0.30i 的自制 **BepInEx 5** 插件：在游戏内按 **F8** 呼出中文作弊菜单。

> 仅用于单机离线游戏。使用前请备份存档。本项目与游戏作者 NanameHacha 无关。

## 功能

- **基础**
  - 查看/回满 HP、MP
  - 加金币（+1,000 / +10,000 / +100,000）
  - 切换免伤、攻击强化、全技能、虚弱、画廊解锁
- **物品**
  - 按中文名或 key 搜索物品
  - 每次给予 1 / 10 / 99 个
  - 给全部物品各 1 个
- **任务**
  - 列出当前任务（`QuestTracker.AProg`）：阶段、描述、是否追踪/已完成、目的地地图
  - 显示当前阶段所需物品与已收集数量
  - 一键给齐该任务所需物品
  - 传送到任务目的地
- **传送**
  - 地图列表来自游戏运行时地图对象与 `m2d/__m2d_list.dat`
  - 默认只显示有游戏本地化地名（`MAP_<key>`）的地图（约 72 张），可切换显示全部（约 280 张）
  - 分类：城镇 / 森林 / 学校 / 山岳 / 家
  - 搜索同时匹配中文地名与 key
  - 传送复用游戏自带的 `_DEBUG_GOTO_MAP` 事件（`evt.EV.stack`）
- **界面**
  - F8 菜单默认放大 1.6 倍；右上角 `A−` / `A+` 可在 1.0–2.6 倍之间调节
- **状态**
  - 列出游戏全部 `SER` 状态，名称来自游戏本地化 `SerTitle_*`
  - 可选等级 Lv.1–Lv.5 或“最高”，时长 10 / 30 / 60 / 300 秒
  - 可对单个状态“施加”或“移除”，也可“清除全部状态”
  - 施加后按选定时长保持：部分状态在游戏里写死了很短的时长（如 HP_REDUCE 52 帧），菜单会持续把 maxt 补回剩余时长，到时自动移除
  - 用 Harmony 拦截 `nel.M2Ser.Cure(SER)`：在选定时长内，游戏按触发条件（如 MP_REDUCE 需要 MP<15%、NEAR_PEE 需要相应状态）清掉菜单施加的状态会被阻止；到时/手动移除才解除

## 实机验证

2026-12-29：用户回报以下功能**已全部实际测试**：

- 基础页的金币、回血、调试开关切换
- 物品页的搜索与给予
- 任务页的任务列表、所需物品、一键给齐、目的地传送
- 传送页的中文地名、分类、按地名搜索
- 状态页的状态列表、施加/移除/清除全部、选定时长强制保持、拦截条件 Cure
- F8 开关、界面缩放（A−/A+）

更早（0.1.x）还通过日志验证过：F8 菜单显示/关闭，地图传送成功（`goto map: city_entrance_rightcave / city_in_baru / city_in_guild_t / city_in_hvn_left2 / debug`）。详见 [状态](#状态)。

## 环境要求

- macOS 版《Alice in Cradle》**0.30i**（游戏目录形如 `.../AliceInCradle Mac ver030/AliceInCradle_ver030.app`）
- [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases)（macOS universal 版）已安装到游戏目录
- 构建需要 .NET SDK（开发时使用 8.0）

其他游戏版本未测试，不保证可用。

## 安装

1. 先安装 BepInEx 5（macOS universal 版）到包含 `AliceInCradle_ver030.app` 的游戏目录。
2. 编译（见下）或直接使用仓库中的 `dist/AICMenu.dll`（0.2.3 构建；校验文件见 `dist/AICMenu.dll.sha256`）。
3. 把 `AICMenu.dll` 放到：
   ```
   <游戏目录>/BepInEx/plugins/AICMenu.dll
   ```
4. 用 BepInEx 的 `run_bepinex.sh` 启动：
   ```bash
   cd "<游戏目录>"
   ./run_bepinex.sh "AliceInCradle_ver030.app"
   ```
   进入游戏后按 **F8**（Mac 笔记本可能需要 **Fn+F8**）开关菜单。
5. 直接双击 `.app` **不会**加载 BepInEx 插件，是原版启动。

## 构建

```bash
# 需要先安装 BepInEx（csproj 会从 GameDir 引用 BepInEx、0Harmony、游戏 DLL）
dotnet build AICMenuPlugin/AICMenuPlugin.csproj -c Release \
  -p:GameDir="/path/to/AliceInCradle Mac ver030/"

cp AICMenuPlugin/bin/Release/netstandard2.1/AICMenu.dll \
   "/path/to/AliceInCradle Mac ver030/BepInEx/plugins/"
```

`GameDir` 必须以 `AliceInCradle_ver030.app` 的上一级目录为准；也可以用环境变量 `AIC_GAME_DIR` 指定。

## 实现方式

- BepInEx 5 插件（`BepInEx.BaseUnityPlugin`）通过 Harmony 给 `XX.ActiveDebugger.Start` 加 postfix。
- postfix 里新建 `DontDestroyOnLoad` 的 `AICMenuHost`，由它驱动菜单的 Update / OnGUI / F8 输入（直接把菜单逻辑挂在 BepInEx 插件对象上时没有收到 Unity 回调，所以用了这个 host）。
- 菜单用 OnGUI 绘制，中文字体来自 macOS 的 `PingFang SC` / `Hiragino Sans GB` 等。
- 传送调用 `evt.EV.stack("_DEBUG_GOTO_MAP", 0, -1, new[]{ mapKey }, null)`。
- 地图中文名通过 `XX.TX.Get("MAP_" + key, "")` 读取游戏本地化。
- 菜单打开时强制显示鼠标并额外画红色十字准星（游戏内平时会隐藏鼠标）。

## 状态

- 2026-12-29：用户回报**全部功能已完成实际测试**（基础、物品、任务、传送、状态与强制保持、界面缩放）。
- 早期日志验证：F8 菜单打开/关闭；地图传送（`goto map: city_entrance_rightcave / city_in_baru / city_in_guild_t / city_in_hvn_left2 / debug`）。
- 已知限制：不同小版本之间游戏内部类/方法可能变化；升级游戏后可能需要调整。部分剧情锁场景直接传送可能黑屏或剧情状态异常，请先存档。
- 菜单会改变游戏状态 / 任务 / 地图位置，使用前请备份存档。

## 参考 / 致谢

- [BepInEx](https://github.com/BepInEx/BepInEx) — 插件底座
- [Harmony](https://github.com/pardeike/Harmony)（BepInEx 自带 0Harmony）
- [AICTrainer](https://github.com/ZZCYUN/AICTrainer) — 参考了地图传送的 `_DEBUG_GOTO_MAP` 调用方式与若干 API 线索
- [BetterExperience](https://github.com/mosuka136/AliceInCradleMod) — 逆向调研参考（未使用/分发其代码或二进制）
- [CradleLoader](https://github.com/AAAA9731/CradleLoader) — 调研参考

## License

MIT，见 [LICENSE](LICENSE)。游戏本体及游戏素材版权归原作者所有，本仓库不包含游戏文件。
