# Conquest Configurator for Gates of Hell: Ostfront

A standalone Windows configuration tool for **Conquest Configurator - Campaign, Equipment and Maps**. The Steam Workshop item supplies the game data and a playable preset. This repository provides the configurator source and Windows download.

[Steam 创意工坊 / Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3858269020)

![English and Chinese configurator screenshots](banner.jpg)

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
