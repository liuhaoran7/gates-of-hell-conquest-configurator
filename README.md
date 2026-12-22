# Conquest Configurator for Gates of Hell: Ostfront

A standalone Windows configuration tool for **Conquest Configurator - Campaign, Equipment and Maps**. The Steam Workshop item supplies the game data and a playable preset. This repository provides the configurator source and Windows download.

[Steam 创意工坊 / Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3858269020)

![English and Chinese configurator screenshots](banner.jpg)

## v1.0.9

新增「刷新国家」，按征服对阵表读取国家。改进 West-81 战区和装甲兼容性。退出游戏，在「MOD 检测」点「清理第三方兼容文件」，再停用或更换装备 MOD。若已闪退或启用列表为空，也可直接清理。清理保留已保存的参数。

Refresh reads active Conquest factions. Improved West-81 map and armor support. Exit the game and use Mod Compatibility → Clear mod overrides before disabling or replacing equipment mods. This also works after a crash or with an empty load order. Saved preferences are kept.

## v1.0.8

在「装备与视野 → 火箭筒」设置步兵火箭筒及同类无后坐力炮。射程、精度、装填速度和穿深可分别选择全阵营或按国家，均默认 1 倍。消除散布单独设置，默认关闭。一次性铁拳没有装填过程。配置器会扫描已启用 MOD 中的 `set/stuff/bazooka/*.weapon`，按国家调整时跳过无法识别归属的武器。

启动时会在后台查询 GitHub 最新正式发布版。点击顶部「检查更新」可手动检查，出现新版号时点击即可打开发布页。下载新版配置器后退出旧版再运行新版。工具不会自动安装更新。

Open **Equipment and Sight → Launcher** to configure infantry launchers and recoilless weapons. Range, accuracy, reload speed and penetration default to 1×, with separate nation controls. No spread is independent and off by default. Disposable launchers cannot reload. The tool scans active mods for `set/stuff/bazooka/*.weapon`. Nation-specific changes skip unrecognized origins.

The tool checks GitHub for the latest stable release in the background at startup. Click **Updates** to check manually, or click a newer version number to open the release page. Close the old tool before running the downloaded version. Updates are never installed automatically.

## v1.0.7

v1.0.7 支持 Valour 联军、扩展科技树、太平洋战区和补给定义。按装备所属国家应用装甲等倍率。停用 Valour 后请重新选择国家并应用。更换 MOD 后，请先在游戏中应用加载顺序并退出，再运行新版工具保存并应用。

v1.0.7 supports Valour coalitions, expanded research trees, Pacific maps and supply definitions. Armor follows equipment origin. After a mod change, apply the new order in game, exit and reapply in the tool. Select base nations again after disabling Valour.

### 更换 MOD 前后

退出游戏，在「MOD 检测」点「清理第三方兼容文件」，再停用或更换装备 MOD。若已闪退或启用列表为空，也可直接清理。清理保留已保存的参数。

新增、停用、更换 MOD 或调整加载顺序后，即使参数没变，也要用配置器重新应用。Steam 更新本 MOD 或装备包后也请重新应用。
1. 在游戏中启用所需 MOD，将本 MOD 放在最后，点击「应用」，然后完全退出游戏。
2. 打开最新版 ModConfigurator.exe，在「MOD 检测」核对已启用的 MOD 和顺序。在「装备与视野」确认双方国家或联军。
3. 点击「保存并应用到 Mod」，等待成功后再启动游戏进入征服。工具会按当前组合重新生成文件，清理旧覆盖。
停用 Valour 后请改回原版国家。若资源仍是原值或科技带锁，先检查本 MOD 是否还在启用列表。旧战役的初始资源不会自动重置。

### Changing mods

Exit the game and use Mod Compatibility → Clear mod overrides before disabling or replacing equipment mods. This also works after a crash or with an empty load order. Saved preferences are kept.

After adding, removing, replacing or reordering mods, reapply even if your settings have not changed. Also reapply after Steam updates this mod or an equipment pack.
1. Enable the desired mods in game, put this mod last, click Apply and exit the game completely.
2. Open the latest ModConfigurator.exe. Check the load order in Mod Compatibility and select both nations or coalitions in Equipment and Sight.
3. Click Save and Apply. Wait for success before restarting the game and entering Conquest. The tool rebuilds overrides and removes old ones.
After disabling Valour, select base-game nations again. If resources or research look unchanged, verify this mod is still active. Starting resources do not reset in existing campaigns.

## v1.0.6

新战役首次保存后退出游戏。开启己方免费科研时，配置器启动和应用时检查最近的征服存档，经确认后备份并补齐三级防御科技。也可直接在游戏中免费研究。守军数量仍取决于地图与预算。使用 Wunderwaffe 时，每次工坊更新后先重新应用再进入征服。

Exit the game after saving a new campaign. With free research enabled, the tool checks the latest save on startup and apply. Confirm to back up the save and add three defense levels, or research them in game. Guards still depend on the map and budget. With Wunderwaffe, reapply after Workshop updates before loading Conquest.

敌军采购目标为坦克 70%、火炮 10%、步兵 20%。多国混编默认关闭，受游戏可用兵种限制。

Enemy purchase targets are 70% tanks, 10% guns and 20% infantry. Mixed nations are experimental, disabled by default and limited to eligible units.

## 使用方法

1. 在游戏中启用征服模组，放到其他已启用模组之后，再退出游戏。
2. 从 Releases 下载 ModConfigurator.exe。双击启动即可自动查找 Steam 游戏库和已启用的模组副本。无法确定时，选择含 mod.info 的本模组目录，工具会记住手动选择。
3. 工坊物品的目录为 <Steam 库>\steamapps\workshop\content\400750\3858269020。本地版可选择游戏 mods 下的 conquest_horde_alltech。
4. 点击「保存并应用到 Mod」。更换已启用模组后重新应用。顶部可切换中文和英文。

## Usage

1. Enable the conquest mod in the game, place it after the other enabled mods, and exit the game.
2. Download ModConfigurator.exe from Releases. Run the tool to detect Steam libraries and the active mod copy. If prompted, select the mod folder containing mod.info. The tool remembers your selection.
3. The Workshop item uses <Steam library>\steamapps\workshop\content\400750\3858269020. A local copy can use conquest_horde_alltech under the game's mods folder.
4. Select Save and Apply to Mod. Reapply after changing your active mods. Use the language menu to switch between English and Simplified Chinese.

The tool reads local game resources and the active mod list, then writes overrides to the selected mod folder. The optional defense research prompt can back up and update the selected campaign save. Steam can replace the generated overrides during an update. Reapply to restore your settings.

## Build

Use the .NET Framework 4.x C# compiler on Windows. Run this in PowerShell from the repository root.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /r:System.IO.Compression.dll,System.IO.Compression.FileSystem.dll /out:ModConfigurator.exe ModConfigurator.cs
```
