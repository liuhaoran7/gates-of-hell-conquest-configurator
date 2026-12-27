# Conquest Configurator for Gates of Hell: Ostfront

A standalone Windows configuration tool for **Conquest Configurator - Campaign, Equipment and Maps**. The Steam Workshop item supplies the game data and a playable preset. This repository provides the configurator source and Windows download.

[Steam 创意工坊 / Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3858269020)

## v1.0.13 · 自定义作战规模

在「征服设置 → 战役据点数」分别设置小、中、大、非常大四档，默认 6、9、12、18，不含总部。保存应用后新建征服。过多据点可能重叠，游戏上限待验证。

Set campaign points under Campaign for Small, Medium, Large and Very Large. Defaults are 6, 9, 12 and 18, excluding HQs. Apply before starting a new campaign. Large layouts may overlap. Game limits are untested.

## v1.0.12 · 装甲默认 1 倍，更新后请重新应用

全阵营装甲厚度默认 1 倍，不再附带德国装甲覆盖。MOD 或工具更新后请退出游戏，打开新版配置器，核对「装备与视野 → 装甲」，重新点「保存并应用到 Mod」。旧版个人设置会保留。要恢复原始装甲，选「全阵营」并设为 1 倍。需要增强时再调高并应用。

支持同时启用 West-81 和本 MOD，本 MOD 放最后。首次启用后退出游戏，再用工具应用。切换 MOD 前仍需先清理旧兼容文件。

**Armor defaults to 1× for all nations. Reapply after updates.**

Armor defaults to 1× for all nations. No German armor overrides are bundled. After a mod or tool update, exit the game, check Equipment and Sight → Armor in the latest tool, then click Save and Apply. Saved settings carry over. Select All nations and 1× for original armor, or raise the multiplier to generate stronger armor.

Enable West-81 and this mod together, with this mod last. Exit and apply settings in the tool. Clear old overrides before switching mods.

## 重新启用或切换 MOD 前先清理

用过第三方 MOD（如 West-81、Valour）后，重新启用本 MOD 或原组合、换用其他 MOD、改回单独使用本 MOD 前，都要先清理。旧文件可能导致闪退，单点「刷新国家」无法清除。
1. 完全退出游戏。打开 ModConfigurator.exe，点首页顶部「清理第三方兼容文件」并确认。即使已闪退、启用列表为空也能清理。保留已保存的设置，不改其他 MOD 和存档。
2. 进游戏启用所需 MOD，把本 MOD 放最后，点「应用」并退出游戏。
3. 打开配置器，在「装备与视野」点「刷新国家」，核对双方，点「保存并应用到 Mod」。成功后再进游戏。Steam 更新后请重新应用。

## Clear overrides before re-enabling or switching mods

After using third-party mods such as West-81 or Valour, clear overrides before re-enabling this mod or the same combination, switching mods or using this mod alone. Leftover files can cause crashes. Refreshing nations does not remove them.
1. Exit the game. Open ModConfigurator.exe and confirm Clear mod overrides at the top of the home screen. This works after a crash or with an empty mod list. Saved settings, other mods and saves are preserved.
2. Enable the desired mods in game, put this mod last, click Apply and exit.
3. In Equipment and Sight, click Refresh, check both sides and click Save and Apply. Restart the game after success. Reapply after Steam updates.

![配置器首页 / Chinese home screen](home-zh.png)

![English home screen](home-en.png)

## v1.0.9

新增「刷新国家」，按征服对阵表读取国家。改进 West-81 战区和装甲兼容性。

Refresh reads active Conquest factions. Improved West-81 map and armor support.

## v1.0.8

在「装备与视野 → 火箭筒」设置步兵火箭筒及同类无后坐力炮。射程、精度、装填速度和穿深可分别选择全阵营或按国家，均默认 1 倍。消除散布单独设置，默认关闭。一次性铁拳没有装填过程。配置器会扫描已启用 MOD 中的 `set/stuff/bazooka/*.weapon`，按国家调整时跳过无法识别归属的武器。

启动时会在后台查询 GitHub 最新正式发布版。点击顶部「检查更新」可手动检查，出现新版号时点击即可打开发布页。下载新版配置器后退出旧版再运行新版。工具不会自动安装更新。

Open **Equipment and Sight → Launcher** to configure infantry launchers and recoilless weapons. Range, accuracy, reload speed and penetration default to 1×, with separate nation controls. No spread is independent and off by default. Disposable launchers cannot reload. The tool scans active mods for `set/stuff/bazooka/*.weapon`. Nation-specific changes skip unrecognized origins.

The tool checks GitHub for the latest stable release in the background at startup. Click **Updates** to check manually, or click a newer version number to open the release page. Close the old tool before running the downloaded version. Updates are never installed automatically.

## v1.0.7

v1.0.7 支持 Valour 联军、扩展科技树、太平洋战区和补给定义。按装备所属国家应用装甲等倍率。

v1.0.7 supports Valour coalitions, expanded research trees, Pacific maps and supply definitions. Armor follows equipment origin.

## v1.0.6

新战役首次保存后退出游戏。开启己方免费科研时，配置器启动和应用时检查最近的征服存档，经确认后备份并补齐三级防御科技。也可直接在游戏中免费研究。守军数量仍取决于地图与预算。使用 Wunderwaffe 时，每次工坊更新后先重新应用再进入征服。

Exit the game after saving a new campaign. With free research enabled, the tool checks the latest save on startup and apply. Confirm to back up the save and add three defense levels, or research them in game. Guards still depend on the map and budget. With Wunderwaffe, reapply after Workshop updates before loading Conquest.

敌军采购目标为坦克 70%、火炮 10%、步兵 20%。多国混编默认关闭，受游戏可用兵种限制。

Enemy purchase targets are 70% tanks, 10% guns and 20% infantry. Mixed nations are experimental, disabled by default and limited to eligible units.

## 首次使用

1. 在游戏中启用征服模组，放到其他已启用模组之后，再退出游戏。
2. 从 Releases 下载 ModConfigurator.exe。双击启动即可自动查找 Steam 游戏库和已启用的模组副本。无法确定时，选择含 mod.info 的本模组目录，工具会记住手动选择。
3. 工坊物品的目录为 <Steam 库>\steamapps\workshop\content\400750\3858269020。本地版可选择游戏 mods 下的 conquest_horde_alltech。
4. 点击「保存并应用到 Mod」。更换已启用模组后重新应用。顶部可切换中文和英文。

## First use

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
