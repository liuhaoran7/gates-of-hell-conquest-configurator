# Conquest Configurator for Gates of Hell: Ostfront

A standalone Windows configuration tool for **Conquest Configurator - Campaign, Equipment and Maps**. The Steam Workshop item supplies the game data and a playable preset. This repository provides the configurator source and Windows download.

[Steam 创意工坊 / Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3858269020)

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
