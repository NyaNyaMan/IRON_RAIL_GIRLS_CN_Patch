# IRON RAIL GIRLS（铁道少女）简体中文汉化补丁

基于 **BepInEx 5 + Harmony** 制作的 [IRON RAIL GIRLS](https://store.steampowered.com/app/938970/)（Steam AppID: `938970`，Unity `6000.3.6f1` Mono x64）简体中文外挂式汉化补丁。

> **正版与安全声明**
> - 本项目**绝不修改游戏任何原始文件**，Steam 文件完整性验证 100% 通过。
> - 本项目**不包含任何游戏本体文件或脱离正版验证的组件**，必须依赖 Steam 正版游戏运行。
> - 不拦截、不修改 `steam_api64.dll`、`SteamManager`、`SteamAchievements` 及 `SteamLeaderboard`，**100% 正常解锁 Steam 成就、同步云存档与上传无尽模式排行榜**。

---

## 汉化效果预览

**基地界面与菜单路牌**
![基地界面与菜单路牌](docs/previews/base_menu.jpg)

**关卡选择与勋章说明**
![关卡选择与勋章说明](docs/previews/stage_select.jpg)

**战斗 Boss 警报与剧情对白**
![战斗 Boss 警报与剧情对白](docs/previews/combat_dialogue.jpg)

---

## 下载与安装

请前往本仓库右侧 **[Releases](../../releases)** 页面下载最新的 `IRON_RAIL_GIRLS_CN_Patch_v1.0.zip`（Release 附件已整合好 BepInEx 运行时、汉化插件、词库与开源字体）。

### Windows 安装步骤
1. 在 Steam 库中右键 **IRON RAIL GIRLS** -> **管理** -> **浏览本地文件**，打开游戏根目录（包含 `IRON RAIL GIRLS.exe` 的文件夹）。
2. 将下载的压缩包内全部文件（`winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`BepInEx` 文件夹等）直接解压覆盖到游戏根目录。
3. 通过 Steam 正常启动游戏即可生效（默认启用简体中文）。

### Steam Deck / Linux（Proton）安装步骤
1. 同样将补丁全部文件解压至游戏根目录。
2. 在 Steam 中右键游戏 -> **属性** -> **通用** -> **启动选项**，填写：
   ```text
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```
3. 正常启动游戏即可生效。

### 卸载还原
- 双击游戏根目录下的 `卸载汉化.bat`，或手动删除 `winhttp.dll`、`doorstop_config.ini`、`.doorstop_version` 与 `BepInEx` 文件夹即可彻底还原。
- 补丁不会向游戏原版配置文件写入非法语言代码，卸载后原版日/英文可无损恢复。

---

## 汉化特性
- **完整文本覆盖**：
  - 全部 146 条主线剧情对白与角色名称
  - 标题菜单、存档槽位、设置菜单、商店（车辆增设 / 车辆强化 / 消耗装备）、道具说明及解锁弹窗
  - 基地界面 22 条角色互动闲聊气泡
  - 全部 14 个关卡简报（含 Stage 0 教程、Stage EX 与无尽模式）、勋章条件、Boss 名称、战斗 HUD、结算与无尽模式 Steam 排行榜界面
- **三语自由切换**：在游戏 **「设置 -> 系统设置 -> 语言」** 中新增「简体中文」选项，可随时在 `日本語 / ENGLISH / 简体中文` 间无缝切换。
- **内置开源字体**：随 Release 附带 `Noto Sans SC Medium`（SIL OFL 1.1），运行时一次性预烘焙字库图集，消除 D3D12 动态图集压力与缺字方块。

---

## 常见问题排查
- **Q：解压后进游戏仍是日文或英文，汉化未生效？**
  - 请先检查游戏根目录下是否存在 `winhttp.dll`。该文件为 BepInEx 的加载入口，部分杀毒软件或 Windows 安全中心可能会误报隔离；如被拦截，请在安全中心保护历史记录中恢复并添加信任即可。
- **Q：如何反馈漏翻、文本建议或报错？**
  - 启动一次游戏后，游戏目录会生成 `BepInEx\LogOutput.log`，提交 Issue 时请一并附上该日志与截图。

---

## 仓库结构与自行编译

```text
├── docs/
│   └── previews/            # 仓库展示用汉化效果预览图
├── plugin/                  # BepInEx 5 + Harmony C# 插件源码 (.NET Standard 2.1)
├── translations/
│   ├── dialogue.csv         # 146 条剧情对话及角色名译文
│   └── ui_and_data.json     # UI、关卡简报、商店、闲聊、Boss 名及代码文本译文
├── LICENSE                  # 插件代码 MIT 协议
└── README.md
```

如需自行编译插件（需安装 .NET SDK）：
```bash
# 将 BepInEx 5.4.23.x core DLL 放在 deps/bepinex/BepInEx/core 下，或通过 -p:BepInExCoreDir=... 指定
dotnet build plugin/IronRailGirls.ChinesePatch.csproj -c Release -p:GameManagedDir="<你的游戏根目录>/IRON RAIL GIRLS_Data/Managed"
```

---

## 开源组件致谢与免责声明
- **游戏版权**：游戏本体版权归开发商 **TriTreeGames** 所有，请通过 Steam 等正规渠道支持正版。
- **免责声明**：本补丁为非营利爱好者作品，仅供正版玩家学习交流与个人游玩使用，禁止用于任何商业用途、收费打包或与盗版资源捆绑传播。如官方推出官方中文或认为本补丁存在不妥之处，联系后将第一时间下架。
- **第三方开源组件**：
  - [BepInEx](https://github.com/BepInEx/BepInEx)（v5.4.23.6，LGPL-2.1）
  - [HarmonyX / 0Harmony](https://github.com/BepInEx/HarmonyX)（MIT）
  - [Noto Sans SC](https://github.com/notofonts/noto-cjk)（Medium，SIL Open Font License 1.1）
