using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("1.0.13.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]
namespace ConquestModConfigurator
{
    internal static class UiLanguage
    {
        [ThreadStatic] public static bool English;

        public static string Text(string chinese, string english)
        {
            return English ? english : chinese;
        }
    }

    internal static class ModInstallation
    {
        public const string WorkshopItem = "3858269020";
        private const string GameName = "Call to Arms - Gates of Hell";

        private const string LocalName = "conquest_horde_alltech";
        private static readonly string LastFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ConquestConfigurator", "selected-mod.txt");

        private static string ReadOptional(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : ""; }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }

        internal static bool ValidFolder(string path)
        {
            if (!Directory.Exists(path) || !File.Exists(Path.Combine(path, "mod.info"))) return false;
            if (WorkshopSteamApps(path) == null &&
                !new DirectoryInfo(path).Name.Equals(LocalName, StringComparison.OrdinalIgnoreCase)) return false;
            return ModBuilder.FindPak(path, "gamelogic.pak") != null &&
                   ModBuilder.FindPak(path, "properties.pak") != null;
        }

        private static IEnumerable<string> SteamRoots()
        {
            foreach (string key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam" })
            {
                string root;
                try
                {
                    root = Microsoft.Win32.Registry.GetValue(key,
                        key.StartsWith("HKEY_CURRENT_USER") ? "SteamPath" : "InstallPath", null) as string;
                }
                catch (System.Security.SecurityException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                catch (IOException) { continue; }
                if (Directory.Exists(root)) yield return root;
            }
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        }

        internal static string Detect(IEnumerable<string> roots, string remembered, Func<string,string> options)
        {
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                if (!Directory.Exists(root) || !libraries.Add(Path.GetFullPath(root))) continue;
                string vdf = ReadOptional(Path.Combine(root, "steamapps", "libraryfolders.vdf"));
                foreach (Match match in Regex.Matches(vdf, @"(?im)^\s*""(?:path|\d+)""\s+""([^""]+)"""))
                {
                    string path = match.Groups[1].Value.Replace(@"\\", @"\");
                    if (Directory.Exists(path) && Path.IsPathRooted(path)) libraries.Add(Path.GetFullPath(path));
                }
            }
            var copies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ValidFolder(remembered)) copies.Add(remembered);
            foreach (string root in libraries)
            {
                string apps = Path.Combine(root, "steamapps");
                string local = Path.Combine(apps, "common", GameName, "mods", LocalName);
                string workshop = Path.Combine(apps, "workshop", "content", "400750", WorkshopItem);
                if (ValidFolder(local)) copies.Add(local);
                if (ValidFolder(workshop)) copies.Add(workshop);
            }
            var active = new List<string>();
            foreach (string copy in copies)
            {
                string text = Regex.Replace(ReadOptional(options(copy)), @"(?m);[^\r\n]*", "");
                Match mods = Regex.Match(text, @"(?is)\{mods\b([^{}]*)\}");
                foreach (Match item in Regex.Matches(mods.Groups[1].Value, @"""([^""]+)"""))
                {
                    if (!IsThisMod(copy, Regex.Replace(item.Groups[1].Value, @":\d+$", ""))) continue;
                    active.Add(copy);
                    break;
                }
            }
            if (active.Count > 0) copies = new HashSet<string>(active, StringComparer.OrdinalIgnoreCase);
            if (copies.Contains(remembered)) return remembered;
            if (copies.Count == 1) foreach (string copy in copies) return copy;
            // A subscribed replacement may be installed before the game saves its new load order.
            if (active.Count == 0)
            {
                string workshop = null;
                foreach (string copy in copies)
                {
                    if (WorkshopSteamApps(copy) == null) continue;
                    if (workshop != null) return null;
                    workshop = copy;
                }
                return workshop;
            }
            return null;
        }

        internal static string Locate(bool interactive)
        {
            string found = Detect(SteamRoots(), ReadOptional(LastFolder).Trim(), dir => GameProfiles.FindOptions(dir));
            if (found != null || !interactive) return found;
            using (var picker = new FolderBrowserDialog())
            {
                picker.Description = "请选择征服模组目录（包含 mod.info） / Select the Conquest mod folder containing mod.info.";
                picker.ShowNewFolderButton = false;
                while (picker.ShowDialog() == DialogResult.OK)
                {
                    if (!ValidFolder(picker.SelectedPath))
                    {
                        MessageBox.Show("请检查模组目录和游戏资源 / Check the mod folder and game archives.");
                        continue;
                    }
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(LastFolder));
                        File.WriteAllText(LastFolder, picker.SelectedPath);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    return picker.SelectedPath;
                }
            }
            return null;
        }


        public static string WorkshopSteamApps(string modDir)
        {
            var item = new DirectoryInfo(modDir);
            if (item.Name != WorkshopItem) return null;
            var app = item.Parent;
            var content = app == null ? null : app.Parent;
            var workshop = content == null ? null : content.Parent;
            var steamApps = workshop == null ? null : workshop.Parent;
            if (steamApps == null || app.Name != "400750" ||
                !content.Name.Equals("content", StringComparison.OrdinalIgnoreCase) ||
                !workshop.Name.Equals("workshop", StringComparison.OrdinalIgnoreCase) ||
                !steamApps.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase))
                return null;
            return steamApps.FullName;
        }

        public static string UserPath(string modDir, string fileName)
        {
            string folder = modDir;
            if (WorkshopSteamApps(modDir) != null)
                folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ConquestConfigurator", WorkshopItem);
            return Path.Combine(folder, fileName);
        }

        public static ModConfig LoadConfig(string modDir)
        {
            string path = UserPath(modDir, "mod_config.ini");
            if (!File.Exists(path)) path = Path.Combine(modDir, "mod_config.ini");
            return ModConfig.LoadIni(path);
        }

        public static bool IsThisMod(string modDir, string key)
        {
            return key.Equals(new DirectoryInfo(modDir).Name, StringComparison.OrdinalIgnoreCase) ||
                (WorkshopSteamApps(modDir) != null && key.Equals("mod_" + WorkshopItem, StringComparison.OrdinalIgnoreCase));
        }

        public static string WorkshopGamePak(string modDir, string pakName)
        {
            string steamApps = WorkshopSteamApps(modDir);
            if (steamApps == null) return null;
            string candidate = Path.Combine(steamApps, "common", GameName, "resource", pakName);
            return File.Exists(candidate) ? candidate : null;
        }
    }

    internal static class GameProfiles
    {
        public const string ChoiceFile = "mod_options_path.txt";

        public static string DefaultRoot(string documents)
        {
            return Path.Combine(documents, "My Games", "gates of hell", "profiles");
        }

        public static string FindOptions(string modDir, string profiles = null)
        {
            if (!String.IsNullOrWhiteSpace(profiles)) return NewestOptions(new[] { profiles });

            string choice = ModInstallation.UserPath(modDir, ChoiceFile);
            try
            {
                if (File.Exists(choice))
                {
                    string selected = File.ReadAllText(choice).Trim();
                    if (Path.GetFileName(selected).Equals("options.set", StringComparison.OrdinalIgnoreCase) &&
                        File.Exists(selected)) return selected;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }

            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (!String.IsNullOrWhiteSpace(documents)) roots.Add(DefaultRoot(documents));
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!String.IsNullOrWhiteSpace(home)) roots.Add(DefaultRoot(Path.Combine(home, "Documents")));
            foreach (string variable in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" })
            {
                string sync = Environment.GetEnvironmentVariable(variable);
                if (!String.IsNullOrWhiteSpace(sync)) roots.Add(DefaultRoot(Path.Combine(sync, "Documents")));
            }
            return NewestOptions(roots);
        }

        private static string NewestOptions(IEnumerable<string> roots)
        {
            FileInfo newest = null;
            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                try
                {
                    foreach (string profile in Directory.GetDirectories(root))
                    {
                        var candidate = new FileInfo(Path.Combine(profile, "options.set"));
                        if (candidate.Exists && (newest == null || candidate.LastWriteTimeUtc > newest.LastWriteTimeUtc))
                            newest = candidate;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return newest == null ? null : newest.FullName;
        }
    }

    public class ModConfig
    {
        public const int MaxResource = 999999;
        public const int MaxRangeAccuracy = 20;
        public static int StatLimit(int index) { return index % 3 == 2 ? 5 : MaxRangeAccuracy; }
        // Conquest AI
        public static readonly string[] SizeNames = { "Short", "Normal", "Long", "VeryLong" };
        public static readonly int[][] DefaultColumns = {
            new[] {1,1,2,1,1}, new[] {1,2,3,2,1}, new[] {1,2,3,3,2,1}, new[] {2,3,4,4,3,2}
        };
        public static readonly int[] DefaultPoints = { 6, 9, 12, 18 };
        public readonly int[] CampaignPoints = (int[])DefaultPoints.Clone();

        public static int LimitPoints(int index, int value)
        {
            return Math.Max(DefaultColumns[index].Length, value);
        }

        public int DefenseMinutes = 30, EnemyUnitLimit = 0;
        public bool DisableMapHaze;
        public int AllyRank, AllyTanks;
        public double AllyDefenseScale = 1;
        public double EnemyScale = 4.0;
        public double EnemyGarrisonScale = 1.0, EnemyResponseScale = 1.0;
        public double AttackWaveScale = 2.0;
        public double WaveIntervalScale = 1.0;
        public double CounterattackScale = 1.5;
        public int SpawnIntervalMs = 400;
        public bool AllTechUnlock = true;
        public static readonly string[] AiNations = { "ger", "rus", "usa", "eng", "fin", "fra", "hun", "ita", "jap", "pol", "uk", "usaf", "frg", "sov", "prc", "csa" };
        public static string[] Members(string id)
        {
            switch (id.ToLowerInvariant())
            {
                case "allies": return new[] { "rus", "uk", "usaf" };
                case "axis": return new[] { "ger", "ita", "jap" };
                case "ost": return new[] { "ger", "hun" };
                case "gerita": return new[] { "ger", "ita" };
                case "itahun": return new[] { "ita", "hun" };
                case "frabri": return new[] { "fra", "uk" };
                case "usuk": return new[] { "usaf", "uk" };
                case "enus": return new[] { "eng", "usa" };
                default: return new[] { id };
            }
        }
        public static bool Includes(string id, string nation)
        {
            return id.Equals(nation, StringComparison.OrdinalIgnoreCase) ||
                Array.Exists(Members(id), code => code.Equals(nation, StringComparison.OrdinalIgnoreCase));
        }
        public bool AiRatioEnabled = true;
        public int AiTankPercent = 70, AiGunPercent = 10, AiInfantryPercent = 20;
        public int AiNationMask;

        public int UnitBiasMode = 1; // 0=原版均衡, 1=偏中高端, 2=极致重甲精锐

        // Player Resources & Resupply
        public bool PlayerAllTechUnlock = true;
        public int VeteranCap = 8;
        public int PlayerStageCP = 200;    // 每阶段预备部队上限 (I~V 和星标火力支援共用)
        public int PlayerGlobalMaxCP = 1200; // 总预备队数量上限 (GlobalMaxCP)
        public int PlayerStartMP = 3000;   // 援军/资金 (MP)
        public int PlayerStartAP = 5000;   // 弹药 (AP)
        public int PlayerStartSP = 10;     // 火力支援 (SP)
        public int PlayerStartRP = 999;    // 科研点数量 (RP)
        public int AmmoTruckRadius = 30;
        public bool AmmoTruckUnlimited = true;

        // Weapons (default: Unified recommended)
        public static readonly string[] ExtraKeys = { "Rifle", "Sniper", "Smg", "Pistol", "MG", "Mortar", "Launcher" };
        public static readonly string[] Stats = { "Range", "Acc", "Reload" };
        public readonly bool[] ByNation = new bool[22];
        public readonly double[] Own = new double[22], Other = new double[22];
        public ModConfig()
        {
            for (int i = 0; i < Own.Length; i++) Own[i] = Other[i] = 1;
        }
        public double ExtraScale(int group, int stat, string nation)
        {
            int i = group * 3 + stat;
            return Scale(ByNation[i], nation, Own[i], Other[i]);
        }
        private static string Key(int i) { return i == 21 ? "LauncherPen" : ExtraKeys[i / 3] + Stats[i % 3]; }
        public static readonly string[] ArmorKeys = { "Armor", "TankPen", "ArtyPen" };
        public readonly bool[] ArmorSplit = new bool[3];
        public readonly double[] ArmorOwn = { 1, 1, 1 }, ArmorOther = { 1, 1, 1 };
        public double ArmorFactor(int i, string nation)
        {
            return Scale(ArmorSplit[i], nation, ArmorOwn[i], ArmorOther[i]);
        }
        public bool ArmorEnabled(int i) { return ArmorOwn[i] != 1 || (ArmorSplit[i] && ArmorOther[i] != 1); }
        public bool SplitByNation { get { return Array.IndexOf(ArmorSplit, true) >= 0 || Array.IndexOf(ByNation, true) >= 0 || SplitTankRange || SplitTankAcc || SplitTankReload || SplitArtyRange || SplitArtyAcc || SplitArtyReload; } }
        public bool SplitTankRange;
        public bool SplitTankAcc;
        public bool SplitTankReload;
        public bool SplitArtyRange;
        public bool SplitArtyAcc;
        public bool SplitArtyReload;

        public double Scale(bool split, string nation, double player, double enemy)
        {
            if (!split || Includes(PlayerNation, nation)) return player;
            return Includes(EnemyNation, nation) ? enemy : 1.0;
        }
        public string PlayerNation = "ger";
        public string EnemyNation = "rus";

        public double PlayerTankRange = 1.0;
        public double PlayerTankAcc = 1.0;
        public double PlayerTankReload = 1.0;
        public double PlayerArtyRange = 1.0;
        public double PlayerArtyAcc = 1.0;
        public double PlayerArtyReload = 1.0;

        public double EnemyTankRange = 1.0;
        public double EnemyTankAcc = 1.0;
        public double EnemyTankReload = 1.0;
        public double EnemyArtyRange = 1.0;
        public double EnemyArtyAcc = 1.0;
        public double EnemyArtyReload = 1.0;

        // Optional global difficulty accuracy
        public bool EnableGlobalDiffAcc = false;
        public static readonly string[] VisionNames = { "Tank", "Arty", "Infantry" };
        public readonly bool[] VisionSync = new bool[3];
        public readonly double[] VisionManual = { 1, 1, 1 };
        public double VisionFactor(int index)
        {
            if (!VisionSync[index]) return VisionManual[index];
            return index == 0 ? PlayerTankRange : index == 1 ? PlayerArtyRange : Own[0];
        }

        public int LauncherSpreadMode;
        public int NoSpreadMode; // 0 off, 1 selected player nation, 2 all
        public bool NoSpread(string nation)
        {
            return NoSpreadMode == 2 || (NoSpreadMode == 1 && Includes(PlayerNation, nation));
        }
        public double PlayerGlobalAcc = 1.0;
        public double EnemyGlobalAcc = 1.0;

        public void SaveIni(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("; Conquest Horde & Weapon Mod Config");
            sb.AppendLine("DefenseMinutes=" + DefenseMinutes);
            for (int i = 0; i < SizeNames.Length; i++)
                sb.AppendLine("CampaignPoints" + SizeNames[i] + "=" + CampaignPoints[i]);
            sb.AppendLine("DisableMapHaze=" + (DisableMapHaze ? "1" : "0"));
            sb.AppendLine("EnemyUnitLimit=" + EnemyUnitLimit);
            sb.AppendLine("AllyRank=" + AllyRank);
            sb.AppendLine("AllyTanks=" + AllyTanks);
            sb.AppendLine("AllyDefenseScale=" + AllyDefenseScale.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyGarrisonScale=" + EnemyGarrisonScale.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyResponseScale=" + EnemyResponseScale.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyScale=" + EnemyScale.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("AttackWaveScale=" + AttackWaveScale.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("WaveIntervalScale=" + WaveIntervalScale.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("CounterattackScale=" + CounterattackScale.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("SpawnIntervalMs=" + SpawnIntervalMs.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("AllTechUnlock=" + (AllTechUnlock ? "1" : "0"));
            sb.AppendLine("AiRatioEnabled=" + (AiRatioEnabled ? "1" : "0"));
            sb.AppendLine("AiTankPercent=" + AiTankPercent.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("AiGunPercent=" + AiGunPercent.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("AiInfantryPercent=" + AiInfantryPercent.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("AiNationMask=" + AiNationMask.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("UnitBiasMode=" + UnitBiasMode.ToString(CultureInfo.InvariantCulture));

            sb.AppendLine("PlayerAllTechUnlock=" + (PlayerAllTechUnlock ? "1" : "0"));
            sb.AppendLine("VeteranCap=" + VeteranCap);
            sb.AppendLine("PlayerStageCP=" + PlayerStageCP.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerGlobalMaxCP=" + PlayerGlobalMaxCP.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerStartMP=" + PlayerStartMP.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerStartAP=" + PlayerStartAP.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerStartSP=" + PlayerStartSP.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerStartRP=" + PlayerStartRP.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("AmmoTruckRadius=" + AmmoTruckRadius.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("AmmoTruckUnlimited=" + (AmmoTruckUnlimited ? "1" : "0"));

            sb.AppendLine("SplitTankRange=" + (SplitTankRange ? "1" : "0"));
            sb.AppendLine("SplitTankAcc=" + (SplitTankAcc ? "1" : "0"));
            sb.AppendLine("SplitTankReload=" + (SplitTankReload ? "1" : "0"));
            sb.AppendLine("SplitArtyRange=" + (SplitArtyRange ? "1" : "0"));
            sb.AppendLine("SplitArtyAcc=" + (SplitArtyAcc ? "1" : "0"));
            sb.AppendLine("SplitArtyReload=" + (SplitArtyReload ? "1" : "0"));
            sb.AppendLine("PlayerNation=" + PlayerNation);
            sb.AppendLine("EnemyNation=" + EnemyNation);
            sb.AppendLine("PlayerTankRange=" + PlayerTankRange.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerTankAcc=" + PlayerTankAcc.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerTankReload=" + PlayerTankReload.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerArtyRange=" + PlayerArtyRange.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerArtyAcc=" + PlayerArtyAcc.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("PlayerArtyReload=" + PlayerArtyReload.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyTankRange=" + EnemyTankRange.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyTankAcc=" + EnemyTankAcc.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyTankReload=" + EnemyTankReload.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyArtyRange=" + EnemyArtyRange.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyArtyAcc=" + EnemyArtyAcc.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyArtyReload=" + EnemyArtyReload.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnableGlobalDiffAcc=" + (EnableGlobalDiffAcc ? "1" : "0"));
            for (int i = 0; i < VisionNames.Length; i++)
            {
                sb.AppendLine("Split" + ArmorKeys[i] + "=" + (ArmorSplit[i] ? "1" : "0"));
                sb.AppendLine("Player" + ArmorKeys[i] + "=" + ArmorOwn[i].ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Enemy" + ArmorKeys[i] + "=" + ArmorOther[i].ToString(CultureInfo.InvariantCulture));
                sb.AppendLine(VisionNames[i] + "VisionSync=" + (VisionSync[i] ? "1" : "0"));
                sb.AppendLine(VisionNames[i] + "Vision=" + VisionManual[i].ToString(CultureInfo.InvariantCulture));
            }
            sb.AppendLine("LauncherSpreadMode=" + LauncherSpreadMode);
            sb.AppendLine("NoSpreadMode=" + NoSpreadMode);
            sb.AppendLine("PlayerGlobalAcc=" + PlayerGlobalAcc.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("EnemyGlobalAcc=" + EnemyGlobalAcc.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < Own.Length; i++)
            {
                sb.AppendLine("Split" + Key(i) + "=" + (ByNation[i] ? "1" : "0"));
                sb.AppendLine("Player" + Key(i) + "=" + Own[i].ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Enemy" + Key(i) + "=" + Other[i].ToString(CultureInfo.InvariantCulture));
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        public static ModConfig LoadIni(string path)
        {
            var cfg = new ModConfig();
            if (!File.Exists(path)) return cfg;

            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            // Migrate the old shared switch first. Individual options always take priority.
            foreach (string raw in lines)
                if (Regex.IsMatch(raw, @"^\s*SplitByNation\s*=\s*(1|true)\s*$", RegexOptions.IgnoreCase))
                    cfg.SplitTankRange = cfg.SplitTankAcc = cfg.SplitTankReload = cfg.SplitArtyRange = cfg.SplitArtyAcc = cfg.SplitArtyReload = true;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();

                double d;
                int n;
                for (int i = 0; i < cfg.Own.Length; i++)
                {
                    if (key == "Split" + Key(i)) cfg.ByNation[i] = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                    if (key == "Player" + Key(i) && TryDouble(val, out d)) cfg.Own[i] = Clamp(d, 0.25, StatLimit(i));
                    if (key == "Enemy" + Key(i) && TryDouble(val, out d)) cfg.Other[i] = Clamp(d, 0.25, StatLimit(i));
                }
                for (int i = 0; i < VisionNames.Length; i++)
                {
                    if (key == "Split" + ArmorKeys[i]) cfg.ArmorSplit[i] = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                    if (key == "Player" + ArmorKeys[i] && TryDouble(val, out d) && !double.IsNaN(d)) cfg.ArmorOwn[i] = Clamp(d, 0.25, 20);
                    if (key == "Enemy" + ArmorKeys[i] && TryDouble(val, out d) && !double.IsNaN(d)) cfg.ArmorOther[i] = Clamp(d, 0.25, 20);
                    if (key == VisionNames[i] + "VisionSync") cfg.VisionSync[i] = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                    if (key == VisionNames[i] + "Vision" && TryDouble(val, out d) && !double.IsNaN(d))
                        cfg.VisionManual[i] = Clamp(d, 0.25, MaxRangeAccuracy);
                }
                switch (key)
                {
                    case "DisableMapHaze": cfg.DisableMapHaze = val=="1" || val.Equals("true",StringComparison.OrdinalIgnoreCase); break;
                    case "CampaignPointsShort":
                    case "CampaignPointsNormal":
                    case "CampaignPointsLong":
                    case "CampaignPointsVeryLong":
                        int size = Array.IndexOf(SizeNames, key.Substring("CampaignPoints".Length));
                        if (int.TryParse(val, out n)) cfg.CampaignPoints[size] = LimitPoints(size, n);
                        break;
                    case "DefenseMinutes": if (int.TryParse(val, out n)) cfg.DefenseMinutes = Math.Max(1, Math.Min(180,n)); break;
                    case "EnemyUnitLimit": if (int.TryParse(val, out n)) cfg.EnemyUnitLimit = Math.Max(0, Math.Min(999999,n)); break;
                    case "AllyRank": if (int.TryParse(val,out n)) cfg.AllyRank=Math.Max(0,Math.Min(8,n)); break;
                    case "AllyTanks": if (int.TryParse(val,out n)) cfg.AllyTanks=Math.Max(0,Math.Min(100,n)); break;
                    case "AllyDefenseScale": if (TryDouble(val, out d) && !double.IsNaN(d)) cfg.AllyDefenseScale = Clamp(d,0,20); break;
                    case "EnemyGarrisonScale": if (TryDouble(val,out d) && !double.IsNaN(d)) cfg.EnemyGarrisonScale=Clamp(d,0.25,20); break;
                    case "EnemyResponseScale": if (TryDouble(val,out d) && !double.IsNaN(d)) cfg.EnemyResponseScale=Clamp(d,0.25,20); break;
                    case "EnemyScale": if (TryDouble(val, out d)) cfg.EnemyScale = Clamp(d, 0.5, 20.0); break;
                    case "AttackWaveScale": if (TryDouble(val, out d)) cfg.AttackWaveScale = Clamp(d, 0.5, 10.0); break;
                    case "WaveIntervalScale": if (TryDouble(val, out d)) cfg.WaveIntervalScale = Clamp(d, 0.1, 5.0); break;
                    case "CounterattackScale": if (TryDouble(val, out d)) cfg.CounterattackScale = Clamp(d, 0.5, 5.0); break;
                    case "SpawnIntervalMs": if (int.TryParse(val, out n)) cfg.SpawnIntervalMs = Math.Max(100, Math.Min(3000, n)); break;
                    case "AllTechUnlock": cfg.AllTechUnlock = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase)); break;
                    case "AiRatioEnabled": cfg.AiRatioEnabled = val != "0"; break;
                    case "AiTankPercent": if (int.TryParse(val, out n)) cfg.AiTankPercent = Math.Max(0, Math.Min(100, n)); break;
                    case "AiGunPercent": if (int.TryParse(val, out n)) cfg.AiGunPercent = Math.Max(0, Math.Min(100, n)); break;
                    case "AiInfantryPercent": if (int.TryParse(val, out n)) cfg.AiInfantryPercent = Math.Max(0, Math.Min(100, n)); break;
                    case "AiNationMask": if (int.TryParse(val, out n) && n >= 0 && n < (1 << AiNations.Length)) cfg.AiNationMask = n; break;
                    case "UnitBiasMode": if (int.TryParse(val, out n)) cfg.UnitBiasMode = Math.Max(0, Math.Min(2, n)); break;

                    case "PlayerAllTechUnlock": cfg.PlayerAllTechUnlock = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase)); break;
                    case "VeteranCap": if (int.TryParse(val, out n)) cfg.VeteranCap = Math.Max(8, Math.Min(15, n)); break;
                    case "PlayerStageCP": if (int.TryParse(val, out n)) cfg.PlayerStageCP = Math.Max(50, Math.Min(5000, n)); break;
                    case "PlayerGlobalMaxCP": if (int.TryParse(val, out n)) cfg.PlayerGlobalMaxCP = Math.Max(100, Math.Min(MaxResource, n)); break;
                    case "PlayerStartMP": if (int.TryParse(val, out n)) cfg.PlayerStartMP = Math.Max(500, Math.Min(MaxResource, n)); break;
                    case "PlayerStartAP": if (int.TryParse(val, out n)) cfg.PlayerStartAP = Math.Max(500, Math.Min(MaxResource, n)); break;
                    case "PlayerStartSP": if (int.TryParse(val, out n)) cfg.PlayerStartSP = Math.Max(0, Math.Min(MaxResource, n)); break;
                    case "PlayerStartRP": if (int.TryParse(val, out n)) cfg.PlayerStartRP = Math.Max(0, Math.Min(MaxResource, n)); break;
                    case "AmmoTruckRadius": if (int.TryParse(val, out n)) cfg.AmmoTruckRadius = Math.Max(12, Math.Min(300, n)); break;
                    case "AmmoTruckUnlimited": cfg.AmmoTruckUnlimited = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase)); break;

                    case "SplitTankRange": cfg.SplitTankRange = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                    case "SplitTankAcc": cfg.SplitTankAcc = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                    case "SplitTankReload": cfg.SplitTankReload = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                    case "SplitArtyRange": cfg.SplitArtyRange = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                    case "SplitArtyAcc": cfg.SplitArtyAcc = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                    case "SplitArtyReload": cfg.SplitArtyReload = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                    case "PlayerNation": cfg.PlayerNation = val; break;
                    case "EnemyNation": cfg.EnemyNation = val; break;
                    case "PlayerTankRange": if (TryDouble(val, out d)) cfg.PlayerTankRange = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "PlayerTankAcc": if (TryDouble(val, out d)) cfg.PlayerTankAcc = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "PlayerTankReload": if (TryDouble(val, out d)) cfg.PlayerTankReload = Clamp(d, 0.25, 5.0); break;
                    case "PlayerArtyRange": if (TryDouble(val, out d)) cfg.PlayerArtyRange = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "PlayerArtyAcc": if (TryDouble(val, out d)) cfg.PlayerArtyAcc = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "PlayerArtyReload": if (TryDouble(val, out d)) cfg.PlayerArtyReload = Clamp(d, 0.25, 5.0); break;
                    case "EnemyTankRange": if (TryDouble(val, out d)) cfg.EnemyTankRange = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "EnemyTankAcc": if (TryDouble(val, out d)) cfg.EnemyTankAcc = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "EnemyTankReload": if (TryDouble(val, out d)) cfg.EnemyTankReload = Clamp(d, 0.25, 5.0); break;
                    case "EnemyArtyRange": if (TryDouble(val, out d)) cfg.EnemyArtyRange = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "EnemyArtyAcc": if (TryDouble(val, out d)) cfg.EnemyArtyAcc = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "EnemyArtyReload": if (TryDouble(val, out d)) cfg.EnemyArtyReload = Clamp(d, 0.25, 5.0); break;
                    case "EnableGlobalDiffAcc": cfg.EnableGlobalDiffAcc = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase)); break;
                    case "LauncherSpreadMode": if (int.TryParse(val, out n) && n >= 0 && n <= 2) cfg.LauncherSpreadMode = n; break;
                    case "NoSpreadMode": if (int.TryParse(val, out n) && n >= 0 && n <= 2) cfg.NoSpreadMode = n; break;
                    case "PlayerGlobalAcc": if (TryDouble(val, out d)) cfg.PlayerGlobalAcc = Clamp(d, 0.25, MaxRangeAccuracy); break;
                    case "EnemyGlobalAcc": if (TryDouble(val, out d)) cfg.EnemyGlobalAcc = Clamp(d, 0.25, MaxRangeAccuracy); break;
                }
            }
            if (cfg.AiTankPercent + cfg.AiGunPercent + cfg.AiInfantryPercent != 100)
            {
                cfg.AiTankPercent = 70;
                cfg.AiGunPercent = 10;
                cfg.AiInfantryPercent = 20;
            }
            return cfg;
        }

        private static bool TryDouble(string s, out double val)
        {
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out val);
        }

        private static double Clamp(double v, double min, double max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }

    // Player defense is read from status in the campaign save, independently of the research price.
    public static class DefenseResearch
    {
        private static readonly Encoding Bytes = Encoding.GetEncoding(28591);
        private static readonly Regex ListBlock = new Regex(@"(?m)^[ \t]*\{unlockedResearch\b(?<items>(?:\s*\{""[^""\r\n]*""\})*)\s*\}");
        public static string AddLevels(string status)
        {
            if (!Regex.IsMatch(status, @"^\s*\{saveinfo\s+\{version\s+9\}") ||
                !Regex.IsMatch(status, @"(?m)^\s*\{mods\s+[^{}]*""(?:conquest_horde_alltech|(?:mod_)?3857143186|(?:mod_)?3858269020)(?::\d+)?""[^{}]*\}") ||
                !Regex.IsMatch(status, @"(?m)^\s*\{army\s+(ger|rus|fin|eng|usa|uk|usaf|fra|hun|ita|jap|pol|allies|axis|ost|gerita|itahun|frabri|usuk|enus)\}"))
                throw new InvalidDataException(UiLanguage.Text("仅支持使用本 MOD、已知阵营的第 9 版征服存档。", "Only version 9 Conquest saves using this mod and a supported nation are accepted."));
            var map = Regex.Match(status, @"(?m)^[ \t]*\{mapPoints\b");
            var groups = ListBlock.Matches(status);
            if (!map.Success || groups.Count>1 || (groups.Count==0 && status.Contains("unlockedResearch")) ||
                (groups.Count>0 && groups[0].Index >= map.Index))
                throw new InvalidDataException(UiLanguage.Text("无法确定科技记录位置。", "Could not locate the research record."));
            string nl = status.Contains("\r\n") ? "\r\n" : "\n";
            string items = groups.Count==0 ? "" : groups[0].Groups["items"].Value;
            var extra = new List<string>();
            for (int i=1;i<=3;i++)
            {
                string token="{\"defense_level_"+i+"\"}";
                if (!items.Contains(token)) extra.Add(token);
            }
            if (extra.Count==0) return status;
            string added = String.Join(nl+"\t\t",extra.ToArray());
            if (groups.Count==0) return status.Insert(map.Index,"\t{unlockedResearch "+added+nl+"\t}"+nl);
            Group list=groups[0].Groups["items"];
            return status.Insert(list.Index+list.Length,nl+"\t\t"+added);
        }

        private static string ReadStatus(ZipArchive zip)
        {
            var entry=zip.GetEntry("status");
            if (entry==null || entry.Length>16777216 || zip.GetEntry("campaign.scn")==null)
                throw new InvalidDataException(UiLanguage.Text("征服存档结构异常。", "Invalid Conquest save structure."));
            using (var reader=new StreamReader(entry.Open(),Bytes,false)) return reader.ReadToEnd();
        }

        private static string Digest(Stream stream)
        {
            using (stream)
            using (var hash=System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(stream));
        }
        private static bool Running()
        {
            foreach(var proc in Process.GetProcessesByName("call_to_arms")) { proc.Dispose(); return true; }
            return false;
        }

        public static string Upgrade(string file, string expected, string backupDir)
        {
            if (Running()) throw new IOException(UiLanguage.Text("请完全退出游戏，再保存并应用。", "Exit the game completely, then save and apply."));
            string next=AddLevels(expected);
            if (next==expected) return "";
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            string backup=Path.Combine(backupDir,Path.GetFileNameWithoutExtension(file)+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".sav.bak");
            Directory.CreateDirectory(backupDir);
            try
            {
                File.Copy(file,tmp);
                string original=Digest(File.OpenRead(tmp));
                using (var zip=ZipFile.Open(tmp,ZipArchiveMode.Update))
                {
                    if (ReadStatus(zip)!=expected) throw new IOException(UiLanguage.Text("存档已经变化，请重新应用。", "The save changed. Apply again."));
                    byte[] data=Bytes.GetBytes(next);
                    using (var s=zip.GetEntry("status").Open())
                    {
                        s.SetLength(0);
                        s.Write(data,0,data.Length);
                    }
                }
                using(var src=ZipFile.OpenRead(file))
                using(var dst=ZipFile.OpenRead(tmp))
                {
                    if (src.Entries.Count!=dst.Entries.Count || ReadStatus(dst)!=next)
                        throw new IOException(UiLanguage.Text("存档校验失败。", "Save verification failed."));
                    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach(var e in src.Entries)
                    {
                        var other=dst.GetEntry(e.FullName);
                        if (!names.Add(e.FullName) || other==null || (e.FullName!="status" &&
                            (other.Length!=e.Length || Digest(e.Open())!=Digest(other.Open()))))
                            throw new IOException(UiLanguage.Text("存档内容校验失败 ", "Could not verify save entry ")+e.FullName);
                    }
                }
                if (Running() || Digest(File.OpenRead(file))!=original) throw new IOException(UiLanguage.Text("游戏正在运行或存档已经变化，请退出后重试。", "The game is running or the save has changed. Exit the game and try again."));
                File.Replace(tmp,file,backup);
                return backup;
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        public static string OnApply(IWin32Window owner, string modDir, bool enabled, bool startup = false)
        {
            if (!enabled) return "";
            try
            {
                if (Running()) return startup ? "" : UiLanguage.Text("\r\n防御科技未写入。退出游戏后再保存并应用。", "\r\nDefense tech was skipped. Exit the game, then save and apply again.");
                string optionsPath = GameProfiles.FindOptions(modDir);
                if (optionsPath == null) return UiLanguage.Text("\r\n未找到游戏用户目录，未修改存档。", "\r\nGame profile unavailable. Saved research was skipped.");
                var profile = new FileInfo(optionsPath);
                var campaign=new DirectoryInfo(Path.Combine(profile.DirectoryName,"campaign"));
                FileInfo save=null;
                if (campaign.Exists) foreach(var f in campaign.GetFiles("*.sav"))
                    if (save==null || f.LastWriteTimeUtc>save.LastWriteTimeUtc) save=f;
                if (save==null) return startup ? "" : UiLanguage.Text("\r\n新战役首次存档后，请退出游戏并再次应用，补齐防御科技。", "\r\nCreate a campaign save first. Then exit the game and apply again to add defense tech.");
                string status;
                using(var zip=ZipFile.OpenRead(save.FullName)) status=ReadStatus(zip);
                if (AddLevels(status)==status) return startup ? "" : "\r\n"+save.Name+UiLanguage.Text(" 已有三级防御科技。", " already has defense tech level 3.");
                if (MessageBox.Show(owner,UiLanguage.Text("为最近的征服存档「", "Add defense tech levels 1–3 to the latest Conquest save, ")+save.Name+UiLanguage.Text("」补齐 1～3 级防御科技？\r\n", "?\r\n")+
                    UiLanguage.Text("仅更新这份存档，自动备份原件，不扣科研点。关闭全科技不会移除已获得的科技。\r\n选择“否”保留原存档。", "Only this save is updated. It is backed up automatically and no research points are spent. Disabling free research leaves earned tech in place.\r\nSelect No to leave the save unchanged."),
                    UiLanguage.Text("己方解锁全部科技", "Free player research"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)
                    return UiLanguage.Text("\r\n已跳过存档更新。", "\r\nSave update skipped.");
                string path=Upgrade(save.FullName,status,Path.Combine(profile.DirectoryName,"defense-backups"));
                return "\r\n"+save.Name+UiLanguage.Text(" 已解锁三级防御。原存档备份在\r\n", " now has defense tech level 3. Backup location\r\n")+path;
            }
            catch(Exception e) { return UiLanguage.Text("\r\n防御科技未写入存档。", "\r\nCould not update defense tech. ")+e.Message; }
        }
    }


    public static class ModBuilder
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private static string NationTable(string file)
        {
            using (var zip = ZipFile.OpenRead(file))
            foreach (var entry in zip.Entries)
                if (entry.FullName.Replace('\\','/').TrimStart('/').Equals("set/dynamic_campaign/values.set", StringComparison.OrdinalIgnoreCase))
                    using (var reader = new StreamReader(entry.Open())) return reader.ReadToEnd();
            return null;
        }

        public static string[] CampaignNations(string modDir)
        {
            string pak = FindPak(modDir, "gamelogic.pak");
            if (pak == null) throw new FileNotFoundException("gamelogic.pak");
            string table = NationTable(pak);
            bool west = false;
            var scan = new GunScan();
            scan.Inspect = delegate(string key, string dir, string title) {
                if (ModInstallation.IsThisMod(modDir, key)) return;
                string root = Path.Combine(dir, "resource");
                if (!Directory.Exists(root)) return;
                string[] files = Directory.GetFiles(root, "*.pak");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                string replacement = null;
                foreach (string file in files)
                {
                    try { replacement = NationTable(file) ?? replacement; }
                    catch (InvalidDataException) { continue; }
                }
                string loose = Path.Combine(root,"set","dynamic_campaign","values.set");
                if (File.Exists(loose)) replacement = File.ReadAllText(loose);
                if (replacement == null) return;
                table = replacement;
                west = key == "mod_2897299509" || title.Equals("West-81",StringComparison.OrdinalIgnoreCase);
            };
            scan.ReadMods(modDir,pak);
            if (scan.LoadOrderWarning != null) throw new IOException(scan.LoadOrderWarning);
            var codes = new List<string>();
            string raw = Regex.Replace(table ?? "", @"[;][^\r\n]*|//[^\r\n]*", "");
            foreach (Match group in Regex.Matches(raw, @"(?i)\{AvailableMatchups\s+([^{}]+)\}"))
                foreach (Match pair in Regex.Matches(group.Groups[1].Value, @"""\s*([\w.-]+)\s+([\w.-]+)\s*"""))
                    for (int i=1; i<=2; i++)
                    {
                        string id = pair.Groups[i].Value.ToLowerInvariant();
                        // West-81's Test region also lists unused WWII matchups.
                        if (west && Regex.IsMatch(id, "^(ger|rus|usa|fin|eng)$")) continue;
                        if (!codes.Contains(id)) codes.Add(id);
                    }
            if (codes.Count < 2) throw new InvalidDataException("values.set / AvailableMatchups");
            return codes.ToArray();
        }

        public static string FindPak(string modDir, string pakName)
        {
            if (ModInstallation.WorkshopSteamApps(modDir) != null)
                return ModInstallation.WorkshopGamePak(modDir, pakName);
            string[] candidates = new string[]
            {
                Path.GetFullPath(Path.Combine(modDir, "..", "..", "resource", pakName)),
                Path.GetFullPath(Path.Combine(modDir, "..", "resource", pakName)),
                Path.GetFullPath(Path.Combine(modDir, "resource", pakName))
            };
            foreach (string c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            return null;
        }

        private const string WeatherArchive = "horde_no_haze.pak";
        private const string WeatherMarker = "conquest_configurator_no_haze.generated";
        private const string WeatherPrefix = "set/environment/";
        private static readonly Regex HazeBlock = new Regex(@"(?m)^([ \t]*)\{haze\b(?:[^{}]|\{[^{}]*\})*\}", RegexOptions.IgnoreCase);
        private static readonly Regex HazeEnabled = new Regex(@"(?im)^[ \t]*\{enable\}[ \t]*(?:\r?\n|$)|\{enable\}", RegexOptions.IgnoreCase);

        private static int ApplyWeather(string modDir, GunScan scan, bool disableHaze)
        {
            string resource = Path.Combine(modDir, "resource");
            string archive = Path.Combine(resource, WeatherArchive);
            bool exists = File.Exists(archive);
            if (exists)
            {
                using (var zip = ZipFile.OpenRead(archive))
                    if (zip.GetEntry(WeatherMarker) == null)
                        throw new IOException(UiLanguage.Text("保留同名自定义天气包，请检查 horde_no_haze.pak。",
                            "A custom horde_no_haze.pak already exists. It was left in place."));
            }
            if (!disableHaze)
            {
                if (exists) File.Delete(archive);
                return 0;
            }

            Directory.CreateDirectory(resource);
            string temporary = Path.Combine(resource, Guid.NewGuid().ToString("N") + ".tmp");
            int count = 0;
            try
            {
                using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Create))
                {
                    zip.CreateEntry(WeatherMarker);
                    foreach (var preset in scan.WeatherPresets)
                    {
                        string changed = HazeBlock.Replace(preset.Value, haze => HazeEnabled.Replace(haze.Value, ""));
                        if (changed == preset.Value) continue;
                        using (var output = zip.CreateEntry(preset.Key, CompressionLevel.Optimal).Open())
                        {
                            byte[] data = GunScan.Bytes.GetBytes(changed);
                            output.Write(data, 0, data.Length);
                        }
                        count++;
                    }
                }
                if (count == 0)
                    throw new InvalidDataException(UiLanguage.Text("没有找到可关闭的地图雾霭预设。", "No enabled map haze presets were found."));
                if (exists) File.Replace(temporary, archive, null);
                else File.Move(temporary, archive);
                return count;
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        public static string ApplyAll(string modDir, ModConfig cfg, Action<string> progress = null)
        {
            return BuildSettings(modDir, cfg, progress, false);
        }

        public static string ClearCompatibility(string modDir, Action<string> progress = null)
        {
            var saved = ModInstallation.LoadConfig(modDir);
            saved.AiNationMask = 0;
            return BuildSettings(modDir, saved, progress, true);
        }

        private static string BuildSettings(string modDir, ModConfig cfg, Action<string> progress, bool baseOnly)
        {
            string gameLogicPak = FindPak(modDir, "gamelogic.pak");
            if (gameLogicPak == null)
            {
                throw new FileNotFoundException(UiLanguage.Text("未找到游戏原版 resource\\gamelogic.pak。请从工坊下载目录或游戏 mods 目录运行。", "Could not find resource\\gamelogic.pak. Run from the Workshop download or the local mods folder."));
            }
            string propertiesPak = FindPak(modDir, "properties.pak");

            if (progress == null) progress = delegate { };
            progress(UiLanguage.Text("正在扫描游戏资源和已启用的 MOD…", "Scanning game archives and active mods…"));
            var inputs = ScanInputs(modDir,gameLogicPak,cfg,baseOnly);
            // The game can temporarily clear the mod list while changing mods.
            // Do not replace a prepared compatibility setup with stock definitions.
            string previousScan = Path.Combine(modDir, "mod_scan.log");
            if (!inputs.Order.Exists(key => ModInstallation.IsThisMod(modDir, key)) &&
                File.Exists(previousScan) && Array.Exists(File.ReadAllLines(previousScan),
                    line => line.StartsWith("ActiveMods-v2 ", StringComparison.Ordinal) && line.Contains("|")))
                throw new InvalidOperationException(UiLanguage.Text(
                    "加载列表中没有本 MOD，已保留之前的兼容配置。请在游戏中启用所需模组和本 MOD，应用后退出游戏，再打开配置器。",
                    "This mod is missing from the load order. Previous compatibility settings were preserved. Enable your mods and this mod, apply in game, exit, then reopen the configurator."));
            progress(UiLanguage.Text("正在应用征服、科技和补给设置…", "Applying campaign, research and supply settings…"));
            if (inputs.WestLogic != null)
            {
                if (inputs.Order.Contains("mod_2537987794"))
                    throw new InvalidOperationException(UiLanguage.Text("Valour 与 West-81 的碰撞标签共 33 个，上限 32。请只启用其中一个，并完全重启游戏。","Valour and West-81 require 33 collision tags together (limit 32). Enable only one and fully restart the game."));

                inputs.Log.AppendLine("West-81: " + inputs.WestLogic);
            }
            ApplyAllies(modDir,inputs,cfg);
            ApplyBattle(modDir,inputs,cfg);
            ApplyAiComposition(modDir, inputs, cfg);

            // 1. Update duration_*.set (Enemy All Tech Unlock)
            ApplyDurationSets(modDir, cfg.AllTechUnlock);

            // 2. Update unit_research_*.set (Player All Tech Unlock)
            ApplyPlayerResearch(modDir, inputs, cfg.PlayerAllTechUnlock);

            // 3. Update resources_*.set (Player Starting MP / AP / SP)
            ApplyPlayerResources(modDir, inputs.WestLogic ?? gameLogicPak, cfg);

            // 4. Update properties/resupply.inc (Ammo Truck Radius & Unlimited Ammo)
            ApplyResupplyConfig(modDir, propertiesPak, cfg, inputs);
            SyncPacific(modDir, inputs, cfg);

            // 5. Update runtime_config.lua (Conquest AI scale, waves, interval, bias)
            ApplyRuntimeConfig(modDir, inputs.WestLogic ?? gameLogicPak, cfg);

            // 6. Update set/stuff/gun/* (Tank & Artillery range and accuracy)
            string summary;
            int gunFilesWritten = ApplyGunConfigs(modDir, inputs, cfg, progress, out summary);

            // 7. Update set/difficulty/multiplayer.dl (Optional global accuracy)
            progress(UiLanguage.Text("正在应用等级、天气并保存配置…", "Applying levels and weather, saving settings…"));
            ApplyDifficultyConfig(modDir, cfg);

            ApplyLevels(modDir, gameLogicPak, cfg.VeteranCap);
            int weatherCount = ApplyWeather(modDir, inputs, cfg.DisableMapHaze);
            if (weatherCount > 0)
                summary += "\r\n" + string.Format(UiLanguage.Text("已关闭 {0} 个地图天气预设的雾霭。", "Map haze disabled in {0} weather presets."), weatherCount);
            // 8. Save INI
            string settingsPath = ModInstallation.UserPath(modDir, "mod_config.ini");
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
            if (!baseOnly) cfg.SaveIni(settingsPath);

            return string.Format(UiLanguage.Text("应用成功！每阶段:{0}/总预备:{1}，弹药车:{2}m/{3}，武器覆写:{4}个。", "Applied. Stage reserve {0}, total reserves {1}. Supply truck {2} m, {3}. Weapon overrides {4}."),
                cfg.PlayerStageCP,
                cfg.PlayerGlobalMaxCP,
                cfg.AmmoTruckRadius,
                cfg.AmmoTruckUnlimited ? UiLanguage.Text("无限", "unlimited") : UiLanguage.Text("原版容量", "base capacity"),
                gunFilesWritten) + UiLanguage.Text("\r\n人员等级上限 ", "\r\nPersonnel level cap ") + cfg.VeteranCap + UiLanguage.Text(" 级\r\n", "\r\n") + summary;
        }

        private static void ApplyDurationSets(string modDir, bool allTech)
        {
            string dir = Path.Combine(modDir, "resource", "set", "dynamic_campaign");
            Directory.CreateDirectory(dir);

            string stages = allTech
                ? "0:25"
                : "0:1 1:1 2:2 3:2 4:3 5:3 6:4 7:4 8:5 9:5 10:6 11:6 12:7 13:7 14:8 15:8 16:9 17:9 18:10 19:10 20:11 21:11 22:12 23:12 23:13 24:13 25:14 26:14 27:15";

            string[,] files = new string[,]
            {
                { "duration_short.set", "Short" },
                { "duration_normal.set", "Normal" },
                { "duration_long.set", "Long" },
                { "duration_very_long.set", "VeryLong" },
                { "duration_unlimited.set", "Unlimited" }
            };

            for (int i = 0; i < files.GetLength(0); i++)
            {
                string content = string.Format(
                    "{{{0}\r\n" +
                    "\t{{FlagCount \"2:5 2:5 2:5 2:5 2:5 2:5 2:5 2:5 2:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5 3:5\"}}\r\n" +
                    "\t{{Bots\r\n" +
                    "\t\t{{ResearchStages \"{1}\"}}\r\n" +
                    "\t}}\r\n" +
                    "\t{{MapSelection \"0:1\"}}\r\n" +
                    "\t{{MapBorder \"0:1\"}}\r\n" +
                    "}}\r\n",
                    files[i, 1], stages);

                File.WriteAllText(Path.Combine(dir, files[i, 0]), content, Utf8NoBom);
            }
        }

        private static void ApplyPlayerResearch(string modDir, GunScan inputs, bool unlockAll)
        {
            string dir = Path.Combine(modDir, "resource", "set", "dynamic_campaign");
            const string marker = "; ConquestConfigurator research ";
            Directory.CreateDirectory(dir);
            var generated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(dir, "unit_research_*.*"))
            {
                string content = File.ReadAllText(file, GunScan.Bytes);
                if (!content.StartsWith(marker, StringComparison.Ordinal)) continue;
                int pos = content.IndexOf('\n');
                if (pos >= 0 && content.Substring(0, pos).TrimEnd('\r') ==
                    marker + Fingerprint(GunScan.Bytes.GetBytes(content.Substring(pos+1))))
                    generated.Add(file);
            }
            foreach (var pair in inputs.Research)
            {
                string name = Path.GetFileName(pair.Key);
                string dest = Path.Combine(dir, name);
                bool legacy = Regex.IsMatch(name, @"^unit_research_(ger|rus|fin|usa|eng)\.set$", RegexOptions.IgnoreCase);
                if (!legacy && File.Exists(dest) && !generated.Contains(dest))
                {
                    inputs.Warnings.Add(UiLanguage.Text("保留自定义科技文件 ", "Preserved custom research file ") + name);
                    continue;
                }
                if (!unlockAll)
                {
                    if (legacy && File.Exists(dest)) File.Delete(dest);
                    continue;
                }
                string txt = Regex.Replace(pair.Value, @";[^\r\n]*|\brequires\s+""[^""\r\n]*""|\bcosts\s+\d+", m =>
                    m.Value.StartsWith(";") ? m.Value : m.Value.StartsWith("requires", StringComparison.OrdinalIgnoreCase)
                    ? "requires \"\"" : "costs 0", RegexOptions.IgnoreCase);
                if (!legacy && txt == pair.Value) continue;
                if (!legacy) txt = marker + Fingerprint(GunScan.Bytes.GetBytes(txt)) + "\r\n" + txt;
                File.WriteAllText(dest, txt, GunScan.Bytes);
                generated.Remove(dest);
            }
            foreach (string stale in generated) File.Delete(stale);
        }
        private static void ApplyPlayerResources(string modDir, string pakPath, ModConfig cfg)
        {
            string dir = Path.Combine(modDir, "resource", "set", "dynamic_campaign");
            string[] files = new string[]
            {
                "resources_low.set",
                "resources_standard.set",
                "resources_high.set",
                "resources_very_high.set"
            };

            Directory.CreateDirectory(dir);
            using (ZipArchive zip = ZipFile.OpenRead(pakPath))
            {
                foreach (string fname in files)
                {
                    ZipArchiveEntry entry = zip.GetEntry("set/dynamic_campaign/" + fname);
                    if (entry == null) continue;

                    string txt;
                    using (var sr = new StreamReader(entry.Open(), Encoding.UTF8))
                    {
                        txt = sr.ReadToEnd();
                    }

                    if (cfg.AllyDefenseScale != 1)
                    {
                        var budget = new Regex(@"(?im)^([ \t]*\{DefenseBudgetPlayer\s+)(\d+(?:\.\d+)?)(?=\s*\})");
                        if (!budget.IsMatch(txt)) throw new InvalidDataException(fname + UiLanguage.Text(" 缺少友军预算。", " lacks friendly defense budgets."));
                        txt = budget.Replace(txt, m => m.Groups[1].Value + ScaleGameNumber(m.Groups[2].Value, cfg.AllyDefenseScale));
                    }
                    txt = ScaleBotResources(txt,cfg.EnemyScale);
                    // 1. Unified StageCP (all 5 stages identical) + GlobalMaxCP (independent) + Battlefield Budget
                    int stageCP = cfg.PlayerStageCP;
                    int globalMaxCP = cfg.PlayerGlobalMaxCP;
                    int battleBudget = Math.Max(globalMaxCP, stageCP * 5);
                    string stageLine = string.Format(CultureInfo.InvariantCulture,
                        "{{StageCP {0} {0} {0} {0} {0}}}", stageCP);

                    txt = Regex.Replace(txt, @"\{GlobalMaxCP\s+\d+\}", "{GlobalMaxCP " + globalMaxCP.ToString(CultureInfo.InvariantCulture) + "}");
                    txt = Regex.Replace(txt, @"(?m)^(\s*)\{StageCP\s+[^}]+\}", "$1" + stageLine);
                    txt = Regex.Replace(txt, @"(?m)^([ \t]*)\{SpecialCP\s+\d+\}", "$1{SpecialCP " + stageCP.ToString(CultureInfo.InvariantCulture) + "}");

                    // Scale battlefield Budget Start & Limit so deployed squads are never blocked
                    txt = Regex.Replace(txt, @"(\{Budget\b[\s\S]*?\{Start\s+"")0:\d+(""\})",
                        "${1}0:" + battleBudget.ToString(CultureInfo.InvariantCulture) + "${2}");
                    txt = Regex.Replace(txt, @"(\{Budget\b[\s\S]*?\{Limit\s+)\d+(\})",
                        "${1}" + battleBudget.ToString(CultureInfo.InvariantCulture) + "${2}");

                    // 2. Update MP / AP / SP / RP (StartVal + WinGain + LoseGain)
                    txt = ReplaceResourceBlock(txt, "MP", cfg.PlayerStartMP, cfg.PlayerStartMP, Math.Max(500, cfg.PlayerStartMP / 2));
                    txt = ReplaceResourceBlock(txt, "AP", cfg.PlayerStartAP, cfg.PlayerStartAP, Math.Max(500, cfg.PlayerStartAP / 2));
                    txt = ReplaceScalarResourceBlock(txt, "SP", cfg.PlayerStartSP, Math.Max(3, cfg.PlayerStartSP / 5), Math.Max(1, cfg.PlayerStartSP / 10));
                    txt = ReplaceScalarResourceBlock(txt, "RP", cfg.PlayerStartRP, Math.Max(3, cfg.PlayerStartRP / 5), Math.Max(2, cfg.PlayerStartRP / 10));

                    File.WriteAllText(Path.Combine(dir, fname), txt, Utf8NoBom);
                }
            }
        }

        private static string ReplaceResourceBlock(string txt, string section, int startVal, int winGain, int loseGain)
        {
            string startPat = @"(\{" + section + @"\b[^\r\n]*\r?\n\s*\{StartVal\s+)\d+(\})";
            txt = Regex.Replace(txt, startPat, "${1}" + startVal.ToString(CultureInfo.InvariantCulture) + "${2}");

            string winPat = @"(\{" + section + @"\b[^\r\n]*\r?\n\s*\{StartVal\s+\d+\}[^\r\n]*\r?\n\s*\{WinGain\s+"")[^""]*(""\})";
            txt = Regex.Replace(txt, winPat, "${1}1:" + winGain.ToString(CultureInfo.InvariantCulture) + "${2}");

            string losePat = @"(\{" + section + @"\b[^\r\n]*\r?\n\s*\{StartVal\s+\d+\}[^\r\n]*\r?\n\s*\{WinGain\s+""[^""]*""\}[^\r\n]*\r?\n\s*\{LoseGain\s+"")[^""]*(""\})";
            txt = Regex.Replace(txt, losePat, "${1}1:" + loseGain.ToString(CultureInfo.InvariantCulture) + "${2}");
            return txt;
        }

        private static string ReplaceScalarResourceBlock(string txt, string section, int startVal, int winGain, int loseGain)
        {
            string startPat = @"(\{" + section + @"\b[^\r\n]*\r?\n\s*\{StartVal\s+)\d+(\})";
            txt = Regex.Replace(txt, startPat, "${1}" + startVal.ToString(CultureInfo.InvariantCulture) + "${2}");

            string winPat = @"(\{" + section + @"\b[^\r\n]*\r?\n\s*\{StartVal\s+\d+\}[^\r\n]*\r?\n\s*\{WinGain\s+)\d+(\})";
            txt = Regex.Replace(txt, winPat, "${1}" + winGain.ToString(CultureInfo.InvariantCulture) + "${2}");

            string losePat = @"(\{" + section + @"\b[^\r\n]*\r?\n\s*\{StartVal\s+\d+\}[^\r\n]*\r?\n\s*\{WinGain\s+\d+\}[^\r\n]*\r?\n\s*\{LoseGain\s+)\d+(\})";
            txt = Regex.Replace(txt, losePat, "${1}" + loseGain.ToString(CultureInfo.InvariantCulture) + "${2}");
            return txt;
        }

        private static void SyncPacific(string dir, GunScan scan, ModConfig cfg)
        {
            string path = Path.Combine(dir, "resource", "set", "dynamic_campaign", "map_points.set");
            if (!File.Exists(path)) return;
            string original = File.ReadAllText(path, GunScan.Bytes);
            const string start = "; ConquestConfigurator Pacific begin";
            const string end = "; ConquestConfigurator Pacific end";
            string text = Regex.Replace(original, @"(?ms)^" + start + @".*?^" + end + @"\r?\n", "");
            if (scan.MapPoints != null && !Regex.IsMatch(text, @"(?m)^\s*\{Pacific\b"))
            {
                Match region = Regex.Match(scan.MapPoints, @"(?ms)^\t\{Pacific\s+\{Maps\s+(?:\{""[^""{}]+""\}\s*)+\}\s*\}");
                Match position = Regex.Match(text, @"(?m)^\}\s*\{Duration\b");
                if (region.Success && position.Success)
                    text = text.Insert(position.Index, start + "\r\n" + region.Value + "\r\n" + end + "\r\n");
            }
            text = Regex.Replace(text, @"(?ms)^; CC West regions begin.*?^; CC West regions end\r?\n", "");
            if (scan.PreparingActivation)
            {
                // Provide valid fallback maps before the first load-order scan.
                // The next normal application replaces these with the selected mod's pools.
                var extra = new StringBuilder();
                foreach (string name in new[] { "Europe", "Asia", "Test" })
                {
                    if (Regex.IsMatch(text, @"(?m)^\s*\{" + name + @"\b")) continue;
                    string from = name == "Asia" ? "Ostfront" : "West";
                    Match region = Regex.Match(text, @"(?ms)^\t\{" + from + @"\s+\{Maps\b.*?^\t\}");
                    if (region.Success) extra.AppendLine(region.Value.Replace("{" + from, "{" + name));
                }
                Match pos = Regex.Match(text, @"(?m)^\}\s*\{Duration\b");
                if (pos.Success && extra.Length > 0)
                    text = text.Insert(pos.Index, "; CC West regions begin\r\n" + extra + "; CC West regions end\r\n");
            }
            if (scan.WestLogic != null && scan.MapPoints != null)
            {
                string regions = Regex.Replace(scan.MapPoints, @";[^\r\n]*", "");
                var extra = new StringBuilder();
                foreach (string name in new[] { "Europe", "Asia" })
                {
                    if (Regex.IsMatch(text, @"(?m)^\s*\{" + name + @"\b")) continue;
                    Match region = Regex.Match(regions, @"(?ms)^\t\{" + name + @"\s+\{Maps\s+(?:\{""[^""{}]+""\}\s*)+\}\s*\}");
                    if (!region.Success) throw new InvalidDataException("West-81 map region missing: " + name);
                    extra.AppendLine(region.Value);
                    // West-81 puts FRG vs SOV in Test but ships no Test map pool.
                    if (name == "Europe" && !Regex.IsMatch(text, @"(?m)^\s*\{Test\b"))
                    {
                        Match test = Regex.Match(regions, @"(?ms)^\t\{Test\s+\{Maps\s+(?:\{""[^""{}]+""\}\s*)+\}\s*\}");
                        extra.AppendLine(test.Success ? test.Value : region.Value.Replace("{Europe", "{Test"));
                    }
                }
                Match pos = Regex.Match(text, @"(?m)^\}\s*\{Duration\b");
                if (pos.Success && extra.Length > 0)
                    text = text.Insert(pos.Index, "; CC West regions begin\r\n" + extra + "; CC West regions end\r\n");
            }
            text = SetCampaignPoints(text, cfg);
            if (original != text) File.WriteAllText(path, text, GunScan.Bytes);
        }

        private static string ResizeCampaignLayout(string layout, int columnCount, int rows)
        {
            const string marker = "; CC extra campaign point";
            bool expanded = layout.Contains(marker);
            bool expand = rows > 0;
            if (!expand && !expanded) return layout;
            layout = Regex.Replace(layout, @"(?m)^[ \t]*\{point_[^\r\n]*; CC extra campaign point\r?\n", "");
            // The original columns have 3, 4 or 5 rows. Keep their x coordinates and terrain.
            return Regex.Replace(layout, @"(?m)^([ \t]*)\{point_(\d+)_(\d+)\s+""(\w+)""\s+([\d.]+)\s+([\d.]+)\}([^\r\n]*)", m => {
                int column = int.Parse(m.Groups[2].Value);
                int row = int.Parse(m.Groups[3].Value);
                int original = Math.Min(5, 2 + Math.Min(column, columnCount + 1 - column));

                int offset = expand ? 0 : 5 - original;
                string y = expand ? ((row - 0.5) / rows).ToString("0.##########", CultureInfo.InvariantCulture) :
                    ((2 * row - 1 + offset) / 10.0).ToString("0.0", CultureInfo.InvariantCulture);
                string line = m.Value.Remove(m.Groups[6].Index - m.Index, m.Groups[6].Length)
                    .Insert(m.Groups[6].Index - m.Index, y);
                if (!expand || row != original) return line;
                var lines = new StringBuilder(line);
                for (int extra = original + 1; extra <= rows; extra++)
                {
                    string terrain = extra == rows ? "desert" : "wood";
                    lines.Append((layout.Contains("\r\n") ? "\r\n" : "\n") + m.Groups[1].Value +
                        string.Format(CultureInfo.InvariantCulture, "{{point_{0}_{1} \"{2}\" {3} {4:0.##########}}} {5}",
                            column, extra, terrain, m.Groups[5].Value, (extra - 0.5) / rows, marker));
                }
                return lines.ToString();
            });
        }

        private static string SetCampaignPoints(string text, ModConfig cfg)
        {
            for (int i = 0; i < ModConfig.SizeNames.Length; i++)
            {
                string name = ModConfig.SizeNames[i];
                Match block = Regex.Match(text, @"(?ms)^[ \t]*\{" + name + @"\s+\{Enablecount\s+([\d \t]+)\}.*?\{hq_b\b");
                if (!block.Success) throw new InvalidDataException("map_points.set: " + name);
                int[] columns = (int[])ModConfig.DefaultColumns[i].Clone();
                int target = ModConfig.LimitPoints(i, cfg.CampaignPoints[i]);
                int stockLimit = columns.Length == 5 ? 19 : 24;
                int rows = target > stockLimit ? Math.Max(5, 1 + (target - 1) / columns.Length) : 0;
                string layout = ResizeCampaignLayout(block.Value, columns.Length, rows);
                if (rows > 0)
                {
                    int remainder = target % columns.Length;
                    int first = (columns.Length - remainder) / 2;
                    for (int col = 0; col < columns.Length; col++)
                        columns[col] = target / columns.Length + (col >= first && col < first + remainder ? 1 : 0);
                }
                int[] capacity = new int[columns.Length];
                foreach (Match point in Regex.Matches(layout, @"\{point_(\d+)_\d+\b"))
                {
                    int col = int.Parse(point.Groups[1].Value) - 1;
                    if (col >= 0 && col < capacity.Length) capacity[col]++;
                }
                int total = 0;
                for (int col = 0; col < columns.Length; col++)
                {
                    if (capacity[col] < columns[col] || (rows > 0 && capacity[col] != rows)) throw new InvalidDataException("map_points.set: " + name);
                    total += columns[col];
                }
                // Keep the stock layout at default values and balance both sides of the front.
                while (total != target)
                {
                    int step = target > total ? 1 : -1;
                    int best = -1;
                    for (int col = 0; col < columns.Length; col++)
                    {
                        int next = columns[col] + step;
                        if (next < 1 || next > capacity[col]) continue;
                        if (best < 0 || step * (columns[col] - columns[best]) < 0 ||
                            (columns[col] == columns[best] && step * (capacity[col] - capacity[best]) > 0))
                            best = col;
                    }
                    if (best < 0) throw new InvalidDataException("map_points.set: " + name);
                    columns[best] += step;
                    total += step;
                }
                Group values = block.Groups[1];
                layout = layout.Remove(values.Index - block.Index, values.Length)
                    .Insert(values.Index - block.Index, string.Join(" ", columns));
                text = text.Remove(block.Index, block.Length).Insert(block.Index, layout);
            }
            return text;
        }

        private static void ApplyResupplyConfig(string modDir, string propertiesPak, ModConfig cfg, GunScan scan)
        {
            string dstDir = Path.Combine(modDir, "resource", "properties");
            string dstPath = Path.Combine(dstDir, "resupply.inc");

            if (cfg.AmmoTruckRadius == 12 && !cfg.AmmoTruckUnlimited)
            {
                if (File.Exists(dstPath)) File.Delete(dstPath);
                return;
            }

            if (propertiesPak == null && scan.Supply == null)
            {
                throw new FileNotFoundException(UiLanguage.Text("未找到游戏原版 resource\\properties.pak，无法应用弹药车补给配置。", "Could not find resource\\properties.pak for supply settings."));
            }

            string txt;
            if (scan.Supply != null) txt = scan.Supply;
            else using (ZipArchive zip = ZipFile.OpenRead(propertiesPak))
            {
                ZipArchiveEntry entry = zip.GetEntry("properties/resupply.inc");
                if (entry == null) throw new Exception(UiLanguage.Text("properties.pak 中缺少 properties/resupply.inc", "properties.pak is missing properties/resupply.inc."));
                using (var sr = new StreamReader(entry.Open(), Encoding.UTF8))
                {
                    txt = sr.ReadToEnd();
                }
            }

            // Update supply zone radius (meters)
            txt = Regex.Replace(txt, @"(\{radius\s+)\d+(\})", "${1}" + cfg.AmmoTruckRadius.ToString(CultureInfo.InvariantCulture) + "${2}");

            // Set numeric {limit N} and parameterized {limit %supply} to {limit 0} for unlimited ammo/resupply
            if (cfg.AmmoTruckUnlimited)
            {
                txt = Regex.Replace(txt, @"(\{limit\s+)(?:\d+|%supply)(\})", "${1}0${2}");
            }

            Directory.CreateDirectory(dstDir);
            File.WriteAllText(dstPath, txt, scan.Supply == null ? Utf8NoBom : GunScan.Bytes);
        }

        private static void ApplyRuntimeConfig(string modDir, string pakPath, ModConfig cfg)
        {
            string dstDir = Path.Combine(modDir, "resource", "script", "multiplayer", "modes", "conquest");
            Directory.CreateDirectory(dstDir);
            string dstPath = Path.Combine(dstDir, "runtime_config.lua");

            string baseLua;
            using (ZipArchive zip = ZipFile.OpenRead(pakPath))
            {
                ZipArchiveEntry entry = zip.GetEntry("script/multiplayer/modes/conquest/runtime_config.lua");
                if (entry == null) throw new Exception(UiLanguage.Text("gamelogic.pak 中缺少 runtime_config.lua", "gamelogic.pak is missing runtime_config.lua."));
                using (var sr = new StreamReader(entry.Open(), Encoding.UTF8))
                {
                    baseLua = sr.ReadToEnd();
                }
            }

            string header = string.Format(CultureInfo.InvariantCulture,
                "-- =========================================================\r\n" +
                "-- [MOD 自定义配置区] 由 Mod配置器.exe 自动生成，也可手动编辑\r\n" +
                "-- =========================================================\r\n" +
                "local MOD_ENEMY_SCALE = {0:0.##}\r\n" +
                "local MOD_GARRISON_SCALE = {6:0.##}\r\n" +
                "local MOD_RESPONSE_SCALE = {7:0.##}\r\n" +
                "local MOD_ATTACK_WAVE_SCALE = {1:0.##}\r\n" +
                "local MOD_WAVE_INTERVAL_SCALE = {2:0.##}\r\n" +
                "local MOD_COUNTERATTACK_SCALE = {3:0.##}\r\n" +
                "local MOD_SPAWN_INTERVAL_MS = {4}\r\n" +
                "local MOD_UNIT_BIAS_MODE = {5} -- 0=原版均衡, 1=偏中高端, 2=极致重甲精锐\r\n" +
                "-- =========================================================\r\n\r\n" +
                "local function ScalePositive(value, scale)\r\n" +
                "\treturn math.max(1, math.floor((value * scale) + 0.5))\r\n" +
                "end\r\n\r\n" +
                "local function ScaleSigned(value, scale)\r\n" +
                "\tif value >= 0 then return math.floor((value * scale) + 0.5) end\r\n" +
                "\treturn math.ceil((value * scale) - 0.5)\r\n" +
                "end\r\n\r\n",
                cfg.EnemyScale, cfg.AttackWaveScale, cfg.WaveIntervalScale, cfg.CounterattackScale, cfg.SpawnIntervalMs, cfg.UnitBiasMode, cfg.EnemyGarrisonScale, cfg.EnemyResponseScale);

            string postPatch = "\r\n-- =========================================================\r\n" +
                "-- [MOD 动态缩放补丁] 统一应用上方倍率与兵种倾向\r\n" +
                "-- =========================================================\r\n" +
                "ConquestConfig.SpawnCooldownTime.DCGWaveOffMin = ScalePositive(ConquestConfig.SpawnCooldownTime.DCGWaveOffMin, MOD_WAVE_INTERVAL_SCALE)\r\n" +
                "ConquestConfig.SpawnCooldownTime.DCGWaveOffMax = ScalePositive(ConquestConfig.SpawnCooldownTime.DCGWaveOffMax, MOD_WAVE_INTERVAL_SCALE)\r\n" +
                "ConquestConfig.SpawnCooldownTime.DCGMin = MOD_SPAWN_INTERVAL_MS\r\n" +
                "ConquestConfig.SpawnCooldownTime.DCGMax = MOD_SPAWN_INTERVAL_MS\r\n\r\n" +
                "ConquestConfig.AttackerWaves.MaxWavesMin = ScalePositive(ConquestConfig.AttackerWaves.MaxWavesMin, MOD_ATTACK_WAVE_SCALE)\r\n" +
                "ConquestConfig.AttackerWaves.MaxWavesMax = ScalePositive(ConquestConfig.AttackerWaves.MaxWavesMax, MOD_ATTACK_WAVE_SCALE)\r\n" +
                "ConquestConfig.AttackerWaves.MinUnits = ScalePositive(ConquestConfig.AttackerWaves.MinUnits, MOD_ENEMY_SCALE)\r\n" +
                "ConquestConfig.AttackerWaves.MaxUnits = ScalePositive(ConquestConfig.AttackerWaves.MaxUnits, MOD_ENEMY_SCALE)\r\n" +
                "ConquestConfig.AttackerWaves.MinWaveUnits = ScalePositive(ConquestConfig.AttackerWaves.MinWaveUnits, MOD_ENEMY_SCALE)\r\n\r\n" +
                "local dynWave = ConquestConfig.AttackerDynamicWaveOff\r\n" +
                "dynWave.FirstCheckSeconds = ScalePositive(dynWave.FirstCheckSeconds, MOD_WAVE_INTERVAL_SCALE)\r\n" +
                "dynWave.RepeatPollIntervalSeconds = math.max(5, ScalePositive(dynWave.RepeatPollIntervalSeconds, math.min(1.0, MOD_WAVE_INTERVAL_SCALE)))\r\n" +
                "dynWave.ForceReleaseSeconds = ScalePositive(dynWave.ForceReleaseSeconds, MOD_WAVE_INTERVAL_SCALE)\r\n" +
                "dynWave.RandomVarianceSeconds = ScalePositive(dynWave.RandomVarianceSeconds, MOD_WAVE_INTERVAL_SCALE)\r\n" +
                "for k, v in pairs(dynWave.WaveOffSecondsByAttackerState) do dynWave.WaveOffSecondsByAttackerState[k] = ScalePositive(v, MOD_WAVE_INTERVAL_SCALE) end\r\n" +
                "for k, v in pairs(dynWave.ObjectiveProgressSecondsDelta) do dynWave.ObjectiveProgressSecondsDelta[k] = ScaleSigned(v, MOD_WAVE_INTERVAL_SCALE) end\r\n\r\n" +
                "ConquestConfig.DefenderOpening.MinUnitsPerFlag = ScalePositive(ConquestConfig.DefenderOpening.MinUnitsPerFlag, MOD_GARRISON_SCALE)\r\n" +
                "ConquestConfig.DefenderOpening.MaxUnitsPerFlag = ScalePositive(ConquestConfig.DefenderOpening.MaxUnitsPerFlag, MOD_GARRISON_SCALE)\r\n" +
                "ConquestConfig.DefenderOpening.MinUnitsPerFlagFloor = ScalePositive(ConquestConfig.DefenderOpening.MinUnitsPerFlagFloor, MOD_GARRISON_SCALE)\r\n\r\n" +
                "ConquestConfig.DefenderCounterattack.MinUnits = ScalePositive(ConquestConfig.DefenderCounterattack.MinUnits, MOD_RESPONSE_SCALE)\r\n" +
                "ConquestConfig.DefenderCounterattack.MaxUnits = ScalePositive(ConquestConfig.DefenderCounterattack.MaxUnits, MOD_RESPONSE_SCALE)\r\n" +
                "ConquestConfig.DefenderCounterattack.ResponseChance = 1.0\r\n" +
                "ConquestConfig.DefenderCounterattack.MaxTotal = ScalePositive(ConquestConfig.DefenderCounterattack.MaxTotal, MOD_COUNTERATTACK_SCALE)\r\n" +
                "ConquestConfig.DefenderCounterattack.MaxPerFlag = ScalePositive(ConquestConfig.DefenderCounterattack.MaxPerFlag, MOD_COUNTERATTACK_SCALE)\r\n\r\n" +
                "local pp = ConquestConfig.PurchasePressure\r\n" +
                "local function PhaseScale(phase)\r\n" +
                "\tif phase == 'defender_opening' then return MOD_GARRISON_SCALE end\r\n" +
                "\tif phase == 'defender_counterattack' then return MOD_RESPONSE_SCALE end\r\n" +
                "\treturn MOD_ENEMY_SCALE\r\nend\r\n" +
                "for k, v in pairs(pp.DeltaClamp) do v.min = ScaleSigned(v.min, PhaseScale(k)); v.max = ScaleSigned(v.max, PhaseScale(k)) end\r\n" +
                "local function ScaleDeltaTable(tbl)\r\n" +
                "\tfor _, row in pairs(tbl) do\r\n" +
                "\t\tfor pk, pv in pairs(row) do row[pk] = ScaleSigned(pv, PhaseScale(pk)) end\r\n" +
                "\tend\r\n" +
                "end\r\n" +
                "ScaleDeltaTable(pp.DifficultyPurchaseCountDelta)\r\n" +
                "ScaleDeltaTable(pp.RiskPurchaseCountDelta)\r\n" +
                "ScaleDeltaTable(pp.PlayerBattleScalePurchaseCountDelta)\r\n" +
                "ScaleDeltaTable(pp.PlayerBattleCommitmentPurchaseCountDelta)\r\n\r\n" +
                "ConquestConfig.AttackerFailure.NoProgress.MaxBar = ScalePositive(ConquestConfig.AttackerFailure.NoProgress.MaxBar, MOD_ENEMY_SCALE)\r\n" +
                "ConquestConfig.AttackerFailure.PartialProgress.MaxBar = ScalePositive(ConquestConfig.AttackerFailure.PartialProgress.MaxBar, MOD_ENEMY_SCALE)\r\n" +
                "ConquestConfig.AttackerFailure.NearVictory.MaxBar = ScalePositive(ConquestConfig.AttackerFailure.NearVictory.MaxBar, MOD_ENEMY_SCALE)\r\n\r\n" +
                "if MOD_UNIT_BIAS_MODE == 1 then\r\n" +
                "\tConquestConfig.PurchaseScoring.AvailabilityWeight = { ['0.9']=1.40, ['1.0']=1.30, ['1.1']=1.20, ['1.2']=1.10, ['1.3']=1.00, ['1.4']=0.90, ['1.5']=0.80, ['1.6']=0.65, ['1.7']=0.50 }\r\n" +
                "\tConquestConfig.PurchaseScoring.DifficultyGradeWeight = {\r\n" +
                "\t\teasy   = { Grade1=0.25, Grade2=1.15, Grade3=1.50, Grade4=1.10 },\r\n" +
                "\t\tnormal = { Grade1=0.15, Grade2=1.00, Grade3=1.65, Grade4=1.45 },\r\n" +
                "\t\thard   = { Grade1=0.10, Grade2=0.85, Grade3=1.75, Grade4=1.75 },\r\n" +
                "\t\theroic = { Grade1=0.05, Grade2=0.70, Grade3=1.80, Grade4=2.10 },\r\n" +
                "\t}\r\n" +
                "\tConquestConfig.PurchaseScoring.DifficultyClassWeight.Curve = {\r\n" +
                "\t\teasy   = { Light=0.45, Medium=1.25, Heavy=1.10 },\r\n" +
                "\t\tnormal = { Light=0.35, Medium=1.25, Heavy=1.40 },\r\n" +
                "\t\thard   = { Light=0.25, Medium=1.20, Heavy=1.65 },\r\n" +
                "\t\theroic = { Light=0.20, Medium=1.15, Heavy=1.90 },\r\n" +
                "\t}\r\n" +
                "\tConquestConfig.PurchaseScoring.DifficultyIndirectWeight = {\r\n" +
                "\t\teasy   = { HeavyMortar=1.10, Artillery=0.65 },\r\n" +
                "\t\tnormal = { HeavyMortar=1.00, Artillery=0.95 },\r\n" +
                "\t\thard   = { HeavyMortar=0.85, Artillery=1.25 },\r\n" +
                "\t\theroic = { HeavyMortar=0.70, Artillery=1.50 },\r\n" +
                "\t}\r\n" +
                "elseif MOD_UNIT_BIAS_MODE == 2 then\r\n" +
                "\tConquestConfig.PurchaseScoring.AvailabilityWeight = { ['0.9']=1.00, ['1.0']=1.00, ['1.1']=1.05, ['1.2']=1.10, ['1.3']=1.15, ['1.4']=1.20, ['1.5']=1.20, ['1.6']=1.10, ['1.7']=1.00 }\r\n" +
                "\tConquestConfig.PurchaseScoring.DifficultyGradeWeight = {\r\n" +
                "\t\teasy   = { Grade1=0.05, Grade2=0.50, Grade3=1.80, Grade4=2.00 },\r\n" +
                "\t\tnormal = { Grade1=0.05, Grade2=0.40, Grade3=1.80, Grade4=2.40 },\r\n" +
                "\t\thard   = { Grade1=0.02, Grade2=0.30, Grade3=1.80, Grade4=2.80 },\r\n" +
                "\t\theroic = { Grade1=0.01, Grade2=0.20, Grade3=1.80, Grade4=3.20 },\r\n" +
                "\t}\r\n" +
                "\tConquestConfig.PurchaseScoring.DifficultyClassWeight.Curve = {\r\n" +
                "\t\teasy   = { Light=0.15, Medium=1.00, Heavy=2.00 },\r\n" +
                "\t\tnormal = { Light=0.10, Medium=1.00, Heavy=2.40 },\r\n" +
                "\t\thard   = { Light=0.05, Medium=0.95, Heavy=2.80 },\r\n" +
                "\t\theroic = { Light=0.05, Medium=0.90, Heavy=3.20 },\r\n" +
                "\t}\r\n" +
                "\tConquestConfig.PurchaseScoring.DifficultyIndirectWeight = {\r\n" +
                "\t\teasy   = { HeavyMortar=0.70, Artillery=1.30 },\r\n" +
                "\t\tnormal = { HeavyMortar=0.60, Artillery=1.60 },\r\n" +
                "\t\thard   = { HeavyMortar=0.50, Artillery=2.00 },\r\n" +
                "\t\theroic = { HeavyMortar=0.40, Artillery=2.40 },\r\n" +
                "\t}\r\n" +
                "end\r\n";

            File.WriteAllText(dstPath, header + baseLua + postPatch, Utf8NoBom);
        }

        private static bool IsNearOne(double v)
        {
            return Math.Abs(v - 1.0) < 0.001;
        }

        // Read the saved activation order, never the list of subscribed items.
        private sealed class GunScan
        {
            public readonly Dictionary<string, string> Extra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, string> Files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, string> Sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly StringBuilder Log = new StringBuilder();
            public readonly List<string> Warnings = new List<string>();
            public int Mods, Changed, Unknown;
            public string Deployment, Waves, Mission, Purchase;
            public bool ReadAllies, HasSwitch, HasButton;
            public Action<string,string,string> Inspect;
            // Game syntax is ASCII. Round-trip legacy comments and UTF-8 bytes unchanged.
            public static readonly Encoding Bytes = Encoding.GetEncoding(28591);
            // Only ground units. Aircraft and utility items share this directory.
            public static string GroundNation(string name)
            {
                switch (name.ToLowerInvariant())
                {
                    case "300mm_nebelwerfer.weapon": case "380mm_rw61.weapon":
                    case "150mm_nebelwerfer.weapon": case "210mm_nebelwerfer.weapon":
                    case "150mm_panzerwerfer.weapon": case "280mm_w40_x6.weapon":
                    case "300mm_w40_x4.weapon": case "300mm_w40_x6.weapon": return "ger";
                    case "132mm_bm13.weapon": case "300mm_bm30.weapon":
                    case "300mm_m30.weapon": case "300mm_m31.weapon":
                    case "82mm_bm8_24.weapon": case "82mm_bm8_48.weapon": return "rus";
                    case "114mm_t34_calliope.weapon": return "usa";
                    case "76mm_landmattress.weapon": case "76mm_rp3_x2.weapon":
                    case "76mm_rp3_x4.weapon": return "eng";
                    default: return null;
                }
            }
            private const string GroundPrefix = "set/stuff/reactive/";
            public bool ScanArmor, ScanWeather, PreparingActivation;
            public readonly Dictionary<string,string> Research = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            public readonly List<string> Order = new List<string>();
            public readonly Dictionary<string,string> WeatherPresets = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

            public void ReadLooseWeather(string resource, string source)
            {
                if (!ScanWeather) return;
                string dir = Path.Combine(resource, "set", "environment");
                if (!Directory.Exists(dir)) return;
                foreach (string pack in Directory.GetFiles(dir, "*.pak", SearchOption.AllDirectories))
                {
                    string prefix = WeatherPrefix + Path.GetDirectoryName(pack).Substring(dir.Length).TrimStart('\\').Replace('\\', '/');
                    ReadPak(pack, prefix.TrimEnd('/') + "/", source);
                }
                foreach (string filespec in Directory.GetFiles(dir, "*.set", SearchOption.AllDirectories))
                    ReadFile(WeatherPrefix + filespec.Substring(dir.Length + 1), source, () => File.OpenRead(filespec));
            }
            public int ArmorCount, PenCount, Skipped;
            public readonly Dictionary<string,string> Vehicles = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string,string> VehicleSource = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            private const string VehicleRoot = "entity/-vehicle/";
            public string VisionFields, VisionSource, Supply, MapPoints;
            private const string Prefix = "set/stuff/gun/";

            private void ReadFile(string path, string source, Func<Stream> open)
            {
                path = path.Replace('\\', '/').TrimStart('/');
                if (source != "base" && (path.Equals("properties/resupply.inc", StringComparison.OrdinalIgnoreCase) ||
                    path.Equals("set/dynamic_campaign/map_points.set", StringComparison.OrdinalIgnoreCase)))
                {
                    using (var reader = new StreamReader(open(), Bytes, false))
                    {
                        if (path.EndsWith(".inc", StringComparison.OrdinalIgnoreCase)) Supply = reader.ReadToEnd();
                        else MapPoints = reader.ReadToEnd();
                    }
                    return;
                }
                if (ScanWeather && path.StartsWith(WeatherPrefix, StringComparison.OrdinalIgnoreCase) &&
                    path.EndsWith(".set", StringComparison.OrdinalIgnoreCase))
                {
                    if (Array.Exists(path.Split('/'), part => part.Length == 0 || part == "." || part == ".." ||
                        part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) return;
                    using (var reader = new StreamReader(open(), Bytes, false))
                    {
                        string preset = reader.ReadToEnd();
                        if (preset.IndexOf('\0') < 0) WeatherPresets[path] = preset;
                    }
                    return;
                }
                if (ReadAllies && (path.Equals(AllyScript,StringComparison.OrdinalIgnoreCase) ||
                    path.Equals(SwitchScript,StringComparison.OrdinalIgnoreCase) || path.Equals(SwitchButton,StringComparison.OrdinalIgnoreCase)))
                {
                    using (var reader=new StreamReader(open(),Bytes,false))
                    {
                        string data=reader.ReadToEnd();
                        if (path.Equals(AllyScript,StringComparison.OrdinalIgnoreCase)) Mission=data;
                        else if (path.Equals(SwitchScript,StringComparison.OrdinalIgnoreCase))
                            HasSwitch=data.Contains("ai switch/switch_to_ai") && data.Contains("ai switch/switch_to_user") && data.Contains("{tag_add user_ai}");
                        else HasButton=data.Contains("switch_to_ai") && data.Contains("switch_to_user");
                    }
                    return;
                }
                if (path.Equals(DeploymentFile,StringComparison.OrdinalIgnoreCase) || path.Equals(WavesFile,StringComparison.OrdinalIgnoreCase) || path.Equals(PurchaseFile,StringComparison.OrdinalIgnoreCase))
                {
                    using (var reader = new StreamReader(open(),Bytes,false))
                    {
                        if (path.Equals(DeploymentFile,StringComparison.OrdinalIgnoreCase)) Deployment = reader.ReadToEnd();
                        else if (path.Equals(WavesFile,StringComparison.OrdinalIgnoreCase)) Waves = reader.ReadToEnd();
                        else Purchase = reader.ReadToEnd();
                    }
                    return;
                }
                string name;
                if (path.StartsWith("set/dynamic_campaign/unit_research_", StringComparison.OrdinalIgnoreCase) &&
                    Regex.IsMatch(path, @"^set/dynamic_campaign/unit_research_[a-z0-9_]+\.(set|inc)$", RegexOptions.IgnoreCase))
                {
                    using (var reader = new StreamReader(open(), Bytes, false))
                        Research[path] = reader.ReadToEnd();
                    return;
                }
                if ((ScanArmor || source != "base") && path.StartsWith(VehicleRoot, StringComparison.OrdinalIgnoreCase))
                {
                    string id = path.Substring(VehicleRoot.Length);
                    if (!Regex.IsMatch(id, @"^[^/]+/[^/]+/.+\.(def|ext|inc)$", RegexOptions.IgnoreCase) ||
                        Regex.IsMatch(id, @"^[^/]+/(airborne|marine|aircraft)/", RegexOptions.IgnoreCase)) return;
                    foreach (string part in id.Split('/'))
                        if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") ||
                            part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                            Regex.IsMatch(part, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase)) return;
                    using (var reader = new StreamReader(open(), Bytes, false))
                    {
                        string body = reader.ReadToEnd();
                        if (body.IndexOf('\0') >= 0) return;
                        Vehicles[id] = body;
                        VehicleSource[id] = source;
                    }
                    return;
                }
                if (path.Equals("set/vision/vision_fields.inc", StringComparison.OrdinalIgnoreCase))
                {
                    using (var reader = new StreamReader(open(), Bytes, false)) VisionFields = reader.ReadToEnd();
                    VisionSource = source;
                    return;
                }
                bool extra = Regex.IsMatch(path, @"^set/stuff/(?:rifle(?:/sniper|/ptr)?|mgun|smg|pistol|mortar|bazooka)/[^/]+$", RegexOptions.IgnoreCase)
                    && !path.EndsWith(".ammo", StringComparison.OrdinalIgnoreCase);
                if (path.Equals("set/small_firearms_accuracy.inc", StringComparison.OrdinalIgnoreCase))
                {
                    using (var reader = new StreamReader(open(), Bytes, false)) Extra["accuracy.inc"] = reader.ReadToEnd();
                    return;
                }
                if (extra) name = path.Substring(10);
                else if (path.StartsWith(GroundPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string file = path.Substring(GroundPrefix.Length);
                    if (GroundNation(file) == null) return;
                    name = "reactive/" + file;
                }
                else if (path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) name = path.Substring(Prefix.Length);
                else return;
                if (name.Length == 0 || name.EndsWith("/") || name.Equals("gun.pattern", StringComparison.OrdinalIgnoreCase)) return;
                foreach (string part in name.Split('/'))
                    if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") ||
                        part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        Regex.IsMatch(part, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase)) return;
                using (Stream stream = open())
                using (var reader = new StreamReader(stream, Bytes, false))
                {
                    string text = reader.ReadToEnd();
                    if (text.IndexOf('\0') >= 0) { Warnings.Add(UiLanguage.Text("跳过二进制文件 ", "Skipped binary file ") + name); return; }
                    if (extra) Extra[name] = text;
                    else Files[name] = text;
                    Sources[name] = source;
                }
            }

            public void ReadPak(string file, string relativeDir, string source)
            {
                using (ZipArchive zip = ZipFile.OpenRead(file))
                    foreach (ZipArchiveEntry entry in zip.Entries)
                        ReadFile(relativeDir + entry.FullName, source, entry.Open);
            }

            private void ReadDirectory(string dir, string prefix, string source)
            {
                if (!Directory.Exists(dir)) return;
                string[] packs = Directory.GetFiles(dir, "*.pak");
                Array.Sort(packs, StringComparer.OrdinalIgnoreCase);
                foreach (string pak in packs)
                {
                    try { ReadPak(pak, prefix, source); }
                    catch (InvalidDataException) { Warnings.Add(UiLanguage.Text("无法解析 ", "Could not read ") + pak); }
                    catch (NotSupportedException) { Warnings.Add(UiLanguage.Text("不支持的压缩方式 ", "Unsupported compression in ") + pak); }
                }
                if (prefix == "")
                    ReadDirectory(Path.Combine(dir, "entity"), "entity/", source);
                if (prefix == "entity/")
                {
                    ReadDirectory(Path.Combine(dir, "-vehicle"), VehicleRoot, source);
                    return;
                }
                if (prefix == "set/")
                {
                    ReadDirectory(Path.Combine(dir, "dynamic_campaign"), "set/dynamic_campaign/", source);
                    ReadDirectory(Path.Combine(dir, "vision"), "set/vision/", source);
                    var inc = Path.Combine(dir, "small_firearms_accuracy.inc");
                    if (File.Exists(inc)) ReadFile("set/small_firearms_accuracy.inc", source, delegate { return File.OpenRead(inc); });
                }
                if (prefix == "set/vision/")
                {
                    string fields = Path.Combine(dir, "vision_fields.inc");
                    if (File.Exists(fields)) ReadFile(prefix + "vision_fields.inc", source, delegate { return File.OpenRead(fields); });
                    return;
                }
                if (prefix == "set/dynamic_campaign/")
                {
                    foreach (string file in Directory.GetFiles(dir, "unit_research_*.*"))
                        ReadFile(prefix + Path.GetFileName(file), source, delegate { return File.OpenRead(file); });
                    return;
                }
                if (prefix.Length < Prefix.Length)
                {
                    if (prefix == "set/stuff/")
                        foreach (string category in new[] { "reactive", "rifle", "pistol", "smg", "mgun", "mortar", "bazooka" })
                            ReadDirectory(Path.Combine(dir, category), prefix + category + "/", source);
                    string child = Prefix.Substring(prefix.Length).Split('/')[0];
                    ReadDirectory(Path.Combine(dir, child), prefix + child + "/", source);
                    return;
                }
                foreach (string child in Directory.GetDirectories(dir))
                    if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
                        ReadDirectory(child, prefix + Path.GetFileName(child) + "/", source);
                foreach (string file in Directory.GetFiles(dir))
                    if (!file.EndsWith(".pak", StringComparison.OrdinalIgnoreCase))
                        ReadFile(prefix + Path.GetFileName(file), source, delegate { return File.OpenRead(file); });
            }

            public string LoadOrderWarning, WestLogic;

            private void UseBaseOnly(string reason)
            {
                LoadOrderWarning = reason + UiLanguage.Text(
                    " 应用时将基于原版资源生成配置。若还启用了其他 MOD，请到「MOD 检测」选择 options.set 后重新应用。",
                    " Base-game settings can still be applied. If you use additional mods, select options.set in Mod Compatibility and apply again.");
                Warnings.Add(LoadOrderWarning);
            }

            public void ReadMods(string modDir, string pakPath, string profiles = null)
            {
                string options = GameProfiles.FindOptions(modDir, profiles);
                if (options == null)
                {
                    UseBaseOnly(UiLanguage.Text("未找到游戏的 options.set。", "Game options.set was not found."));
                    return;
                }

                Log.AppendLine(options);
                string text;
                try
                {
                    text = Regex.Replace(File.ReadAllText(options), @"(?m);[^\r\n]*", "");
                }
                catch (IOException) { text = null; }
                catch (UnauthorizedAccessException) { text = null; }
                if (text == null)
                {
                    UseBaseOnly(UiLanguage.Text("无法读取游戏的 options.set。", "Game options.set could not be read."));
                    return;
                }

                Match block = Regex.Match(text, @"(?is)\{mods\b([^{}]*)\}");
                if (!block.Success && Regex.IsMatch(text, @"(?i)\{mods\b"))
                {
                    UseBaseOnly(UiLanguage.Text("游戏加载顺序文件不完整。", "The game load-order file is incomplete."));
                    return;
                }
                string game = Directory.GetParent(Path.GetDirectoryName(pakPath)).FullName;
                string workshop = Path.GetFullPath(Path.Combine(game, @"..\..\workshop\content\400750"));
                bool seen = false;
                foreach (Match item in Regex.Matches(block.Groups[1].Value, @"""([^""]+)"""))
                {
                    string key = Regex.Replace(item.Groups[1].Value, @":\d+$", "");
                    if (key.Equals("mod_3857143186", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("3857143186", StringComparison.Ordinal))
                    {
                        Warnings.Add(UiLanguage.Text(
                            "旧工坊版 3857143186 仍在启用列表中，已跳过它的覆盖文件。请在游戏中停用旧版、启用新版 3858269020。",
                            "Legacy Workshop item 3857143186 is still enabled. Its overrides were skipped. Disable it in game and enable item 3858269020."));
                        continue;
                    }
                    if (ModInstallation.IsThisMod(modDir, key)) { Order.Add(key); seen = true; if (Inspect != null) Inspect(key,modDir,UiLanguage.Text("本 MOD", "This mod")); continue; }
                    if (key == "." || key == ".." || key.Length == 0 || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                    string dir = Regex.IsMatch(key, @"^mod_\d+$", RegexOptions.IgnoreCase)
                        ? Path.Combine(workshop, key.Substring(4)) : Path.Combine(game, "mods", key);
                    if (!Directory.Exists(dir)) { Warnings.Add(UiLanguage.Text("未找到 ", "Missing ") + key); continue; }
                    string info = Path.Combine(dir, "mod.info");
                    string title = File.Exists(info) ? Regex.Match(File.ReadAllText(info), @"(?i)\{name\s+""([^""]+)""").Groups[1].Value : "";
                    if (seen) Warnings.Add(key + UiLanguage.Text(" 排在本配置器模组之后，可能覆盖设置。", " loads after this mod and may override its settings."));
                    Order.Add(key);
                    Mods++;
                    if (Inspect != null) { Inspect(key,dir,title); continue; }
                    if (key.Equals("mod_2897299509",StringComparison.OrdinalIgnoreCase) || title.Equals("West-81",StringComparison.OrdinalIgnoreCase))
                    {
                        WestLogic = Path.Combine(dir,"resource","gamelogic.pak");
                        // West-81 explicitly removes WWII vehicles before mounting its own.
                        foreach(string id in new List<string>(Vehicles.Keys))
                            if (Regex.IsMatch(id, @"^(germany|finland|eng|usa|ussr)/", RegexOptions.IgnoreCase))
                            {
                                Vehicles.Remove(id);
                                VehicleSource.Remove(id);
                            }
                    }
                    ReadDirectory(Path.Combine(dir, "resource"), "", key);
                    foreach (string relative in new[] { "properties/resupply.inc", "set/dynamic_campaign/map_points.set" })
                    {
                        string loose = Path.Combine(dir, "resource", relative);
                        if (File.Exists(loose)) ReadFile(relative, key, delegate { return File.OpenRead(loose); });
                    }
                    ReadLooseWeather(Path.Combine(dir, "resource"), key);
                    if (ReadAllies)
                    {
                        string maps=Path.Combine(dir,"resource","map");
                        if (Directory.Exists(maps))
                        {
                            string[] packs=Directory.GetFiles(maps,"*.pak");
                            Array.Sort(packs,StringComparer.OrdinalIgnoreCase);
                            foreach(string pack in packs) ReadPak(pack,"map/",key);
                        }
                    }
                    foreach (string rel in new [] { DeploymentFile, WavesFile, PurchaseFile, AllyScript, SwitchScript, SwitchButton })
                    {
                        string file = Path.Combine(dir,"resource",rel);
                        if (File.Exists(file)) ReadFile(rel,key,delegate { return File.OpenRead(file); });
                    }
                    int count = 0;
                    foreach (string owner in Sources.Values) if (owner == key) count++;
                    Log.AppendLine(key + " " + title + UiLanguage.Text("  读取 ", "  Read ") + count);
                }
                if (!seen) Warnings.Add(UiLanguage.Text("请在游戏中启用本模组并排在最后。", "Enable this mod and place it last in the game load order."));
            }
        }

        private static int VisionGroup(string id)
        {
            id = id.ToLowerInvariant();
            if (id.StartsWith("tank_") || id.StartsWith("stank_")) return 0;
            if (id.StartsWith("cannon_")) return 1;
            if (id == "human" || id.StartsWith("human_") || id == "soldier_focused" ||
                id == "rifle_telescope" || id == "field_glass") return 2;
            return -1;
        }

        private static string BuildVision(GunScan scan, ModConfig cfg)
        {
            const string marker = "; Generated by ConquestModConfigurator - vision";
            var factors = new[] { cfg.VisionFactor(0), cfg.VisionFactor(1), cfg.VisionFactor(2) };
            if (Array.TrueForAll(factors, IsNearOne)) return null;
            if (string.IsNullOrEmpty(scan.VisionFields)) throw new IOException(UiLanguage.Text("找不到 vision_fields.inc，无法生成视野配置。", "Could not find vision_fields.inc for sight settings."));
            int[] counts = new int[3];
            // Preserve comments, field angles and other mods' spotting rules.
            string result = Regex.Replace(scan.VisionFields,
                @"(?ms)^[ \t]*\{\s*""([^""]+)""(?:(?!^[ \t]*\{\s*"").)*", delegate(Match field)
            {
                int group = VisionGroup(field.Groups[1].Value);
                if (group < 0 || IsNearOne(factors[group])) return field.Value;
                return Regex.Replace(field.Value,
                    @";[^\r\n]*|(\(\s*""(?:spotting2?|glass)""\s+r\(\s*)(\d+(?:\.\d+)?)", delegate(Match m)
                {
                    if (!m.Groups[1].Success) return m.Value;
                    counts[group]++;
                    return m.Groups[1].Value + ScaleGameNumber(m.Groups[2].Value, factors[group]);
                }, RegexOptions.IgnoreCase);
            });
            scan.Log.AppendLine(UiLanguage.Text("视野来源 ", "Sight source ") + scan.VisionSource);
            for (int i = 0; i < 3; i++)
            {
                string label = new[] { UiLanguage.Text("坦克", "Tank"), UiLanguage.Text("火炮", "Artillery"), UiLanguage.Text("步兵", "Infantry") }[i];
                if (counts[i] == 0 && !IsNearOne(factors[i])) scan.Warnings.Add(label + UiLanguage.Text("视野格式未识别", " sight format could not be recognized"));
                scan.Log.AppendLine(label + UiLanguage.Text("视野 x", " sight x") + factors[i] + UiLanguage.Text("  修改 ", "  Updated ") + counts[i] + UiLanguage.Text(" 项", " entries"));
            }
            return result == scan.VisionFields ? null : marker + "\r\n" + result;
        }

        private static string VehicleNation(string path)
        {
            switch (path.Split('/')[0].ToLowerInvariant())
            {
                case "frg": return "frg"; case "sov": return "sov";
                case "prc": return "prc"; case "csa": return "csa";
                case "germany": case "ger": return "ger";
                case "ussr": case "russia": case "rus": return "rus";
                case "eng": return "eng"; case "britain": case "uk": return "uk";
                case "usaf": return "usaf"; case "usa": return "usa";
                case "france": case "fra": return "fra";
                case "hungary": case "hun": return "hun";
                case "italy": case "ita": return "ita";
                case "japan": case "jap": return "jap";
                case "poland": case "pol": return "pol";
                case "finland": case "fin": return "fin";
                default: return "unknown";
            }
        }

        // Mask comments before processing multiline blocks. Preserve the original bytes.
        private static string AdjustData(string text, double factor, bool armor)
        {
            if (IsNearOne(factor)) return text;
            var comments = new List<string>();
            string data = Regex.Replace(text, @";[^\r\n]*", m => {
                comments.Add(m.Value);
                return "\0" + (comments.Count-1) + "\0";
            });
            MatchEvaluator scaled = m => m.Groups[1].Value + ScaleGameNumber(m.Groups[2].Value, factor);
            const RegexOptions ic = RegexOptions.IgnoreCase;
            if (armor)
            {
                // Scale each directional value, keeping the original separators and labels.
                MatchEvaluator vector = m => m.Groups[1].Value + Regex.Replace(m.Groups[2].Value,
                    @"\d+(?:\.\d+)?", n => ScaleGameNumber(n.Value, factor));
                data = Regex.Replace(data, @"\{thickness\b(?:[^{}]|\{[^{}]*\})*\}", block =>
                    Regex.Replace(block.Value, @"(\{(?:thickness|front|rear|left|right|top|bottom)\b)((?:\s+\d+(?:\.\d+)?)+)(?=[\s}])", vector, ic), ic);
                // West-81 stores the hull and turret in armor macro arguments.
                data = Regex.Replace(data, @"\(\s*""(?:armor_(?:heavy|medium|light)(?:_\w+)?|comp_armor_increment|armor_mantlet|armor_engine)""(?:[^()]|\([^()]*\))*\)", block =>
                    Regex.Replace(block.Value, @"(\b(?:turret|body|t)\d*\s*\()(\s*\d+(?:\.\d+)?(?:\s+\d+(?:\.\d+)?)*)(?=\s*\))", vector, ic), ic);
                data = Regex.Replace(data, @"(\(\s*""(?:armor|shield(?:_group|_part|_tear)?)""\s+args\s+""[^""]+""\s+)(\d+(?:\.\d+)?)(?=[\s)])", scaled, ic);
                data = Regex.Replace(data, @"(\bthickness\(\s*)(\d+(?:\.\d+)?)(?=\s*\))", scaled, ic);
                data = Regex.Replace(data, @"(\(\s*""shield_track""\s+args\s+""[^""]+""\s+)(\d+(?:\.\d+)?)(?=\s*\))", scaled, ic);
            }
            else
            {
                data = Regex.Replace(data, @"\(\s*""penetration(?:_short|_medium|_long)?""(?:[^()]|\([^()]*\))*\)", block =>
                    Regex.Replace(block.Value, @"(\b[a-e]\(\s*)(\d+(?:\.\d+)?)(?=\s*\))", scaled, ic), ic);
                data = Regex.Replace(data, @"\{projectileDamageTable\b(?:[^{}]|\{[^{}]*\})*\}", block =>
                    Regex.Replace(block.Value, @"(\{\s*\d+(?:\.\d+)?\s+)(\d+(?:\.\d+)?)(?=\s*\})", scaled), ic);
            }
            return Regex.Replace(data, @"\x00(\d+)\x00", m => comments[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)]);
        }

        private static string OutputIndex(string modDir)
        {
            string root = Path.GetFullPath(modDir).TrimEnd('\\').ToUpperInvariant();
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ConquestConfigurator", "generated", Fingerprint(Encoding.UTF8.GetBytes(root)) + ".txt");
        }

        private static string Fingerprint(byte[] data)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
        }

        private sealed class OutputHistory
        {
            private readonly Dictionary<string,string> hashes = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            private readonly List<string> next = new List<string>();
            private readonly string path;

            public OutputHistory(string modDir)
            {
                path = OutputIndex(modDir);
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadLines(path))
                    if (line.Length > 65 && line[64] == '\t') hashes[line.Substring(65)] = line.Substring(0,64);
            }

            public bool Generated(string key, string file, bool listed, Func<bool> legacy)
            {
                string hash;
                if (hashes.TryGetValue(key, out hash))
                    return Fingerprint(File.ReadAllBytes(file)) == hash || legacy();
                return listed || legacy();
            }

            public void Record(string key, string file)
            {
                next.Add(Fingerprint(File.ReadAllBytes(file)) + "\t" + key);
            }

            public void Save()
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + "." + Guid.NewGuid().ToString("N");
                try
                {
                    File.WriteAllLines(temp, next, Utf8NoBom);
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
        }

        private static bool MatchesOldArmor(GunScan scan, ModConfig previous, string rel, string file)
        {
            string original;
            if (!scan.Vehicles.TryGetValue(rel, out original)) return false;
            double factor = previous.ArmorFactor(0, VehicleNation(rel));
            if (IsNearOne(factor)) return false;
            string generated = AdjustData(original, factor, true);
            return generated != original && generated == GunScan.Bytes.GetString(File.ReadAllBytes(file));
        }

        private static void KeepCustom(GunScan scan, string file, string copy, string rel)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            if (File.Exists(copy))
            {
                scan.Skipped++;
                scan.Warnings.Add(UiLanguage.Text("保留自定义文件，跳过该项 ", "Preserved custom file, skipped override ") + rel);
            }
            File.Copy(file, copy, true);
        }


        private static void StageArmor(string modDir, string temp, ModConfig cfg, GunScan scan, Stack<Action> undo, OutputHistory history, ModConfig previous, ModConfig shipped)
        {
            string manifest = Path.Combine(modDir, "tools", "armor-files.txt");
            if (!cfg.ArmorEnabled(0) && !File.Exists(manifest) && !File.Exists(OutputIndex(modDir))) return;
            string live = Path.Combine(modDir, "resource", "entity", "-vehicle");
            string next = Path.Combine(temp, "armor-next"), old = Path.Combine(temp, "armor-old");
            var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(manifest)) owned.UnionWith(File.ReadAllLines(manifest));
            var files = new List<string>();
            int third = 0;
            // Do not reintroduce WWII vehicles before a conversion has loaded.
            if (!scan.PreparingActivation && cfg.ArmorEnabled(0))
            {
                foreach (var kv in scan.Vehicles)
                {
                    string nation = VehicleNation(kv.Key);
                    double factor = cfg.ArmorFactor(0, nation);
                    if (IsNearOne(factor)) continue;
                    string result = AdjustData(kv.Value, factor, true);
                    if (result == kv.Value) continue;
                    string path = Path.Combine(next, kv.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, result, GunScan.Bytes);
                    files.Add(kv.Key);
                    if (scan.VehicleSource[kv.Key] != "base") third++;
                    scan.Log.AppendLine(UiLanguage.Text("装甲 x", "Armor x") + factor + " " + nation + " " + scan.VehicleSource[kv.Key] + " " + kv.Key);
                }
                if (files.Count == 0) scan.Warnings.Add(UiLanguage.Text("未找到符合条件的装甲数据。", "No supported armor data found."));
            }
            if (Directory.Exists(live))
            {
                // Keep any hand-authored files in the mod. Do not traverse links.
                var queue = new Stack<string>();
                queue.Push(live);
                while (queue.Count > 0)
                {
                    string dir = queue.Pop();
                    if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException(UiLanguage.Text("载具目录包含链接，未替换 ", "Skipped vehicle folder with a link ") + dir);
                    foreach (string child in Directory.GetDirectories(dir)) queue.Push(child);
                    foreach (string file in Directory.GetFiles(dir))
                    {
                        string rel = file.Substring(live.Length+1).Replace('\\','/');
                        if (history.Generated("armor/" + rel, file, owned.Contains(rel),
                            () => MatchesOldArmor(scan, previous, rel, file) ||
                                  (shipped != null && MatchesOldArmor(scan, shipped, rel, file)))) continue;
                        string copy = Path.Combine(next, rel);
                        if (File.Exists(copy))
                        {
                            files.RemoveAll(id => id.Equals(rel, StringComparison.OrdinalIgnoreCase));
                            if (scan.VehicleSource[rel] != "base") third--;
                        }
                        KeepCustom(scan, file, copy, rel);
                    }
                }
                Directory.Move(live, old);
                undo.Push(delegate { Directory.Move(old, live); });
            }
            if (Directory.Exists(next))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(live));
                Directory.Move(next, live);
                undo.Push(delegate { Directory.Move(live, next); });
            }
            if (File.Exists(manifest))
            {
                string saved = Path.Combine(temp, "armor-old.txt");
                File.Move(manifest, saved);
                undo.Push(delegate { File.Move(saved, manifest); });
            }
            scan.ArmorCount = files.Count;
            scan.Log.AppendLine(UiLanguage.Text("装甲覆写 ", "Armor overrides ") + files.Count + UiLanguage.Text("，其中第三方 ", ", including third-party files ") + third);
            foreach (string rel in files) history.Record("armor/" + rel, Path.Combine(live, rel));
            if (files.Count > 0)
            {
                string list = Path.Combine(temp, "armor-next.txt");
                File.WriteAllLines(list, files, Utf8NoBom);
                File.Move(list, manifest);
                undo.Push(delegate { File.Move(manifest, list); });
            }
        }

        private const string AllyScript = "map/multi/dcg_script.inc";
        private const string SwitchScript = "map/nikral's trigger.mi";
        private const string SwitchButton = "set/interaction_entity/construction/button.inc";
        private const string AllyMarker = "; Generated by ConquestModConfigurator - allied defense";
        private static string InsertDefenseAction(string text, string pattern, string action)
        {
            var matches = Regex.Matches(text,pattern,RegexOptions.Multiline);
            if (matches.Count != 1) throw new InvalidDataException(UiLanguage.Text("无法确认当前地图脚本的己方防守条件。请关闭守军等级和坦克托管。", "Could not confirm the friendly defense conditions. Disable garrison veterancy and tank handover."));
            int end = matches[0].Index + matches[0].Length;
            return text.Insert(end,"\r\n" + action);
        }

        // Only the attacker mission starts default_spawns after garrison_end.
        // setup consumes pending units in forward1..5, excluding linked/inactive units.
        private static string RecoverAttackGarrison(string mission, double scale)
        {
            const string anchor = @"{""dcg2/botdefend/default_spawns""";
            const string ready = @"{""dcg2/botdefend/garrison_ready""";
            int start = mission.IndexOf(anchor, StringComparison.Ordinal);
            if (start < 0 || mission.Contains("[Conquest] garrison check")) return mission;
            int end = mission.IndexOf(ready, start, StringComparison.Ordinal);
            if (end < 0) return mission;
            string section = mission.Substring(start, end - start);
            if (!section.Contains("dcg2/attack_bot_spawning") || !section.Contains("garrison_end$") ||
                !section.Contains("Forcing Garrison Ready!") || !section.Contains("_garrison_todo+")) return mission;
            var timer = Regex.Match(section, @"\{""delay""\s*\{time\s+100\}\s*\}(?=\s*\{""switch""\s*\{""case""\s*\{condition\s*\{type trigger\}\s*\{name ""dcg2/botdefend/garrison_ready""\})");
            if (!timer.Success) return mission;

            var zones = new StringBuilder();
            for (int i = 1; i <= 5; i++)
            {
                string zone = "{zone \"forward" + i + "\"}";
                if (!mission.Contains(zone)) return mission;
                zones.Append("{zone ").Append(zone).Append("}");
            }
            const string prefix = @"{group
                {select {tag {tag ""_garrison_todo+""}}}
                {include {zone {zone ""gamezone""}}";
            const string exclude = @"{exclude {state {state user_control}} {tag {tag user_ai}}";
            string selector = @"{selector {source advanced} {ignore_captured_by_user 0}
                " + prefix + " {state {state operatable}}} " + exclude + zones + "}}" +
                prefix + " {state {state \"operatable inactive\"}}} " + exclude + "}}" +
                prefix + " {state {state \"operatable linked\"}}} " + exclude + "}}}";
            int first = Math.Min(60, 25 + (int)Math.Ceiling(5 * scale));
            var actions = new StringBuilder();
            int elapsed = 0;
            foreach (int seconds in new[] { first, 70 })
            {
                actions.Append("{\"delay\" {time ").Append(seconds - elapsed).AppendLine("}}");
                elapsed = seconds;
                actions.AppendLine(@"{""if"" {condition {type event} {id ""dcg2/attack_bot_spawning""}}
                    {""if"" {condition {type cmp_i} {var ""garrison_ready$""} {op ""==""} {value 0}}
                        {""con"" {text ""[Conquest] garrison check +" + seconds + @"s""}}
                        {""if"" {condition {type entities} " + selector + @" {count {op "">""} {value 0}}}
                            {""con"" {text ""[Conquest] garrison pending outside setup or inactive/linked: hold in place""}}
                            {""entity_state"" " + selector + @" {tag_add ""+garrisoned""} {tag_remove ""_garrison_todo+""}}
                        }
                    }
                }");
            }
            actions.Append("{\"delay\" {time ").Append(100 - elapsed).Append("}}");
            return mission.Remove(start + timer.Index, timer.Length).Insert(start + timer.Index, actions.ToString());
        }


        private static void ApplyAllies(string dir, GunScan scan, ModConfig cfg)
        {
            string file = Path.Combine(dir,"resource",AllyScript);
            bool owned = File.Exists(file) && File.ReadAllText(file,GunScan.Bytes).StartsWith(AllyMarker,StringComparison.Ordinal);
            if (!scan.ReadAllies)
            {
                if (owned) File.Delete(file);
                return;
            }
            if (cfg.AllyRank == 0 && cfg.AllyTanks == 0 &&
                ((File.Exists(file) && !owned) || scan.Mission == null || scan.Mission.Contains(AllyMarker) || scan.Mission.Contains("\0")))
            {
                scan.Warnings.Add(UiLanguage.Text("已跳过不兼容的守军脚本。", "Skipped incompatible garrison script."));
                return;
            }
            if (File.Exists(file) && !owned) throw new IOException(UiLanguage.Text("已有自定义 dcg_script.inc，未覆盖。", "Kept existing custom dcg_script.inc."));
            if (scan.Mission == null || scan.Mission.Contains(AllyMarker) || scan.Mission.Contains("\0"))
                throw new InvalidDataException(UiLanguage.Text("未找到兼容的征服任务脚本。", "No compatible Conquest mission script found."));
            string text = RecoverAttackGarrison(scan.Mission, cfg.EnemyGarrisonScale);
            if (text == scan.Mission && cfg.EnemyGarrisonScale > 1)
                scan.Warnings.Add(UiLanguage.Text("当前地图脚本不支持守军部署检查。", "Garrison checks unavailable for this mission script."));
            const string guard = @"\{var\s+""user_is_defender\$""\}\s*\{op\s+""==""\}\s*\{value\s+1\}\s*\}";
            if (cfg.AllyRank > 0)
            {
                // This branch runs once during setup, before the original per-flag cleanup.
                text=InsertDefenseAction(text,
                    @"^[ \t]*\{""balance_cmp_def""\s*\{condition\s*\}\s*\{actions\s*\{""delay""\s*\{time\s+1\.5\}\s*\}\s*\{""switch""\s*\{""case""\s*\{condition\s*\{type\s+cmp_i\}\s*" + guard,
                    @"                            {""actor_state""
                                {selector
                                    {source advanced}
                                    {ignore_captured_by_user 0}
                                    {group
                                        {select {tag {tag cmp_def}}}
                                        {include {prop {prop human}} {state {state operatable}}}
                                        {exclude {state {state inactive}} {state {state user_control}}}
                                    }
                                }
                                {human {veterancy " + cfg.AllyRank + @"}}
                            }");
            }
            if (cfg.AllyTanks > 0)
            {
                if (!text.Contains(@"(include ""/map/nikral's trigger.mi"")") || !text.Contains("{tag_add player_armor}") ||
                    !text.Contains("{tag user_ai}") || !scan.HasSwitch || !scan.HasButton)
                    throw new InvalidDataException(UiLanguage.Text("坦克托管需要启用 Auto Medic（2829744930）的 AI 切换脚本和按钮。请检查加载顺序或将托管数量设为 0。", "Tank handover requires the Auto Medic (2829744930) AI switch and button. Check load order or set the limit to 0."));
                text=InsertDefenseAction(text,
                    @"^[ \t]*\{""dcg2/userdefend/prep_end""\s*\{condition\s*\{terms\s*\{""1\.cmp_i""\s*" + guard +
                    @"\s*\{""2\.cmp_i""\s*\{var\s+""prep_inform\$""\}\s*\{op\s+""==""\}\s*\{value\s+1\}\s*\}\s*\}\s*\}\s*\{actions",
                    @"                    {""entity_state""
                        {selector
                            {source advanced}
                            {ignore_captured_by_user 0}
                            {group
                                {select {tag {tag player_armor}}}
                                {include {prop {prop tank}} {state {state ""operatable user_control""}}}
                                {exclude {tag {tag user_ai}} {tag {tag no_scavenge}} {state {state inactive}}}
                            }
                            {amount " + cfg.AllyTanks + @"}
                        }
                        {tag_add switch_to_ai}
                    }");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file,AllyMarker+"\r\n"+text,GunScan.Bytes);
        }

        private const string AiMixLua = @"local mixCounts = { tank = 0, gun = 0, infantry = 0 }
local mixTotal = 0
local mixKinds = { ""tank"", ""gun"", ""infantry"" }
local foreignUnits = nil
local foreignRejected = {}
local foreignReported = {}

local function MixKind(unit)
    local platform = ConquestPurchaseScoring.GetPlatformLabel(unit)
    if platform == ""Tank"" then return ""tank"" end
    if platform == ""Cannon"" then return ""gun"" end
    if platform == ""SPG"" then
        if ConquestPurchaseScoring.UnitHasTag(unit, ""IndirectFire"")
            or ConquestPurchaseScoring.UnitHasTag(unit, ""Howitzer"")
            or ConquestPurchaseScoring.UnitHasTag(unit, ""Artillery"") then return ""gun"" end
        return ""tank""
    end
    if platform == ""InfantrySquad"" or platform == ""InfantrySingle"" then return ""infantry"" end
    return nil
end

local function AddForeignCandidates(candidates, seen)
    if #mixNations == 0 then return end
    if not foreignUnits then
        foreignUnits = {}
        for _, nation in ipairs(mixNations) do
            if nation ~= BotApi.Instance.army then
                local module = ""/script/multiplayer/units/"" .. nation .. ""/conquest."" .. nation
                if module_exists(module) then
                    local loaded, err = pcall(require, module)
                    if not loaded then print(""[Conquest AI mix] foreign module failed"", nation, tostring(err)) end
                    for _, group in ipairs(loaded and Purchases[""conquest."" .. nation] or {}) do
                        for _, entry in ipairs(group.Units or {}) do
                            if type(entry.unit) == ""string"" and MixKind(entry) then
                                table.insert(foreignUnits, { nation = nation, entry = entry })
                            end
                        end
                    end
                else
                    print(""[Conquest AI mix] foreign module missing"", nation)
                end
            end
        end
    end
    local checked, available = 0, 0
    for _, source in ipairs(foreignUnits) do
        local unit = source.entry.unit
        if not seen[unit] and not foreignRejected[unit] then
            checked = checked + 1
            if BotApi.Commands:IsUnitAvailable(unit) then
                available = available + 1
                seen[unit] = true
                table.insert(candidates, source.entry)
                foreignReported[source.entry] = source.nation
            end
        end
    end
    if not foreignReported.probed then
        foreignReported.probed = true
        print(""[Conquest AI mix] cross-nation candidates available"", available, ""checked"", checked, ""army"", BotApi.Instance.army)
    end
end

local function MixCandidates(candidates)
    local pools = { tank = {}, gun = {}, infantry = {} }
    for _, unit in ipairs(candidates) do
        local kind = MixKind(unit)
        if kind then table.insert(pools[kind], unit) end
    end
    local best, deficit
    for _, kind in ipairs(mixKinds) do
        if mixTargets[kind] > 0 and #pools[kind] > 0 then
            local gap = (mixTotal + 1) * mixTargets[kind] - 100 * mixCounts[kind]
            if not best or gap > deficit then best, deficit = kind, gap end
        end
    end
    return best and pools[best] or candidates
end

";
        private const string PurchaseFile = "script/multiplayer/modes/conquest/purchase.lua";
        private const string PurchaseMarker = "-- Generated by ConquestModConfigurator - AI composition";

        private static void ApplyAiComposition(string modDir, GunScan scan, ModConfig cfg)
        {
            var path = Path.Combine(modDir, "resource", PurchaseFile);
            string source = scan.Purchase;
            // Preserve a user-authored override in the target itself.
            if (File.Exists(path) && !File.ReadAllText(path, GunScan.Bytes).StartsWith(PurchaseMarker, StringComparison.Ordinal))
            {
                scan.Warnings.Add(UiLanguage.Text("已保留自定义采购脚本，跳过 AI 兵种比例与混编。", "Preserved the custom purchase script. AI composition and nation mixing were skipped."));
                return;
            }
            if (!cfg.AiRatioEnabled && cfg.AiNationMask == 0)
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            const string choose = "local selectedUnit = ConquestPurchaseScoring.SelectUnitForCurrentPlan(unitsToSpawn)";
            const string candidates = "if #unitsToSpawn == 0 then";
            const string pick = "ConquestState.pendingPurchaseUnit = selectedUnit";
            const string spawn = "if not BotApi.Commands:SpawnAt(unit, maxSquadSize, spawnPointIndex) then";
            const string commit = "CommitGarrisonSpawnPointIndex(placementClass)";
            if (source == null || source.Contains(PurchaseMarker) || !source.Contains(choose) ||
                !source.Contains(candidates) || !source.Contains(pick) || !source.Contains(spawn) ||
                !source.Contains("\t\t" + commit))
            {
                if (File.Exists(path)) File.Delete(path);
                scan.Warnings.Add(UiLanguage.Text("当前采购脚本与 AI 兵种配置不兼容。", "The active purchase script is incompatible with AI composition."));
                return;
            }
            var nations = new List<string>();
            for (int i = 0; i < ModConfig.AiNations.Length; i++)
                if ((cfg.AiNationMask & (1 << i)) != 0) nations.Add("\"" + ModConfig.AiNations[i] + "\"");
            string settings = string.Format(CultureInfo.InvariantCulture,
                "local mixTargets = {{ tank = {0}, gun = {1}, infantry = {2} }}\nlocal mixNations = {{ {3} }}\n",
                cfg.AiTankPercent, cfg.AiGunPercent, cfg.AiInfantryPercent, string.Join(", ", nations.ToArray()));
            source = source.Replace(candidates, @"local seen = {}
    for _, unit in ipairs(unitsToSpawn) do seen[unit.unit] = true end
    AddForeignCandidates(unitsToSpawn, seen)
    " + candidates);
            if (cfg.AiRatioEnabled)
                source = source.Replace(choose, "local selectedUnit = ConquestPurchaseScoring.SelectUnitForCurrentPlan(MixCandidates(unitsToSpawn))");
            source = source.Replace(spawn, @"local selected = ConquestState.pendingPurchaseUnit
    local foreign = foreignReported[selected]
    if not BotApi.Commands:SpawnAt(unit, maxSquadSize, spawnPointIndex) then
        if foreign and selected then
            foreignRejected[selected.unit] = true
            print(""[Conquest AI mix] cross-nation spawn refused"", foreign, selected.unit)
        end");
            const string success = "\tif isGarrisonSpawn then";
            int afterSpawn = source.IndexOf("ConquestWaves.OnSpawnRefused(unit)", StringComparison.Ordinal);
            int record = afterSpawn < 0 ? -1 : source.IndexOf(success, afterSpawn, StringComparison.Ordinal);
            if (record < 0)
            {
                scan.Warnings.Add(UiLanguage.Text("未识别采购成功入口，已跳过 AI 兵种配置。", "Could not identify the successful purchase hook. AI composition was skipped."));
                return;
            }
            source = source.Insert(record, @"    local kind = MixKind(selected)
    if kind then
        mixCounts[kind] = mixCounts[kind] + 1
        mixTotal = mixTotal + 1
        if mixTotal % 10 == 0 then
            print(""[Conquest AI mix] purchases"", mixTotal, ""tanks"", mixCounts.tank, ""guns"", mixCounts.gun, ""infantry"", mixCounts.infantry)
        end
    end
    if foreign then print(""[Conquest AI mix] cross-nation spawn accepted"", foreign, selected.unit) end

");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, PurchaseMarker + "\n" + settings + AiMixLua + "\n" + source, GunScan.Bytes);
        }

        private const string DeploymentFile = "set/multiplayer/games/campaign_capture_the_flag.set";
        private const string WavesFile = "script/multiplayer/modes/conquest/waves.lua";
        // The two defense budgets use StartMP before attackerMultiplier. Keep their
        // effective values independent of the extra purchasing power of the bot.
        private static string ScaleBotResources(string text, double factor)
        {
            if (factor <= 1) return text;
            int start = text.IndexOf("{Bots", StringComparison.Ordinal);
            int end = start < 0 ? -1 : text.IndexOf("{DefenseLevel", start, StringComparison.Ordinal);
            if (end<0) throw new InvalidDataException(UiLanguage.Text("缺少征服 AI 预算配置。", "Conquest AI budget is missing."));
            string bot = text.Substring(start,end-start);
            var mp = new Regex(@"(?m)^([ \t]*\{(?:StartMP|FinishMP)\s+)([\d.]+)(\s+min\s+)(\d+)(?=\s+attackerMultiplier)");
            var cp = new Regex(@"(?m)^([ \t]*\{Base\s+""0:)(\d+)(?=""\})");
            var defense = new Regex(@"(?m)^([ \t]*\{DefenseBudget(?:Player|AI)\s+)([\d.]+)(?=\s*\})");
            // West-81 uses a time series for CP, with an optional minimum for FinishMP.
            if (Regex.IsMatch(bot, @"\{Base\s+""0:\d+\s+\d+:") && defense.Matches(text).Count==6)
            {
                bot = Regex.Replace(bot, @"(?m)^([ \t]*\{(?:StartMP|FinishMP)\s+)([\d.]+)(?:\s+min\s+(\d+))?(?=\s+attackerMultiplier)",
                    m => m.Groups[1].Value + ScaleGameNumber(m.Groups[2].Value,factor) +
                    (m.Groups[3].Success ? " min " + ScaleGameNumber(m.Groups[3].Value,factor) : ""));
                bot = Regex.Replace(bot, @"\{Base\s+""[0-9: ]+""\}", b => Regex.Replace(b.Value, @":(\d+)", n =>
                    ":" + Math.Ceiling(int.Parse(n.Groups[1].Value,CultureInfo.InvariantCulture)*factor).ToString(CultureInfo.InvariantCulture)));
                return defense.Replace(text.Substring(0,start)+bot+text.Substring(end), m => m.Groups[1].Value +
                    (double.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture)/factor).ToString("0.############",CultureInfo.InvariantCulture));
            }
            if (mp.Matches(bot).Count!=2 || cp.Matches(bot).Count!=1 || defense.Matches(text).Count!=6)
                throw new InvalidDataException(UiLanguage.Text("征服 AI 资源格式已变化，无法安全调整倍率。", "Conquest AI resource format changed. Budget scaling is unavailable."));
            Func<string,string> points = value => Math.Ceiling(int.Parse(value,CultureInfo.InvariantCulture)*factor).ToString(CultureInfo.InvariantCulture);
            bot = mp.Replace(bot, m => m.Groups[1].Value + ScaleGameNumber(m.Groups[2].Value,factor) + m.Groups[3].Value + points(m.Groups[4].Value));
            bot = cp.Replace(bot, m => m.Groups[1].Value + points(m.Groups[2].Value));
            text = text.Substring(0,start) + bot + text.Substring(end);
            return defense.Replace(text, m => m.Groups[1].Value +
                (double.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture)/factor).ToString("0.############",CultureInfo.InvariantCulture));
        }

        // Loaded after purchase.lua, before the first purchase. No shared utility.lua override.
        private const string RetryHooks = @"
-- Conquest only. utility.lua adds 1000 ms to the wait after a rejected spawn.
do
    local oldWait = GetCurrentSpawnWaitTime
    local originalRefusal = ConquestWaves.OnSpawnRefused
    local originalPurchase = ConquestWaves.OnUnitPurchased
    local originalStart = ConquestWaves.StartPurchasePhase
    local choose = ConquestPurchaseScoring.SelectUnitForCurrentPlan
    local failures, recent, shortWait = 0, {}, false

    local function reset()
        failures, recent, shortWait = 0, {}, false
    end

    function ConquestWaves.StartPurchasePhase(...)
        reset()
        return originalStart(...)
    end

    function ConquestWaves.OnUnitPurchased(...)
        reset()
        return originalPurchase(...)
    end

    function GetCurrentSpawnWaitTime()
        if shortWait then
            shortWait = false
            return 2000
        end
        return oldWait()
    end

    function ConquestPurchaseScoring.SelectUnitForCurrentPlan(units)
        if failures == 0 then return choose(units) end
        local ready, other = {}, {}
        for _, u in ipairs(units) do
            if not recent[u.unit] or failures - recent[u.unit] >= 3 then
                other[#other+1] = u
                if (BotApi.Commands:TimeToSpawnUnit(u.unit) or 0) <= 0 then
                    ready[#ready+1] = u
                end
            end
        end
        if #ready > 0 then return choose(ready) or choose(units) end
        if #other > 0 then return choose(other) or choose(units) end
        return choose(units)
    end

    function ConquestWaves.OnSpawnRefused(unit)
        originalRefusal(unit)
        local phase = ConquestState.purchasePhase
        -- Keep the map's own defender-opening cutoff and garrison handshake.
        if phase ~= PHASE_ATTACKER_WAVE and phase ~= PHASE_DEFENDER_COUNTERATTACK then return end
        if ConquestBattleResult.IsWinnerDecided() then return end
        failures = failures + 1
        recent[unit] = failures
        Context.SpawnInfo = nil
        Context.SpawnWait.RetryPendingUnit = false
        ConquestState.pendingPurchaseUnit = nil
        ConquestState.pendingPurchaseLane = nil
        ConquestState.pendingPurchaseForceCost = ConquestConfig.PurchaseForces.DefaultForceCost
        if failures >= 10 then
            print('Horde: 10 consecutive refusals, ending stalled phase', phase, ConquestState.phasePurchaseCount, ConquestState.phasePurchaseTarget)
            if phase == PHASE_ATTACKER_WAVE then
                FinishAttackerWave()
            else
                ConquestDefenderCounterattack.FinishActive()
            end
            reset()
        end
        shortWait = true
    end
end
";


        private static void ApplyBattle(string dir, GunScan scan, ModConfig cfg)
        {
            string deployment = Path.Combine(dir,"resource",DeploymentFile);
            string waves = Path.Combine(dir,"resource",WavesFile);
            const string owner = " Generated by ConquestModConfigurator - battle";
            var timer = new Regex(@"(?im)^([ \t]*\{preparationTime\s+)\d+(?=\s*\})");
            if (scan.Deployment == null || timer.Matches(scan.Deployment).Count != 1)
                throw new InvalidDataException(UiLanguage.Text("部署时间字段不兼容，请检查征服模式 MOD。", "Unsupported deployment time format. Check your Conquest mods."));
            string settings = timer.Replace(scan.Deployment, m => m.Groups[1].Value + (cfg.DefenseMinutes * 60));
            bool owned = File.Exists(waves) && File.ReadAllText(waves,GunScan.Bytes).StartsWith("--" + owner);
            if (File.Exists(deployment) && !File.ReadAllText(deployment,GunScan.Bytes).StartsWith(";" + owner))
                throw new IOException(UiLanguage.Text("本 MOD 已有自定义部署文件，未覆盖。", "Kept an existing custom deployment file."));
            if (cfg.EnemyUnitLimit > 0 || cfg.EnemyScale > 1)
            {
                if (File.Exists(waves) && !owned) throw new IOException(UiLanguage.Text("本 MOD 已有自定义 waves.lua，未覆盖。", "Kept an existing custom waves.lua."));
                string lua = scan.Waves ?? "";
                foreach (string token in new [] { "local function FinishAttackerWave()", "local function FinishDefenderOpening()",
                    "function ConquestWaves.UpdatePurchasePhase()", "function ConquestWaves.CanPurchaseUnit()",
                    "function ConquestWaves.OnUnitPurchased()", "ConquestDefenderCounterattack.FinishActive()", "ConquestState.attackerMaxWaves" })
                    if (!lua.Contains(token)) throw new InvalidDataException(UiLanguage.Text("当前 waves.lua 不兼容，请检查 MOD 或恢复 1 倍并将上限设为 0。", "Unsupported waves.lua. Check your mods or restore the scale to 1 and the cap to 0."));
                if (cfg.EnemyScale > 1)
                {
                    foreach (string hook in new [] { "function ConquestWaves.OnSpawnRefused(unit)", "function ConquestWaves.StartPurchasePhase(", "PHASE_DEFENDER_COUNTERATTACK" })
                        if (!lua.Contains(hook)) throw new InvalidDataException(UiLanguage.Text("当前征服脚本不支持增援重试，请检查 MOD 或恢复 1 倍。", "The Conquest script does not support reinforcement retries. Check your mods or restore the scale to 1."));
                    lua += RetryHooks;
                }
                if (cfg.EnemyUnitLimit > 0)
                {
                lua = lua.Replace("function ConquestWaves.UpdatePurchasePhase()", @"local hordeLimit = " + cfg.EnemyUnitLimit + @"
local function HordeAtLimit()
    return (ConquestState.hordePurchases or 0) >= hordeLimit
end

function ConquestWaves.UpdatePurchasePhase()
    if HordeAtLimit() then
        if ConquestBattleResult.IsWinnerDecided() then return end
        if ConquestState.purchasePhase == PHASE_ATTACKER_WAVE then
            ConquestState.attackerMaxWaves = ConquestState.waveNumber + 1
            FinishAttackerWave()
        elseif ConquestState.purchasePhase == PHASE_DEFENDER_OPENING then
            FinishDefenderOpening()
        elseif ConquestState.purchasePhase == PHASE_DEFENDER_COUNTERATTACK then
            ConquestDefenderCounterattack.FinishActive()
        elseif ConquestState.defenderOpeningGarrisonReadyPending then
            ConquestWaves.UpdateDefenderOpeningGarrisonReady()
        end
        return
    end");
                lua = lua.Replace("function ConquestWaves.CanPurchaseUnit()", @"function ConquestWaves.CanPurchaseUnit()
    if HordeAtLimit() then
        ConquestWaves.UpdatePurchasePhase()
        return false
    end").Replace("function ConquestWaves.OnUnitPurchased()", @"function ConquestWaves.OnUnitPurchased()
    ConquestState.hordePurchases = (ConquestState.hordePurchases or 0) + 1");
                }
                Directory.CreateDirectory(Path.GetDirectoryName(waves));
                File.WriteAllText(waves,"--" + owner + "\r\n" + lua,GunScan.Bytes);
            }
            else if (owned) File.Delete(waves);
            Directory.CreateDirectory(Path.GetDirectoryName(deployment));
            File.WriteAllText(deployment,";" + owner + "\r\n" + settings,GunScan.Bytes);
        }

        public static string Compatibility(string modDir)
        {
            string pak = FindPak(modDir,"gamelogic.pak");
            if (pak == null) throw new IOException(UiLanguage.Text("未找到 gamelogic.pak", "Could not find gamelogic.pak."));
            string root = Path.Combine(modDir,"resource") + Path.DirectorySeparatorChar;
            var own = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(root))
                foreach (string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
                {
                    string rel = file.Substring(root.Length).Replace('\\','/');
                    own.Add(rel);
                    for (string prefix = Path.GetDirectoryName(rel); !String.IsNullOrEmpty(prefix); prefix = Path.GetDirectoryName(prefix))
                        folders.Add(prefix);
                }
            folders.Add("");
            var scan = new GunScan();
            var body = new StringBuilder();
            var details = new StringBuilder();
            int order = 0, total = 0;
            scan.Inspect = delegate(string key,string dir,string title)
            {
                body.AppendLine((++order).ToString("00") + "    " + key + "    " + title);
                if (dir == modDir) { body.AppendLine(UiLanguage.Text("        当前配置器输出    ", "        Configurator outputs   ") + own.Count + UiLanguage.Text(" 个文件\r\n", " files\r\n")); return; }
                string res = Path.Combine(dir,"resource");
                var hits = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (string prefix in folders)
                    {
                        string sub = Path.Combine(res,prefix);
                        if (!Directory.Exists(sub)) continue;
                        foreach (string file in Directory.GetFiles(sub))
                        {
                            string rel = file.Substring(res.Length+1).Replace('\\','/');
                            if (own.Contains(rel)) hits.Add(rel);
                            if (!rel.EndsWith(".pak",StringComparison.OrdinalIgnoreCase)) continue;
                            try
                            {
                                using (var zip = ZipFile.OpenRead(file))
                                foreach (var item in zip.Entries)
                                {
                                    string path = Path.Combine(prefix,item.FullName.TrimStart('/','\\')).Replace('\\','/');
                                    if (own.Contains(path)) hits.Add(path);
                                }
                            }
                            catch (Exception ex) { scan.Warnings.Add(key + UiLanguage.Text(" 读取失败 ", " could not read ") + rel + " " + ex.Message); }
                        }
                    }
                }
                catch (Exception ex) { scan.Warnings.Add(key + UiLanguage.Text(" 检测不完整 ", " scan incomplete ") + ex.Message); }
                total += hits.Count;
                body.AppendLine(UiLanguage.Text("        与本 MOD 同路径    ", "        Overlapping files   ") + hits.Count + UiLanguage.Text(" 个文件", " files"));
                if (hits.Count > 0)
                {
                    details.AppendLine(key + "    " + title);
                    foreach (string path in hits) details.AppendLine("        " + path);
                    details.AppendLine();
                }
                body.AppendLine();
            };
            scan.ReadMods(modDir, pak);
            return UiLanguage.Text("加载顺序    ", "Load order    ") + order + UiLanguage.Text(" 个 MOD     /     同路径    ", " mods     /     Overlaps    ") + total + UiLanguage.Text(" 项     /     提醒    ", " files     /     Notices    ") + scan.Warnings.Count +
                UiLanguage.Text(" 项\r\n", "\r\n") + (scan.Warnings.Count == 0 ? UiLanguage.Text("未发现加载顺序或读取异常。", "No load order or archive errors found.") : String.Join("\r\n",scan.Warnings.ToArray())) +
                "\r\n\r\n" + body + scan.Log.ToString() + UiLanguage.Text("\r\n同路径文件明细\r\n\r\n", "\r\nOverlapping file details\r\n\r\n") + details;
        }

        public static bool NeedsSync(string modDir)
        {
            string pak = FindPak(modDir, "gamelogic.pak");
            if (pak == null) return false;
            var scan = new GunScan();
            scan.Inspect = delegate(string key, string dir, string title) { };
            scan.ReadMods(modDir, pak);
            if (scan.LoadOrderWarning != null || scan.Order.Count != scan.Mods + 1) return false;
            string log = Path.Combine(modDir, "mod_scan.log");
            if (!File.Exists(log)) return scan.Mods > 0 ||
                (ModInstallation.WorkshopSteamApps(modDir) != null && File.Exists(ModInstallation.UserPath(modDir, "mod_config.ini")));
            if (File.Exists(Path.Combine(modDir, "resource", "set", "stuff", "gun", ".presets"))) return true;
            // Steam can restore a new mod.info while leaving an old scan log and custom settings.
            if (File.GetLastWriteTimeUtc(Path.Combine(modDir, "mod.info")) > File.GetLastWriteTimeUtc(log)) return true;
            string marker = "ActiveMods-v2 " + string.Join("|", scan.Order.ToArray());
            foreach (string line in File.ReadLines(log))
                if (line == marker) return false;
            return true;
        }

        private static GunScan ScanInputs(string modDir, string pakPath, ModConfig cfg, bool baseOnly)
        {
            var scan = new GunScan { ScanArmor = cfg.ArmorEnabled(0) || ModInstallation.LoadConfig(modDir).ArmorEnabled(0), ScanWeather = cfg.DisableMapHaze, ReadAllies = cfg.AllyRank > 0 || cfg.AllyTanks > 0 || cfg.EnemyGarrisonScale > 1 };
            if (scan.ReadAllies)
                scan.ReadPak(Path.Combine(Path.GetDirectoryName(pakPath),"map","multi.pak"),"map/","base");
            if (scan.ScanArmor)
            {
                string vehicles = Path.Combine(Path.GetDirectoryName(pakPath), "entity", "-vehicle.pak");
                scan.ReadPak(vehicles, "entity/", "base");
            }
            scan.ReadPak(pakPath, "", "base");
            scan.ReadLooseWeather(Path.GetDirectoryName(pakPath), "base");
            scan.PreparingActivation = baseOnly;
            if (baseOnly)
                scan.Order.Add(ModInstallation.WorkshopSteamApps(modDir) == null ? new DirectoryInfo(modDir).Name : "mod_" + ModInstallation.WorkshopItem);
            else scan.ReadMods(modDir, pakPath);
            if (scan.Order.Count == 0) scan.PreparingActivation = true;
            return scan;
        }

        private static int ApplyGunConfigs(string modDir, GunScan scan, ModConfig cfg, Action<string> progress, out string summary)
        {
            progress(UiLanguage.Text("正在生成武器和视野配置…", "Generating weapon and sight settings…"));
            var history = new OutputHistory(modDir);
            ModConfig previous = ModInstallation.LoadConfig(modDir);
            ModConfig shipped = ModInstallation.WorkshopSteamApps(modDir) == null ? null :
                ModConfig.LoadIni(Path.Combine(modDir, "mod_config.ini"));
            var oldExtras = new Lazy<Dictionary<string,string>>(() => ExtraFingerprints(previous, scan));
            var shippedExtras = new Lazy<Dictionary<string,string>>(() => ExtraFingerprints(shipped, scan));
            string vision = scan.PreparingActivation ? null : BuildVision(scan, cfg);
            string visionPath = Path.Combine(modDir, "resource", "set", "vision", "vision_fields.inc");
            bool previousVision = File.Exists(visionPath);
            if (previousVision && !File.ReadAllText(visionPath, GunScan.Bytes).StartsWith("; Generated by ConquestModConfigurator - vision"))
            {
                if (vision != null) throw new IOException(UiLanguage.Text("已有自定义 vision_fields.inc，未覆盖。", "Kept existing custom vision_fields.inc."));
                previousVision = false;
            }
            string stuff = Path.Combine(modDir, "resource", "set", "stuff");
            string temp = Path.Combine(modDir, "tools", "scan-" + Guid.NewGuid().ToString("N"));
            int written = 0;
            try
            {
                written = WriteGuns(temp, cfg, scan);
                written += WriteExtra(temp, cfg, scan);
                Directory.CreateDirectory(stuff);
                // Only replace the ground entries we own. Leave other reactive files intact.
                string reactive = Path.Combine(stuff, "reactive");
                string fresh = Path.Combine(temp, "reactive");
                if (Directory.Exists(reactive))
                {
                    foreach (string file in Directory.GetFiles(reactive))
                        if (GunScan.GroundNation(Path.GetFileName(file)) == null)
                        {
                            Directory.CreateDirectory(fresh);
                            File.Copy(file, Path.Combine(fresh, Path.GetFileName(file)));
                        }
                    if (Directory.GetDirectories(reactive).Length != 0)
                        throw new IOException(UiLanguage.Text("reactive 下存在自定义子目录，已保留原文件。", "Preserved custom folders under reactive."));
                }
                // Preserve files outside the configurator's previous output list.
                string manifest = Path.Combine(modDir, "tools", "extra-files.txt");
                var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(manifest)) owned.UnionWith(File.ReadAllLines(manifest));
                var generated = new List<string>();
                foreach (string folder in new[] { "rifle", "pistol", "smg", "mgun", "mortar", "bazooka" })
                {
                    string next = Path.Combine(temp, folder), live = Path.Combine(stuff, folder);
                    if (Directory.Exists(next))
                        foreach (string path in Directory.GetFiles(next, "*", SearchOption.AllDirectories))
                            generated.Add(path.Substring(temp.Length + 1));
                    if (!Directory.Exists(live)) continue;
                    foreach (string file in Directory.GetFiles(live, "*", SearchOption.AllDirectories))
                    {
                        string rel = file.Substring(stuff.Length + 1);
                        string copy = Path.Combine(temp, rel);
                        if (history.Generated("extra/" + rel, file, owned.Contains(rel),
                            () => {
                                string actual = Fingerprint(File.ReadAllBytes(file)), expected;
                                return (oldExtras.Value.TryGetValue(rel, out expected) && actual == expected) ||
                                       (shippedExtras.Value.TryGetValue(rel, out expected) && actual == expected);
                            })) continue;
                        if (File.Exists(copy))
                        {
                            generated.RemoveAll(id => id.Equals(rel, StringComparison.OrdinalIgnoreCase));
                            written--;
                        }
                        KeepCustom(scan, file, copy, rel);
                    }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(manifest));
                var undo = new Stack<Action>();
                try
                {
                    foreach (string folder in new[] { "gun", "reactive", "rifle", "pistol", "smg", "mgun", "mortar", "bazooka" })
                    {
                        string live = Path.Combine(stuff, folder);
                        string next = Path.Combine(temp, folder);
                        string old = temp + "-" + folder;
                        if (Directory.Exists(live))
                        {
                            Directory.Move(live, old);
                            undo.Push(delegate { Directory.Move(old, live); });
                        }
                        if (Directory.Exists(next))
                        {
                            Directory.Move(next, live);
                            undo.Push(delegate { Directory.Move(live, next); });
                        }
                    }
                    if (previousVision || vision != null)
                    {
                        Directory.CreateDirectory(temp);
                        string saved = Path.Combine(temp, "previous.inc");
                        if (previousVision)
                        {
                            File.Move(visionPath, saved);
                            undo.Push(delegate { File.Move(saved, visionPath); });
                        }
                        if (vision != null)
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(visionPath));
                            string nextFile = Path.Combine(temp, "vision.inc");
                            File.WriteAllText(nextFile, vision, GunScan.Bytes);
                            File.Move(nextFile, visionPath);
                            undo.Push(delegate { File.Move(visionPath, nextFile); });
                        }
                    }
                    Directory.CreateDirectory(temp);
                    progress(UiLanguage.Text("正在核对并写入载具装甲…", "Checking and writing vehicle armor…"));
                    StageArmor(modDir, temp, cfg, scan, undo, history, previous, shipped);
                    foreach (string rel in generated) history.Record("extra/" + rel, Path.Combine(stuff, rel));
                    string savedList = Path.Combine(temp, "old-extra-files.txt");
                    if (File.Exists(manifest))
                    {
                        File.Move(manifest, savedList);
                        undo.Push(delegate { File.Move(savedList, manifest); });
                    }
                    undo.Push(delegate { File.Delete(manifest); });
                    File.WriteAllLines(manifest, generated, Utf8NoBom);
                    history.Save();
                }
                catch { while (undo.Count > 0) undo.Pop()(); throw; }
                foreach (string folder in new[] { "gun", "reactive", "rifle", "pistol", "smg", "mgun", "mortar", "bazooka" })
                    if (Directory.Exists(temp + "-" + folder)) Directory.Delete(temp + "-" + folder, true);
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
            summary = string.Format(UiLanguage.Text("自动扫描 {0} 个已启用 MOD，第三方覆写 {1} 个，未识别国家 {2} 个。", "Scanned {0} active mods. Third-party overrides {1}. Unknown nation {2}."), scan.Mods, scan.Changed, scan.Unknown);
            if (scan.ScanArmor || cfg.ArmorEnabled(1) || cfg.ArmorEnabled(2))
                summary += UiLanguage.Text("\r\n装甲覆写 ", "\r\nArmor overrides ") + scan.ArmorCount + UiLanguage.Text(" 个，穿深覆写 ", ", penetration overrides ") + scan.PenCount + UiLanguage.Text(" 个。", ".");
            if (scan.Skipped > 0)
                summary += UiLanguage.Text("\r\n保留自定义文件并跳过的项目数 ", "\r\nSkipped overrides to preserve custom files ") + scan.Skipped;
            scan.Log.AppendLine(summary);
            scan.Log.AppendLine(scan.PreparingActivation ? "AwaitingActivation" :
                "ActiveMods-v2 " + string.Join("|", scan.Order.ToArray()));
            foreach (string warning in scan.Warnings) scan.Log.AppendLine(UiLanguage.Text("注意 ", "Notice ") + warning);
            File.WriteAllText(Path.Combine(modDir, "mod_scan.log"), scan.Log.ToString(), Encoding.UTF8);
            if (scan.Warnings.Count > 0) summary += "\r\n" + scan.Warnings[0];
            if (scan.LoadOrderWarning != null) summary += "\r\n" + scan.LoadOrderWarning;
            summary += UiLanguage.Text("\r\n详情见 mod_scan.log", "\r\nSee mod_scan.log for details.");
            return written;
        }

        private static string Clean(string s) { return Regex.Replace(s, @"(?m);[^\r\n]*", ""); }

        private static Dictionary<string,string> Definitions(string text)
        {
            var defs = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            text = Clean(text);
            foreach (Match def in Regex.Matches(text, @"\(define\s+""([^""]+)"""))
            {
                int start = def.Index + def.Length, level = 1;
                for (int i = start; i < text.Length; i++)
                {
                    if (text[i] == '(') level++;
                    if (text[i] == ')' && --level == 0)
                    {
                        defs[def.Groups[1].Value] = text.Substring(start, i-start).Trim();
                        break;
                    }
                }
            }
            return defs;
        }

        private static string LastValue(string text, string pattern)
        {
            var list = Regex.Matches(text, pattern, RegexOptions.IgnoreCase);
            return list.Count == 0 ? "" : list[list.Count-1].Value;
        }

        private static string ExtraNation(string key, string text)
        {
            string id = Path.GetFileNameWithoutExtension(key).ToLowerInvariant();
            if (key.StartsWith("bazooka/", StringComparison.OrdinalIgnoreCase))
            {
                if (id.StartsWith("us-")) return "usaf";
                if (id.StartsWith("uk-")) return "uk";
                if (id == "type_4at") return "jap";
                if (Regex.IsMatch(id, @"^(bazooka_|recoilless_m18)")) return "usa";
                if (Regex.IsMatch(id, @"^(panzerfaust|faustpatrone|panzersc?hreck)")) return "ger";
                if (id == "piat") return "eng";
                Match code = Regex.Match(id, @"^(ger|rus|usa|uk|eng|usaf|jap|ita|fin|fra|hun|pol|frg|sov|prc|csa)[_-]");
                if (code.Success) return code.Groups[1].Value;
            }
            if (Regex.IsMatch(id, @"^(ds39_fin|mosin_m27|mosin_m39|suomi|lahti|mg31f|chauchat|maxim_m)")) return "fin";
            if (Regex.IsMatch(id, @"^(mg34|mg42|mg37t|mg131|mp40|k98|fg42|stg44|mkb42)")) return "ger";
            if (Regex.IsMatch(id, @"^(besa|welrod|hipower|de_lisle|vickers|pistol_no2|enfield_no)")) return "eng";
            if (Regex.IsMatch(id, @"^(mosin|nagant|osp30|ppsh|dshk)")) return "rus";
            if (Regex.IsMatch(id, @"^(hdm|m12_shotgun|shotgun|thompson|m1a1_carbine)")) return "usa";
            Match m = Regex.Match(text, @"(?:mortar|/|_)(ger|rus|eng|usa|fin|fra|hun|ita|jap|pol|uk|usaf|frg|sov|prc|csa)(?:/|_|\b)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : "unknown";
        }

        private static string ExtraChain(string key, GunScan scan, Dictionary<string,string> patterns, int depth)
        {
            string text;
            if (depth > 12 || !scan.Extra.TryGetValue(key, out text)) return "";
            text = Clean(text);
            var from = Regex.Match(text, @"\{from\s+""([^""]+)""", RegexOptions.IgnoreCase);
            if (!from.Success) return text;
            string parent = from.Groups[1].Value;
            if (parent.StartsWith("pattern ", StringComparison.OrdinalIgnoreCase))
            {
                if (!patterns.TryGetValue(parent.Substring(8), out parent)) return text;
            }
            else
            {
                if (parent.StartsWith("weapon ", StringComparison.OrdinalIgnoreCase)) parent = parent.Substring(7);
                parent = key.Substring(0, key.LastIndexOf('/')+1) + parent;
                if (!scan.Extra.ContainsKey(parent)) parent += ".weapon";
            }
            return text + "\n" + ExtraChain(parent, scan, patterns, depth+1);
        }

        // Valour's double launcher inherits a US weapon whose nation can have
        // different multipliers. Inline the original template before scaling it.
        private static string IndependentLauncher(string key, string text, GunScan scan, string nation)
        {
            string result = text;
            for (int depth = 0; depth < 12; depth++)
            {
                Match from = Regex.Match(result, @"^\s*\{from\s+""(?:weapon )?([^""]+)""", RegexOptions.IgnoreCase);
                if (!from.Success) return text;
                string id = from.Groups[1].Value;
                if (id.StartsWith("pattern ", StringComparison.OrdinalIgnoreCase)) return result;
                string parent = "bazooka/" + id;
                if (!parent.EndsWith(".weapon",StringComparison.OrdinalIgnoreCase)) parent += ".weapon";
                string original;
                if (!scan.Extra.TryGetValue(parent, out original)) return text;
                if (depth == 0 && ExtraNation(parent, original) == nation) return text;
                string child = result.Substring(from.Length);
                string body = Clean(original).TrimEnd();
                if (!body.EndsWith("}")) return text;
                body = body.Substring(0, body.Length-1);
                foreach (string field in new[] { "entity", "mass", "filling", "inventory", "range", "spreading", "rechargeTime" })
                    if (Regex.IsMatch(Clean(child), @"\{" + field + @"\s"))
                        body = Regex.Replace(body, @"\{" + field + @"\s+(?:[^{}]|\{[^{}]*\})*\}", "");
                result = body + child;
            }
            return text;
        }

        // Launcher files inherit a pattern, sometimes through another weapon.
        // Resolve each value child-first from the unmodified source on every apply.
        private static string LauncherOverrides(string source, string chain, Dictionary<string,string> defs,
            double range, double acc, double reload, double pen, bool zero)
        {
            const RegexOptions ic = RegexOptions.IgnoreCase;
            var add = new StringBuilder();
            Action<string,Func<Match,string>> set = (pattern, render) => {
                Match value = Regex.Match(chain, pattern, ic);
                if (!value.Success) return;
                bool found = false;
                source = Regex.Replace(source, @";[^\r\n]*|" + pattern, m => {
                    if (m.Value[0] == ';') return m.Value;
                    found = true;
                    return render(m);
                }, ic);
                if (!found) add.AppendLine("\t" + render(value) + (pattern.StartsWith(@"\{spreading") ? "}" : ""));
            };
            if (!IsNearOne(range))
            {
                set(@"\{range\s+([\d.]+)\s+([\d.]+)\s*\}", m => "{range " +
                    ScaleGameNumber(m.Groups[1].Value,range) + " " + ScaleGameNumber(m.Groups[2].Value,range) + "}");
                foreach (string field in new[] { "aimRange", "maxRange" })
                    set(@"\{" + field + @"\s+([\d.]+)\s*\}", m => "{" + field + " " +
                        ScaleGameNumber(m.Groups[1].Value,range) + "}");
            }
            if (zero || !IsNearOne(acc))
                set(@"\{spreading\s+([\d.]+)", m => "{spreading " +
                    (zero ? "0" : ScaleGameNumber(m.Groups[1].Value,1/acc)));
            if (!IsNearOne(reload) && !chain.Contains("nokeep"))
            {
                set(@"\{rechargeTime\s+([\d.]+)\s*\}|\(\s*""reload time""\s+seconds\(\s*([\d.]+)\s*\)\s*\)",
                    m => "{rechargeTime " + ScaleGameNumber(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value,1/reload) + "}");
                set(@"\(\s*""fire rate""\s+rpm\(\s*([\d.]+)\s*\)\s*\)",
                    m => "(\"fire rate\" rpm(" + ScaleGameNumber(m.Groups[1].Value,reload) + "))");
            }
            if (!IsNearOne(range) || !IsNearOne(pen))
            {
                // The shared penetration macro drops to zero just beyond base range.
                // Expand it locally so different nations never change each other's presets.
                string macro;
                if (defs.TryGetValue("penetration", out macro) && macro.Contains("%0") &&
                    Regex.IsMatch(macro, @"^\{projectileDamageTable\s*(?:\{\s*[\d.]+\s+(?:%0|[\d.]+)\s*\}\s*)+\}$", ic))
                    source = Regex.Replace(source, @";[^\r\n]*|\(\s*""penetration""\s+args\s+([\d.]+)\s*\)",
                        m => m.Groups[1].Success ? macro.Replace("%0", m.Groups[1].Value) : m.Value, ic);
                source = Regex.Replace(source, @";[^\r\n]*|\{projectileDamageTable\b(?:[^{}]|\{[^{}]*\})*\}", block =>
                    block.Value[0] == ';' ? block.Value : Regex.Replace(block.Value, @";[^\r\n]*|\{\s*([\d.]+)\s+([\d.]+)\s*\}", m =>
                    m.Value[0] == ';' ? m.Value : "{" + ScaleGameNumber(m.Groups[1].Value, range) +
                    " " + ScaleGameNumber(m.Groups[2].Value, pen) + "}"), ic);
            }
            if (add.Length == 0) return source;
            var close = Regex.Matches(source, @"(?m)^[^;\r\n]*\}");
            if (close.Count == 0) return source;
            var last = close[close.Count-1];
            return source.Insert(last.Index + last.Length - 1, "\r\n" + add);
        }

        private static string ExtraOverrides(string text, Dictionary<string,string> defs, double range, double acc, double reload, bool zero)
        {
            // Child first for nation detection, parent first for setting precedence.
            string[] chain = Regex.Split(text, @"(?=\{from\s+"")");
            Array.Reverse(chain);
            text = string.Join("\n", chain);
            for (int i=0; i<3; i++)
            {
                string expanded = Regex.Replace(text, @"\(\s*""([\w ]+)""\s*\)", delegate(Match m) {
                    string body;
                    return defs.TryGetValue(m.Groups[1].Value, out body) && !body.Contains("%") ? body : m.Value;
                });
                if (expanded == text) break;
                text = expanded;
            }
            var result = new StringBuilder();
            if (!IsNearOne(range))
            {
                string pair = LastValue(text, @"\{range\s+[\d.]+\s+[\d.]+\s*\}");
                if (pair.Length > 0)
                    result.AppendLine(Regex.Replace(pair, @"\d+(?:\.\d+)?", m => ScaleGameNumber(m.Value, range)));
                foreach (string field in new[] { "aimRange", "maxRange" })
                {
                    string value = LastValue(text, @"\{" + field + @"\s+[\d.]+\s*\}");
                    if (value.Length > 0) result.AppendLine(Regex.Replace(value, @"\d+(?:\.\d+)?", m => ScaleGameNumber(m.Value, range)));
                }
            }
            if (!IsNearOne(reload))
            {
                string value = LastValue(text, @"\{rechargeTime\s+[\d.]+\s*\}|\(\s*""reload time""\s+seconds\(\s*[\d.]+\s*\)\s*\)");
                if (value.Length > 0)
                    result.AppendLine("{rechargeTime " + ScaleGameNumber(Regex.Match(value, @"\d+(?:\.\d+)?").Value, 1/reload) + "}");
            }
            if (zero || !IsNearOne(acc) || !IsNearOne(range))
            {
                string call = LastValue(text, @"\(\s*""\w+_range""\s+(?:\w+\([\d.]+\)\s*)+\)");
                string curve;
                if (call != "" && defs.TryGetValue(Regex.Match(call, @"""\w+_range""").Value.Trim('"'), out curve))
                {
                    foreach (Match arg in Regex.Matches(call, @"(\w+)\(([\d.]+)\)"))
                        curve = curve.Replace("%" + arg.Groups[1].Value, arg.Groups[2].Value);
                    for (int i=0;i<3;i++)
                        curve = Regex.Replace(curve, @"\(\*\s+([\d.]+)\s+([\d.]+)\)", m =>
                            ScaleGameNumber(m.Groups[1].Value, double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)));
                    if (!curve.Contains("%")) text += "\n" + curve;
                }
                string table = LastValue(text, @"\{radiusTable\s*(?:\{\s*[\d.]+\s+[\d.]+\s*\}\s*)+\}");
                if (table != "")
                    result.AppendLine("{spreading " + Regex.Replace(table, @"\{\s*([\d.]+)\s+([\d.]+)\s*\}", m =>
                        "{" + ScaleGameNumber(m.Groups[1].Value, range) + " " + ScaleGameNumber(m.Groups[2].Value, zero ? 0 : 1/acc) + "}") + "}");
            }
            return result.ToString();
        }

        private static Dictionary<string,string> ExtraFingerprints(ModConfig cfg, GunScan scan)
        {
            var hashes = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if (cfg != null) WriteExtra(null, cfg, scan, hashes);
            return hashes;
        }

        private static int WriteExtra(string temp, ModConfig cfg, GunScan scan, Dictionary<string,string> hashes = null)
        {
            int written = 0;
            var patterns = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var sets = new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
            string inc;
            scan.Extra.TryGetValue("accuracy.inc", out inc);
            foreach (string path in scan.Extra.Keys)
            {
                if (path.EndsWith(".pattern")) patterns[Path.GetFileNameWithoutExtension(path)] = path;
                if (path.EndsWith("/.presets")) sets[path.Substring(0,path.LastIndexOf('/'))] = Definitions((inc ?? "") + "\n" + scan.Extra[path]);
            }
            foreach (var item in scan.Extra)
            {
                string key = item.Key, name = Path.GetFileName(key);
                if (key == "accuracy.inc" || name.StartsWith(".") || name.EndsWith(".pattern") ||
                    Regex.IsMatch(name, @"^(flare|leuchtpistole|osp30_signal)|\.(bak|txt|inc)$", RegexOptions.IgnoreCase)) continue;
                string folder = key.Substring(0,key.LastIndexOf('/'));
                int group = folder == "rifle/sniper" ? 1 : folder == "smg" ? 2 : folder == "pistol" ? 3 :
                    folder == "mgun" ? 4 : folder == "mortar" ? 5 : folder == "bazooka" ? 6 : 0;
                if (group == 6 && !name.EndsWith(".weapon", StringComparison.OrdinalIgnoreCase)) continue;
                string chain = ExtraChain(key, scan, patterns, 0);
                if (!chain.Contains("{from") || chain.Contains("\"airborne_mg\"") || chain.Contains("\"flare_pistol\"")) continue;
                string nation = ExtraNation(key, chain);
                double range = cfg.ExtraScale(group,0,nation), acc = cfg.ExtraScale(group,1,nation), reload = cfg.ExtraScale(group,2,nation);
                bool zero = group == 6 ? cfg.LauncherSpreadMode == 2 ||
                    (cfg.LauncherSpreadMode == 1 && ModConfig.Includes(cfg.PlayerNation, nation)) : cfg.NoSpread(nation);
                double pen = group == 6 ? cfg.Scale(cfg.ByNation[21], nation, cfg.Own[21], cfg.Other[21]) : 1;
                string output = item.Value;
                if (group == 6 && (cfg.LauncherSpreadMode == 1 || Array.IndexOf(cfg.ByNation,true,18,4) >= 0))
                    output = IndependentLauncher(key, output, scan, nation);
                if (output == item.Value && !zero && IsNearOne(pen) && IsNearOne(range) && IsNearOne(acc) && IsNearOne(reload))
                {
                    if (hashes == null && nation == "unknown" && Array.IndexOf(cfg.ByNation, true, group*3, group == 6 ? 4 : 3) >= 0)
                        scan.Log.AppendLine(key + UiLanguage.Text(" 国家未知，保留原值", " Unknown nation. Kept base settings."));
                    continue;
                }
                Dictionary<string,string> defs;
                if (!sets.TryGetValue(folder, out defs)) defs = Definitions(inc ?? "");
                if (group == 6)
                    output = LauncherOverrides(output, chain, defs, range, acc, reload, pen, zero);
                else if (group == 5)
                {
                    output = Regex.Replace(output, @"(?m)^[ \t]*\(\s*""(\w+_mortar_range)""\s*\)", delegate(Match m) {
                        string body;
                        return defs.TryGetValue(m.Groups[1].Value, out body) ? body : m.Value;
                    });
                    output = TransformGunText(output, range, acc, reload, null, true, zero);
                    // Keep the game's interval nonempty at the lowest multiplier.
                    if (range < 1)
                    {
                        var max = Regex.Match(output, @"\{maxRange\s+([\d.]+)\s*\}", RegexOptions.IgnoreCase);
                        if (max.Success)
                        {
                            double limit = double.Parse(max.Groups[1].Value, CultureInfo.InvariantCulture);
                            output = Regex.Replace(output, @"\{minRange\s+([\d.]+)\s*\}", m =>
                                double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) < limit ? m.Value :
                                "{minRange " + ScaleGameNumber(m.Groups[1].Value, range) + "}", RegexOptions.IgnoreCase);
                        }
                    }
                }
                else
                {
                    string changes = ExtraOverrides(chain, defs, range, acc, reload, zero);
                    var close = Regex.Matches(output, @"(?m)^[^;\r\n]*\}");
                    if (changes.Length > 0 && close.Count > 0)
                    {
                        var last = close[close.Count-1];
                        output = output.Insert(last.Index + last.Length - 1, "\r\n" + changes);
                    }
                }

                bool changed = output != item.Value;
                if (hashes != null)
                {
                    if (changed) hashes[key.Replace('/', '\\')] = Fingerprint(GunScan.Bytes.GetBytes(output));
                    continue;
                }
                scan.Log.AppendLine(key + " " + nation + UiLanguage.Text(" 射程 x", " range x") + range + (zero ? UiLanguage.Text(" 散布归零", " no spread") : UiLanguage.Text(" 精度 x", " accuracy x") + acc) + UiLanguage.Text(" 装填 x", " reload x") + reload + (group == 6 ? UiLanguage.Text(" 穿深 x", " pen x") + pen : "") + (changed ? UiLanguage.Text(" 已写入", " written") : UiLanguage.Text(" 未识别或继承", " unrecognized or inherited")));
                if (!changed) continue;
                string dst = Path.Combine(temp,key);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.WriteAllText(dst,output,GunScan.Bytes);
                if (scan.Sources[key] != "base") scan.Changed++;
                written++;
            }
            if (hashes == null) scan.Log.AppendLine(UiLanguage.Text("枪支、迫击炮与火箭筒覆写 ", "Small arms, mortar and launcher overrides ") + written);
            return written;
        }

        private static int WriteGuns(string gunDir, ModConfig cfg, GunScan scan)
        {

            bool rangeChanged = !IsNearOne(cfg.PlayerTankRange) || (cfg.SplitTankRange && !IsNearOne(cfg.EnemyTankRange)) ||
                                !IsNearOne(cfg.PlayerArtyRange) || (cfg.SplitArtyRange && !IsNearOne(cfg.EnemyArtyRange));
            bool anyChange = cfg.ArmorEnabled(1) || cfg.ArmorEnabled(2) || cfg.NoSpreadMode != 0 || rangeChanged ||
                !IsNearOne(cfg.PlayerTankAcc) || (cfg.SplitTankAcc && !IsNearOne(cfg.EnemyTankAcc)) ||
                !IsNearOne(cfg.PlayerTankReload) || (cfg.SplitTankReload && !IsNearOne(cfg.EnemyTankReload)) ||
                !IsNearOne(cfg.PlayerArtyAcc) || (cfg.SplitArtyAcc && !IsNearOne(cfg.EnemyArtyAcc)) ||
                !IsNearOne(cfg.PlayerArtyReload) || (cfg.SplitArtyReload && !IsNearOne(cfg.EnemyArtyReload));
            if (!anyChange) return 0;

            string root = gunDir;
            gunDir = Path.Combine(root, "gun");
            Directory.CreateDirectory(gunDir);

            var rawGuns = scan.Files;
            // Use unambiguous mounts from the same mod. Shared guns retain their original rules.
            var owners = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var superTank = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var vehicle in scan.Vehicles)
            {
                string source = scan.VehicleSource[vehicle.Key];
                if (source == "base") continue;
                string nation = VehicleNation(vehicle.Key);
                if (nation == "unknown") continue;
                string body = Regex.Replace(vehicle.Value, @";[^\r\n]*", "");
                foreach (Match mount in Regex.Matches(body, @"\{weapon\s+""([^""]+)""", RegexOptions.IgnoreCase))
                {
                    string id = mount.Groups[1].Value, origin, previous;
                    if (!scan.Sources.TryGetValue(id, out origin) || origin != source) continue;
                    owners[id] = owners.TryGetValue(id, out previous) && previous != nation ? "" : nation;
                    if (vehicle.Key.IndexOf("/tank_super/", StringComparison.OrdinalIgnoreCase) >= 0)
                        superTank.Add(id);
                }
            }
            string presetsContent;
            rawGuns.TryGetValue(".presets", out presetsContent);
            rawGuns.Remove(".presets");
            // Never shadow another pack's gun.pattern dependencies with a global .presets.
            var penetration = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if (presetsContent != null && rangeChanged)
                foreach (var def in Definitions(presetsContent))
                    if (Regex.IsMatch(def.Key, @"^penetration_(short|medium|long)$"))
                    {
                        string patched = PatchPenetrationPresets(def.Value);
                        if (patched != def.Value) penetration[def.Key] = patched;
                    }

            var parentMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var directNation = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var directType = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var kv in rawGuns)
            {
                string name = kv.Key;
                string txt = kv.Value;

                Match fm = Regex.Match(txt, @"\{from\s+""([^""]+)""");
                if (fm.Success)
                {
                    string parent = fm.Groups[1].Value;
                    if (!parent.Equals("pattern gun", StringComparison.OrdinalIgnoreCase))
                    {
                        parentMap[name] = parent;
                    }
                }

                string owner;
                bool mounted = owners.TryGetValue(name, out owner) && owner.Length > 0;
                bool heavy = mounted && superTank.Contains(name);
                string nat = mounted ? owner : DetectDirectNation(name, txt);
                if (nat != null) directNation[name] = nat;

                string tp = heavy ? "tank" : DetectDirectType(txt);
                if (tp != null) directType[name] = tp;
            }

            int written = 0;
            foreach (var kv in rawGuns)
            {
                string name = kv.Key;
                string txt = kv.Value;

                bool ground = name.StartsWith("reactive/", StringComparison.OrdinalIgnoreCase);
                string nation = ground ? GunScan.GroundNation(Path.GetFileName(name)) : ResolveInherited(name, directNation, parentMap) ?? "unknown";
                string gunType = ground ? "artillery" : ResolveInherited(name, directType, parentMap) ?? "tank";

                bool arty = gunType == "artillery";
                double rangeScale = arty
                    ? cfg.Scale(cfg.SplitArtyRange, nation, cfg.PlayerArtyRange, cfg.EnemyArtyRange)
                    : cfg.Scale(cfg.SplitTankRange, nation, cfg.PlayerTankRange, cfg.EnemyTankRange);
                double accScale = arty
                    ? cfg.Scale(cfg.SplitArtyAcc, nation, cfg.PlayerArtyAcc, cfg.EnemyArtyAcc)
                    : cfg.Scale(cfg.SplitTankAcc, nation, cfg.PlayerTankAcc, cfg.EnemyTankAcc);
                double reloadScale = arty
                    ? cfg.Scale(cfg.SplitArtyReload, nation, cfg.PlayerArtyReload, cfg.EnemyArtyReload)
                    : cfg.Scale(cfg.SplitTankReload, nation, cfg.PlayerTankReload, cfg.EnemyTankReload);

                bool zero = cfg.NoSpread(nation);
                double pen = ground ? 1 : cfg.ArmorFactor(arty ? 2 : 1, nation);
                bool third = scan.Sources[name] != "base";
                if (third && nation == "unknown") scan.Unknown++;
                if (third || ground || zero) scan.Log.AppendLine(scan.Sources[name] + "  " + name + "  " + nation + "  " + gunType +
                    UiLanguage.Text("  射程 x", "  range x") + rangeScale + (zero ? UiLanguage.Text("  散布归零", "  no spread") : UiLanguage.Text("  精度 x", "  accuracy x") + accScale) + UiLanguage.Text("  装填速度 x", "  reload x") + reloadScale + (parentMap.ContainsKey(name) ? UiLanguage.Text("  继承 ", "  inherits ") + parentMap[name] : ""));
                if (!zero && IsNearOne(pen) && IsNearOne(rangeScale) && IsNearOne(accScale) && IsNearOne(reloadScale))
                {
                    if (third || ground) scan.Log.AppendLine(UiLanguage.Text("  保持原值", "  unchanged"));
                    continue;
                }

                string modified = TransformGunText(txt, rangeScale, accScale, reloadScale, presetsContent, ground, zero);
                if (!IsNearOne(pen))
                {
                    string adjusted = AdjustData(modified, pen, false);
                    if (adjusted != modified)
                    {
                        scan.PenCount++;
                        scan.Log.AppendLine(UiLanguage.Text("穿深 x", "Penetration x") + pen + " " + gunType + " " + nation + " " + name);
                        modified = adjusted;
                    }
                    else scan.Log.AppendLine(UiLanguage.Text("无独立穿深表或继承 ", "No independent penetration values or uses inherited data ") + name);
                }
                if (!ground && !IsNearOne(rangeScale) && penetration.Count != 0)
                    modified = InlinePenetration(modified, penetration);
                if (!modified.Equals(txt, StringComparison.Ordinal))
                {
                    string output = Path.Combine(ground ? root : gunDir, name);
                    Directory.CreateDirectory(Path.GetDirectoryName(output));
                    File.WriteAllText(output, modified, GunScan.Bytes);
                    if (third) scan.Changed++;
                    if (third || ground) scan.Log.AppendLine(UiLanguage.Text("  已写入", "  written"));
                    written++;
                }
                else if (third || ground) scan.Log.AppendLine(UiLanguage.Text("  未改写，可能继承父配置或使用自定义格式", "  unchanged. May use inherited or custom data."));
            }

            return written;
        }

        private static string InlinePenetration(string text, Dictionary<string,string> definitions)
        {
            // Substitute after range and penetration scaling. Keep unsupported macro calls intact.
            return Regex.Replace(text, @";[^\r\n]*|\(\s*""(penetration_(?:short|medium|long))""((?:\s+\w+\s*\([^();]*\))+)\s*\)", m => {
                string body;
                if (m.Value[0] == ';' || !definitions.TryGetValue(m.Groups[1].Value, out body)) return m.Value;
                var args = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match arg in Regex.Matches(m.Groups[2].Value, @"(\w+)\s*\(([^()]*)\)"))
                    args[arg.Groups[1].Value] = arg.Groups[2].Value.Trim();
                string result = Regex.Replace(body, @"%(\w+)", token => {
                    string value;
                    return args.TryGetValue(token.Groups[1].Value, out value) && value.Length != 0 ? value : token.Value;
                });
                return result.Contains("%") ? m.Value : result;
            }, RegexOptions.IgnoreCase);
        }

        private static string PatchPenetrationPresets(string presets)
        {
            presets = Regex.Replace(
                presets,
                @"\{%range\s+\(\+\s+\(\*\s+\(/\s+\(-\s+250\s+%range\)\s+\(-\s+250\s+200\)\)\s+\(-\s+%d\s+%e\)\)\s+%e\)\}",
                "{%range %e}");
            presets = Regex.Replace(
                presets,
                @"\{%range\s+\(\+\s+\(\*\s+\(/\s+\(-\s+205\s+%range\)\s+\(-\s+205\s+155\)\)\s+\(-\s+%c\s+%d\)\)\s+%d\)\}",
                "{%range %d}");
            presets = Regex.Replace(
                presets,
                @"\{%range\s+\(\+\s+\(\*\s+\(/\s+\(-\s+155\s+%range\)\s+\(-\s+155\s+100\)\)\s+\(-\s+%b\s+%c\)\)\s+%c\)\}",
                "{%range %c}");
            return presets;
        }

        private static string DetectDirectNation(string name, string txt)
        {
            Match prefix = Regex.Match(name, @"^(uk|usaf|fra|ita|pol|jap|hun|frg|sov|prc|csa)[_-]", RegexOptions.IgnoreCase);
            if (prefix.Success) return prefix.Groups[1].Value.ToLowerInvariant();
            Match m = Regex.Match(txt, @"bullet(ger|rus|usa|eng|fin|frg|sov|prc|csa)_", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value.ToLowerInvariant();

            Match m2 = Regex.Match(txt, @"bullet_\d+_(ger|rus|usa|eng|fin|frg|sov|prc|csa)", RegexOptions.IgnoreCase);
            if (m2.Success) return m2.Groups[1].Value.ToLowerInvariant();

            string lower = name.ToLowerInvariant();
            if (Regex.IsMatch(lower, @"(kwk|pak|flak|lefh|sfh|stuh|sig33|bk\d|mg131|mg151|ger)")) return "ger";
            if (Regex.IsMatch(lower, @"(zis|d25|d10|d5t|f34|f32|bs3|m30|ml20|a19|b4|kt28|l11|20k|rus)")) return "rus";
            if (Regex.IsMatch(lower, @"(qf|bl\d|oqf|besa|polsten|eng)")) return "eng";
            if (Regex.IsMatch(lower, @"(krh|psvh|h18|k34|k13|fin)")) return "fin";
            if (Regex.IsMatch(lower, @"(_m1|_m2|_m3|_m5|_m6|_m7|longtom|usa)")) return "usa";
            return null;
        }

        private static string DetectDirectType(string txt)
        {
            if (Regex.IsMatch(txt, @"\(\s*""(accuracy_indirect|medium_artillery|heavy_artillery|super_heavy_artillery|range_\d+_howitzer)"""))
                return "artillery";
            if (Regex.IsMatch(txt, @"\(\s*""(accuracy_direct|accuracy_direct_arrowhead|accuracy_direct_auto|accuracy_spg|range_\d+|range_autocannon_[\d-]+)"""))
                return "tank";
            return null;
        }

        private static string ResolveInherited(string name, Dictionary<string, string> directMap, Dictionary<string, string> parentMap)
        {
            string cur = name;
            for (int depth = 0; depth < 8; depth++)
            {
                string val;
                if (directMap.TryGetValue(cur, out val)) return val;
                string parent;
                if (!parentMap.TryGetValue(cur, out parent)) break;
                cur = parent;
            }
            return null;
        }

        private static string ScaleGameNumber(string value, double factor)
        {
            if (IsNearOne(factor)) return value;
            return (double.Parse(value, CultureInfo.InvariantCulture) * factor).ToString("0.######", CultureInfo.InvariantCulture);
        }

        // Expand only the active gun's indirect-fire presets. Never change a shared
        // definition: the opposing side may use the same preset at a different range.
        private static string ScaleIndirectArc(string gun, string presets, double scale)
        {
            if (scale <= 1 || String.IsNullOrEmpty(presets)) return gun;
            const string arc = @"\(\s*""(artillery_firing_arc|curved_firing_arc)""\s*\)";
            const string battery = @"\(\s*""((?:medium|heavy|super_heavy)_artillery)""\s*\)";
            const string gravity = @"(\{gravity\s+)(\d+(?:\.\d+)?)(?=\s*\})";
            const RegexOptions ic = RegexOptions.IgnoreCase;
            if (!Regex.IsMatch(gun, arc + "|" + battery, ic)) return gun;

            string clean = Regex.Replace(presets, @";[^\r\n]*", "");
            MatchEvaluator expand = call => {
                string name = Regex.Escape(call.Groups[1].Value);
                Match def = Regex.Match(clean, @"(?ims)^[ \t]*\(define\s+""" + name +
                    @"""[ \t]*\r?\n(.*?)^\)[ \t]*\r?$");
                if (!def.Success) return call.Value;
                string body = def.Groups[1].Value.Trim();
                if (body.Contains("%") || body.Contains("(define") ||
                    !(Regex.IsMatch(body, arc, ic) || Regex.IsMatch(body, gravity, ic))) return call.Value;
                return body;
            };
            string expanded = Regex.Replace(gun, battery, expand, ic);
            expanded = Regex.Replace(expanded, arc, expand, ic);
            if (!Regex.IsMatch(expanded, gravity, ic)) return gun;
            // Also scale explicit gravity overrides, e.g. StuH 42 and special shells.
            expanded = Regex.Replace(expanded, gravity,
                m => m.Groups[1].Value + ScaleGameNumber(m.Groups[2].Value, 1.0 / scale), ic);
            return Regex.Replace(expanded, @"(\{unlimitedRangeTPC\s+)0(?=\s*\})", "${1}1", ic);
        }

        private static string TransformGunText(string txt, double rangeScale, double accScale, double reloadScale, string presets, bool ground, bool zero)
        {
            // Keep disabled preset calls disabled when expanding into multiple lines.
            var comments = new List<string>();
            string result = Regex.Replace(txt, @";[^\r\n]*", delegate(Match comment)
            {
                comments.Add(comment.Value);
                return "\0" + (comments.Count - 1).ToString(CultureInfo.InvariantCulture) + "\0";
            });

            if (ground || zero || !IsNearOne(accScale))
            {
                // Literal dispersion tables also occur in gun files. Only reactive distances scale here.
                if (ground && !IsNearOne(rangeScale))
                    result = Regex.Replace(result, @"(\{(?:aimRange|maxRange)\s+)(\d+(?:\.\d+)?)(?=\s*\})",
                        m => m.Groups[1].Value + ScaleGameNumber(m.Groups[2].Value, rangeScale), RegexOptions.IgnoreCase);
                if (zero || !IsNearOne(rangeScale) || !IsNearOne(accScale))
                    result = Regex.Replace(result, @"\{radiusTable\s*(?:[^{}]|\{[^{}]*\})*\}", table =>
                        Regex.Replace(table.Value, @"\{(\d+(?:\.\d+)?)\s+(\d+(?:\.\d+)?)\}", row =>
                            "{" + ScaleGameNumber(row.Groups[1].Value, ground ? rangeScale : 1.0) + " " +
                            ScaleGameNumber(row.Groups[2].Value, zero ? 0 : 1 / accScale) + "}"));
                if (zero || !IsNearOne(accScale))
                    result = Regex.Replace(result, @"(\{spreading\s+)(\d+(?:\.\d+)?)\b",
                        m => m.Groups[1].Value + ScaleGameNumber(m.Groups[2].Value, zero ? 0 : 1 / accScale));
            }

            if (!IsNearOne(rangeScale))
            {
                // Inline the original autocannon preset per file so faction overrides stay independent.
                result = Regex.Replace(result, @"\(\s*""(range_autocannon_[\d-]+)""\s*\)", delegate(Match call)
                {
                    string key = call.Groups[1].Value;
                    Match def = Regex.Match(presets ?? "", @"(?ms)^\(define\s+""" + Regex.Escape(key) + @"""[ \t]*\r?\n(.*?)^\)");
                    if (!def.Success) throw new InvalidDataException(UiLanguage.Text("无法读取原版射程预设 ", "Could not read base range preset ") + key);
                    return def.Groups[1].Value.Trim();
                });

                // 1. Scale existing direct {range X Y} FIRST so newly expanded macros below are not scaled twice
                result = Regex.Replace(result, @"(\{range\s+)(\d+(?:\.\d+)?)(\s+)(\d+(?:\.\d+)?)(\s*\})", delegate(Match m)
                {
                    double r1 = Math.Max(10, Math.Round(double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * rangeScale));
                    double r2 = Math.Max(10, Math.Round(double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) * rangeScale));
                    return string.Format(CultureInfo.InvariantCulture, "{0}{1:0}{2}{3:0}{4}", m.Groups[1].Value, r1, m.Groups[3].Value, r2, m.Groups[5].Value);
                });

                // 2. Expand ("range_XXX")
                result = Regex.Replace(result, @"\(\s*""range_(\d+)""\s*\)", delegate(Match m)
                {
                    int r = (int)Math.Max(10, Math.Round(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * rangeScale));
                    return string.Format(CultureInfo.InvariantCulture, "(\"standard_firing_arc\")\r\n\t{{range {0} {0}}}\r\n\t(\"direct_settings\")", r);
                });

                // 3. Expand ("range_XXX_howitzer")
                result = Regex.Replace(result, @"\(\s*""range_(\d+)_howitzer""\s*\)", delegate(Match m)
                {
                    int r = (int)Math.Max(10, Math.Round(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * rangeScale));
                    return string.Format(CultureInfo.InvariantCulture, "(\"curved_firing_arc\")\r\n\t{{range {0} {0}}}\r\n\t(\"indirect_settings\")", r);
                });

                // 4. Scale range(N), range_ap(N), range_he(N), range_heat(N)
                result = Regex.Replace(result, @"\b(range|range_ap|range_he|range_heat)\(\s*(\d+(?:\.\d+)?)\s*\)", delegate(Match m)
                {
                    double r = Math.Max(10, Math.Round(double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * rangeScale));
                    return string.Format(CultureInfo.InvariantCulture, "{0}({1:0})", m.Groups[1].Value, r);
                });
            }

            // Reload speed is reciprocal to duration. Leave burst cadence and zero sentinels alone.
            if (!IsNearOne(reloadScale))
            {
                result = Regex.Replace(result,
                    @"(\(\s*""reload time""\s+seconds\s*\(\s*|\{rechargeTime\s+)(\d+(?:\.\d+)?|\.\d+)(?=\s*[)}])",
                    delegate(Match m)
                    {
                        double seconds = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                        if (seconds <= 0) return m.Value;
                        return m.Groups[1].Value + Math.Max(0.000001, seconds / reloadScale).ToString("0.######", CultureInfo.InvariantCulture);
                    }, RegexOptions.IgnoreCase);
            }

            if (zero || !IsNearOne(accScale))
            {
                result = Regex.Replace(result, @"\b(r1|r2|rmax)\(\s*(\d+(?:\.\d+)?)\s*\)", delegate(Match m)
                {
                    double orig = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    if (zero || accScale > 5)
                        return m.Groups[1].Value + "(" + ScaleGameNumber(m.Groups[2].Value, zero ? 0 : 1 / accScale) + ")";
                    double scaled = Math.Max(0.05, orig / accScale);
                    return string.Format(CultureInfo.InvariantCulture, "{0}({1:0.00})", m.Groups[1].Value, scaled);
                });
            }

            if (!ground) result = ScaleIndirectArc(result, presets, rangeScale);
            return Regex.Replace(result, @"\x00(\d+)\x00", delegate(Match token)
            {
                return comments[int.Parse(token.Groups[1].Value, CultureInfo.InvariantCulture)];
            });
        }

        // Use the stock progression below level 9. Keep the MP and normal XP curves separate.
        private static string LevelThresholds(string source, int cap)
        {
            int count = 0;
            string result = Regex.Replace(source, @"(?m)^([ \t]*)\(""vet_mp""\s+args\s+((?:-?\d+\s+){7}(-?\d+))\)[ \t]*\r?$", m =>
            {
                count++;
                int previous = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                var lines = new StringBuilder(m.Value.TrimEnd('\r'));
                foreach (bool mp in new[] { false, true })
                {
                    string indent = m.Groups[1].Value;
                    lines.Append("\r\n" + indent + (mp ? "(mod \"mp\"" : "(mod not \"mp\""));
                    for (int level = 9; level <= cap; level++)
                    {
                        int xp = (previous + (level - 8) * 10) * (mp ? 1 : 2);
                        lines.Append("\r\n" + indent + "\t{\"lvl_" + level + "\" " + xp + "}");
                    }
                    lines.Append("\r\n" + indent + ")");
                }
                return lines.ToString();
            });
            if (count != 9) throw new InvalidDataException(UiLanguage.Text("人员经验表格式不匹配，保留原配置。", "Unsupported personnel XP table. Kept base settings."));
            return result;
        }

        private static string LevelBonuses(string source, int cap)
        {
            Match last = Regex.Match(source, @"\{""lvl_8""\s+from\s+veterancy\s*(?:[^{}]|\{[^{}]*\})*\}");
            if (!last.Success) throw new InvalidDataException(UiLanguage.Text("找不到原版 8 级人员属性。", "Could not find base level 8 attributes."));
            var result = new StringBuilder(source.TrimEnd());
            for (int level = 9; level <= cap; level++)
            {
                string block = last.Value.Replace("\"lvl_8\"", "\"lvl_" + level + "\"");
                block = Regex.Replace(block, @"(\{""(?:health|stamina)""\s+)([\d.]+)", m =>
                    m.Groups[1].Value + (decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) +
                    (level - 8) * 0.05m).ToString("0.00", CultureInfo.InvariantCulture));
                result.Append("\r\n\r\n" + block);
            }
            return result.AppendLine().ToString();
        }

        // Numeric overlays for the scene and campaign interfaces.
        private static byte[] RankBadge(int level, int width, int height, int left, int top, int w, int h, bool png = false)
        {
            using (var bmp = new Bitmap(width, height))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Arial", h - 1, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var ms = new MemoryStream())
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                g.FillRectangle(Brushes.Goldenrod, left, top, w, h);
                g.FillRectangle(Brushes.Black, left + 1, top + 1, w - 2, h - 2);
                g.DrawString(level.ToString(CultureInfo.InvariantCulture), font, Brushes.Gold,
                    new RectangleF(left-1,top-1,w+2,h+2),fmt);
                if (png)
                {
                    bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                    return ms.ToArray();
                }
                byte[] header = new byte[18];
                header[2]=2; header[12]=(byte)width; header[14]=(byte)height; header[16]=32; header[17]=40;
                ms.Write(header,0,18);
                for (int y=0;y<height;y++)
                    for (int x=0;x<width;x++)
                    {
                        Color pixel = bmp.GetPixel(x,y);
                        ms.WriteByte(pixel.B); ms.WriteByte(pixel.G); ms.WriteByte(pixel.R); ms.WriteByte(pixel.A);
                    }
                return ms.ToArray();
            }
        }

        private static void ApplyLevels(string modDir, string pak, int cap)
        {
            string manifest = Path.Combine(modDir, "tools", "veterancy-files.txt");
            if (cap == 8 && !File.Exists(manifest)) return;
            const string levels = "set/ability/veterancy.set";
            const string perks = "set/breed/presets/perks/veterancy.inc";
            var outputs = new Dictionary<string,byte[]>();
            if (cap > 8)
            {
                using (ZipArchive zip = ZipFile.OpenRead(pak))
                {
                    foreach (string name in new[] { levels, perks })
                    {
                        var entry = zip.GetEntry(name);
                        if (entry == null) throw new InvalidDataException(UiLanguage.Text("游戏资源缺少 ", "Game resource missing ") + name);
                        using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
                        {
                            string src = reader.ReadToEnd().Replace("\r\r\n","\r\n");
                            outputs[name] = Utf8NoBom.GetBytes(name == levels ? LevelBonuses(src,cap) : LevelThresholds(src,cap));
                        }
                    }
                }
                for (int level=9;level<=cap;level++)
                {
                    string scene = "interface/scene/";
                    outputs["interface/pages/main/dynamic_campaign/icon_rank"+level+".tga"] = RankBadge(level,41,28,1,4,39,20);
                    outputs[scene+"portrait_squad/rank"+level+".png"] = RankBadge(level,128,164,7,93,40,20,true);
                    string badge = "icon_veterancy_" + level;
                    outputs[scene+"crew_view/veterancy"+level+".tga"] = RankBadge(level,30,30,1,6,28,18);
                    outputs[scene+"squad/"+badge+".tga"] = RankBadge(level,48,48,1,35,19,12);
                    outputs[scene+"unit_icon_small/"+badge+".tga"] = RankBadge(level,112,48,10,35,19,12);
                    outputs[scene+"squad/"+badge+".ebm"] = Utf8NoBom.GetBytes(
                        "{bitmap\n {Axis 0 2}\n {Filtering 1}\n {AlphaChannel 1}\n {Blend none}\n {Frame \"" + badge + ".tga\"}\n}\n");
                }
            }

            // Restore only files generated by this option, preserving other mod resources.
            var old = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(manifest)) old.UnionWith(File.ReadAllLines(manifest));
            var allowed = new HashSet<string>(new[] { levels, perks });
            for (int i=9;i<=15;i++)
            {
                allowed.Add("interface/pages/main/dynamic_campaign/icon_rank"+i+".tga");
                allowed.Add("interface/scene/portrait_squad/rank"+i+".png");
                allowed.Add("interface/scene/crew_view/veterancy"+i+".tga");
                allowed.Add("interface/scene/squad/icon_veterancy_"+i+".tga");
                allowed.Add("interface/scene/squad/icon_veterancy_"+i+".ebm");
                allowed.Add("interface/scene/unit_icon_small/icon_veterancy_"+i+".tga");
            }
            string root = Path.Combine(modDir,"resource");
            foreach (string key in outputs.Keys)
                if (File.Exists(Path.Combine(root,key)) && !old.Contains(key))
                    throw new IOException(UiLanguage.Text("已有自定义等级配置，未覆盖 ", "Kept custom veterancy file ") + key);
            string staging = Path.Combine(modDir,"tools","levels-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            var undo = new Stack<Action>();
            try
            {
                foreach (string key in allowed)
                {
                    string path = Path.Combine(root,key);
                    if (old.Contains(key) && File.Exists(path))
                    {
                        string backup = Path.Combine(staging,Guid.NewGuid().ToString("N"));
                        File.Move(path,backup);
                        undo.Push(delegate { File.Move(backup,path); });
                    }
                    if (!outputs.ContainsKey(key)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string next = Path.Combine(staging,"next");
                    File.WriteAllBytes(next,outputs[key]);
                    File.Move(next,path);
                    undo.Push(delegate { File.Delete(path); });
                }
                if (File.Exists(manifest))
                {
                    string saved = Path.Combine(staging,"old.txt");
                    File.Move(manifest,saved);
                    undo.Push(delegate { File.Move(saved,manifest); });
                }
                if (outputs.Count > 0)
                {
                    string list = Path.Combine(staging,"files.txt");
                    File.WriteAllLines(list,outputs.Keys,Utf8NoBom);
                    File.Move(list,manifest);
                }
            }
            catch { while (undo.Count > 0) undo.Pop()(); throw; }
            finally { Directory.Delete(staging,true); }
        }

        private static void ApplyDifficultyConfig(string modDir, ModConfig cfg)
        {
            string diffDir = Path.Combine(modDir, "resource", "set", "difficulty");
            string dstPath = Path.Combine(diffDir, "multiplayer.dl");

            if (!cfg.EnableGlobalDiffAcc || (IsNearOne(cfg.PlayerGlobalAcc) && IsNearOne(cfg.EnemyGlobalAcc)))
            {
                if (File.Exists(dstPath)) File.Delete(dstPath);
                return;
            }

            Directory.CreateDirectory(diffDir);
            string content = string.Format(CultureInfo.InvariantCulture,
                "{{difficulty\r\n" +
                "\t(include \"difficulty_generic.inc\")\r\n" +
                "\t{{any\r\n" +
                "\t\t{{death_delay_min 90}}\r\n" +
                "\t\t{{death_delay_max 120}}\r\n" +
                "\t\t{{health 1.0}}\r\n" +
                "\t}}\r\n" +
                "\t{{player\r\n" +
                "\t\t{{accuracy {0:0.00}}}\r\n" +
                "\t}}\r\n" +
                "\t{{ally\r\n" +
                "\t\t{{accuracy {0:0.00}}}\r\n" +
                "\t}}\r\n" +
                "\t{{enemy\r\n" +
                "\t\t{{accuracy {1:0.00}}}\r\n" +
                "\t}}\r\n" +
                "}}\r\n",
                cfg.PlayerGlobalAcc, cfg.EnemyGlobalAcc);

            File.WriteAllText(dstPath, content, Utf8NoBom);
        }
    }

    public class MainForm : Form
    {
        private static readonly Version CurrentVersion = typeof(MainForm).Assembly.GetName().Version;
        private const string ReleasePage = "https://github.com/liuhaoran7/gates-of-hell-conquest-configurator/releases/latest";
        private Button updateButton;
        private bool checking;
        private Version availableUpdate;

        public static Version ParseRelease(string json)
        {
            Match tag = Regex.Match(json, @"""tag_name""\s*:\s*""[vV]?(\d+\.\d+\.\d+)""");
            Version available;
            if (!tag.Success || !Version.TryParse(tag.Groups[1].Value + ".0", out available))
                throw new InvalidDataException("Unknown release tag");
            return available;
        }

        public static Version LatestRelease()
        {
            var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(
                "https://api.github.com/repos/liuhaoran7/gates-of-hell-conquest-configurator/releases/latest");
            request.UserAgent = "ConquestConfigurator/" + CurrentVersion.ToString(3);
            request.Accept = "application/vnd.github+json";
            request.Timeout = request.ReadWriteTimeout = 8000;
            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
                return ParseRelease(reader.ReadToEnd());
        }

        private void UpdateButtonText()
        {
            updateButton.Enabled = !checking;
            updateButton.Text = checking ? UiLanguage.Text("检查中…", "Checking...") :
                availableUpdate != null ? UiLanguage.Text("新版 ", "Get ") + availableUpdate.ToString(3) :
                UiLanguage.Text("检查更新", "Updates");
            updateButton.BackColor = availableUpdate != null ? Color.SeaGreen : Color.FromArgb(54,61,70);
        }

        private async void CheckForUpdates(bool manual)
        {
            if (checking) return;
            checking = true;
            UpdateButtonText();
            Version latest = null;
            try
            {
                latest = await System.Threading.Tasks.Task.Run(() => LatestRelease());
                if (latest > CurrentVersion) availableUpdate = latest;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            finally
            {
                checking = false;
                if (!IsDisposed && !Disposing) UpdateButtonText();
            }
            if (IsDisposed || Disposing || !manual) return;
            if (latest == null)
            {
                if (MessageBox.Show(this, UiLanguage.Text("暂时无法检查更新。打开 GitHub 发布页？",
                    "Update check unavailable. Open the GitHub releases page?"), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes) OpenRelease();
            }
            else if (availableUpdate == null)
                MessageBox.Show(this, UiLanguage.Text("没有发现更新。当前版本 ", "No newer release found. Current version ") +
                    CurrentVersion.ToString(3), Text);
            else OpenRelease();
        }

        private void OpenRelease()
        {
            try { Process.Start(new ProcessStartInfo(ReleasePage) { UseShellExecute = true }); }
            catch (Exception) { MessageBox.Show(this, ReleasePage, Text); }
        }
        private readonly string _modDir;

        // Left Top: Conquest AI
        private NumericUpDown numEnemyScale, numGarrison, numResponse;
        private NumericUpDown numWaveScale;
        private NumericUpDown numWaveInterval;
        private Label lblIntervalHint;
        private NumericUpDown numCounterScale;
        private NumericUpDown numSpawnIntervalMs;
        private CheckBox chkAllTech;
        private ComboBox cmbUnitBias;

        // Left Bottom: Player Resources & Resupply
        private CheckBox chkPlayerAllTech;
        private ComboBox cmbVeteranCap;
        private NumericUpDown numStageCP;
        private NumericUpDown numGlobalMaxCP;
        private NumericUpDown numStartMP;
        private NumericUpDown numStartAP;
        private NumericUpDown numStartSP;
        private NumericUpDown numStartRP;
        private NumericUpDown numAmmoRadius;
        private CheckBox chkAmmoUnlimited;

        // Right: Weapons
        private readonly ComboBox[] modes = new ComboBox[28];
        private readonly NumericUpDown[] enemyValues = new NumericUpDown[28], playerValues = new NumericUpDown[28];
        private readonly Label[] rowTitles = new Label[28];
        private readonly Button[] pages = new Button[7];
        private Panel armorPanel;
        private readonly ComboBox[] armorModes = new ComboBox[3];
        private readonly NumericUpDown[] armorOwn = new NumericUpDown[3], armorOther = new NumericUpDown[3];

        private void BuildArmorPanel(Control parent)
        {
            armorPanel.SetBounds(10, 90, 398, 287);
            parent.Controls.Add(armorPanel);
            armorPanel.BringToFront();
            string[] headers = { UiLanguage.Text("项目", "Item"), UiLanguage.Text("控制范围", "Scope"), UiLanguage.Text("统一 / 己方", "All / Player"), UiLanguage.Text("敌方", "Enemy") };
            int[] x = { 7, 116, 224, 324 };
            for (int i = 0; i < 4; i++)
                armorPanel.Controls.Add(new Label { Text = headers[i], AutoSize = true, Location = new Point(x[i], 8),
                    ForeColor = Color.FromArgb(145, 225, 165) });
            string[] labels = { UiLanguage.Text("装甲厚度", "Armor thickness"), UiLanguage.Text("坦克穿深", "Tank penetration"), UiLanguage.Text("火炮穿深", "Gun penetration") };
            for (int i = 0; i < 3; i++)
            {
                int y = 38 + i * 42;
                armorPanel.Controls.Add(new Label { Text = labels[i], Location = new Point(7, y+4), AutoSize = true });
                var mode = new ComboBox { Location = new Point(110, y), Width = 94,
                    DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = labels[i] + UiLanguage.Text("控制范围", "Scope") };
                mode.Items.AddRange(new object[] { UiLanguage.Text("全阵营", "All nations"), UiLanguage.Text("按国家", "By nation") });
                mode.SelectedIndex = 0;
                armorPanel.Controls.Add(mode);
                armorModes[i] = mode;
                armorOwn[i] = AddCompactNum(armorPanel, null, 129, y);
                armorOther[i] = AddCompactNum(armorPanel, null, 222, y);
                armorOwn[i].AccessibleName = labels[i] + UiLanguage.Text("统一或己方", "All or player");
                armorOther[i].AccessibleName = labels[i] + UiLanguage.Text("敌方", "Enemy");
                mode.SelectedIndexChanged += delegate { UpdateWeaponModeUI(); };
            }
            armorPanel.Controls.Add(new Label { Text = UiLanguage.Text("装甲默认全阵营 1 倍。调高后保存应用即可增强。", "Armor defaults to 1× for all. Raise it and apply to boost."), Location = new Point(7, 170),
                AutoSize = true, ForeColor = Color.FromArgb(245,185,70) });
            armorPanel.Controls.Add(new Label { Text = UiLanguage.Text("倍率范围 0.25～20。旧设置会保留，如需原值，请把装甲设为全阵营 1 倍并保存应用。穿深不影响爆炸伤害。\r\n\r\n缴获后仍按原国家计算。共用同一配置的单位会一起变化。", "Range 0.25–20. Saved choices carry over. To restore armor, set All nations to 1× and apply.\r\n\r\nCaptured equipment retains its original nation. Shared data may affect multiple units."),
                Location = new Point(7, 199), Size = new Size(382,85), ForeColor = Color.FromArgb(190,200,210) });
        }
        private readonly Label[] weaponLabels = new Label[5];
        private Panel visionPanel;
        private readonly CheckBox[] visionSync = new CheckBox[3];
        private readonly NumericUpDown[] visionManual = new NumericUpDown[3];
        private readonly Label[] visionResult = new Label[3];

        private void RefreshVision(int i)
        {
            bool follow = visionSync[i].Checked;
            visionManual[i].Enabled = !follow;
            decimal factor = follow ? playerValues[i*3].Value : visionManual[i].Value;
            visionResult[i].Text = factor.ToString("0.##") + UiLanguage.Text(" 倍", "×");
        }

        private void BuildVisionPanel(Control parent)
        {
            visionPanel.SetBounds(10, 90, 398, 287);
            parent.Controls.Add(visionPanel);
            visionPanel.BringToFront();
            string[] labels = { UiLanguage.Text("坦克", "Tank"), UiLanguage.Text("火炮", "Artillery"), UiLanguage.Text("步兵", "Infantry") };
            string[] sources = { UiLanguage.Text("坦克", "Tank"), UiLanguage.Text("火炮", "Artillery"), UiLanguage.Text("步枪", "Rifle") };
            string[] heads = { UiLanguage.Text("视野", "Sight"), UiLanguage.Text("与射程同步", "Follow range"), UiLanguage.Text("手动倍率", "Manual"), UiLanguage.Text("应用倍率", "Applied") };
            int[] positions = { 7, 70, 209, 319 };
            for (int i = 0; i < heads.Length; i++)
                visionPanel.Controls.Add(new Label { Text = heads[i], AutoSize = true, Location = new Point(positions[i], 7),
                    ForeColor = Color.FromArgb(145, 225, 165) });
            for (int i = 0; i < 3; i++)
            {
                int row = i, y = 36 + i * 42;
                visionPanel.Controls.Add(new Label { Text = labels[i], Location = new Point(7, y+4), AutoSize = true });
                visionSync[i] = new CheckBox { Text = UiLanguage.Text("跟随", "Follow ") + sources[i] + UiLanguage.Text("射程", " Range"), AutoSize = true, Location = new Point(70, y+2) };
                visionPanel.Controls.Add(visionSync[i]);
                visionManual[i] = AddCompactNum(visionPanel, null, 114, y);
                visionManual[i].AccessibleName = labels[i] + UiLanguage.Text("视野倍率", " sight multiplier");
                visionResult[i] = new Label { AutoSize = true, Location = new Point(319, y+4), ForeColor = Color.FromArgb(245,185,70) };
                visionPanel.Controls.Add(visionResult[i]);
                visionSync[i].CheckedChanged += delegate { RefreshVision(row); };
                visionManual[i].ValueChanged += delegate { RefreshVision(row); };
                playerValues[i*3].ValueChanged += delegate { RefreshVision(row); };
            }
            visionPanel.Controls.Add(new Label { Text = UiLanguage.Text("视野倍率对敌我双方同时生效。", "Sight multipliers apply to both sides."), Location = new Point(7, 167),
                ForeColor = Color.FromArgb(245,185,70), AutoSize = true });
            visionPanel.Controls.Add(new Label { Text = UiLanguage.Text("同步取射程的“统一 / 己方”倍率。取消勾选后可手动调整，范围为 0.25～20 倍。设为 1 倍可恢复原视野。\r\n\r\n火炮视野含迫击炮。遮挡和隐蔽仍会影响发现距离。", "Sight follows the All / Player range multiplier. Uncheck to set 0.25–20 manually. Set to 1 to restore base sight.\r\n\r\nArtillery sight includes mortars. Cover and concealment still affect detection."),
                Location = new Point(7, 195), Size = new Size(382,90), ForeColor = Color.FromArgb(190,200,210) });
        }

        private void ShowPage(int page)
        {
            selectedWeaponPage = page;
            armorPanel.Visible = page == 6;
            visionPanel.Visible = page == 5;
            launcherSpread.Visible = launcherLabel.Visible = page == 4;
            foreach (var label in weaponLabels) label.Visible = page < 5;
            for (int i = 0; i < pages.Length; i++)
                pages[i].BackColor = i == page ? Color.FromArgb(38, 115, 86) : Color.FromArgb(54, 61, 70);
            for (int i = 0; i < modes.Length; i++)
                rowTitles[i].Visible = modes[i].Visible = playerValues[i].Visible = enemyValues[i].Visible = i / 6 == page;
        }
        private ComboBox cmbPlayerNation;
        private ComboBox cmbEnemyNation;
        private NumericUpDown numPTankRange, numPTankAcc, numPArtyRange, numPArtyAcc, numPTankReload, numPArtyReload;
        private NumericUpDown numETankRange, numETankAcc, numEArtyRange, numEArtyAcc, numETankReload, numEArtyReload;

        private ComboBox noSpread, launcherSpread;
        private Label launcherLabel;
        private CheckBox chkGlobalAcc;
        private NumericUpDown numPGlobalAcc, numEGlobalAcc;

        private Label lblStatus;
        private NumericUpDown defenseMinutes, enemyLimit, allyScale, allyTanks;
        private ComboBox allyRank;
        private CheckBox disableMapHaze;
        private TextBox report;
        private Button refresh;

        private string[] NationCodes = { "ger","rus","usa","eng","fin" };
        private Button nationRefresh;
        private bool readingNations;

        private static string NationLabel(string code)
        {
            int i = Array.IndexOf(KnownCodes,code);
            if (i >= 0) return NationNames[i];
            switch (code)
            {
                case "frg": return UiLanguage.Text("联邦德国","W. Germany") + " (FRG)";
                case "sov": return UiLanguage.Text("苏联","USSR") + " (SOV)";
                case "prc": return UiLanguage.Text("中国","China") + " (PRC)";
                case "csa": return UiLanguage.Text("美国","USA") + " (CSA)";
                default: return code.ToUpperInvariant();
            }
        }

        private void SelectCountries(string player, string enemy)
        {
            int a = Array.IndexOf(NationCodes,player), b = Array.IndexOf(NationCodes,enemy);
            if (a < 0 && b < 0 && Array.IndexOf(NationCodes,"frg") >= 0 && Array.IndexOf(NationCodes,"sov") >= 0)
            {
                a = Array.IndexOf(NationCodes,"frg");
                b = Array.IndexOf(NationCodes,"sov");
            }
            if (a < 0) a = b == 0 ? 1 : 0;
            if (b < 0) b = a == 0 ? 1 : 0;
            cmbPlayerNation.SelectedIndex = a;
            cmbEnemyNation.SelectedIndex = b;
            int mask = 0;
            foreach (string id in NationCodes)
            {
                int index = Array.IndexOf(ModConfig.AiNations,id);
                if (index >= 0) mask |= 1 << index;
            }
            aiNationMask &= mask;
        }

        private async System.Threading.Tasks.Task RefreshNations()
        {
            if (readingNations) return;
            readingNations = true;
            nationRefresh.Enabled = false;
            lblStatus.Text = UiLanguage.Text("正在读取征服国家…","Reading campaign nations…");
            try
            {
                bool english = UiLanguage.English;
                var codes = await System.Threading.Tasks.Task.Run(() => {
                    bool old = UiLanguage.English;
                    try { UiLanguage.English = english; return ModBuilder.CampaignNations(_modDir); }
                    finally { UiLanguage.English = old; }
                });
                if (IsDisposed) return;
                string player = NationCodes[cmbPlayerNation.SelectedIndex], enemy = NationCodes[cmbEnemyNation.SelectedIndex];
                if (initialCountries != null)
                {
                    player = initialCountries.PlayerNation;
                    enemy = initialCountries.EnemyNation;
                    aiNationMask = initialCountries.AiNationMask;
                    initialCountries = null;
                }
                NationCodes = codes;
                foreach (var combo in new[] { cmbPlayerNation,cmbEnemyNation })
                {
                    combo.Items.Clear();
                    combo.Items.AddRange(Array.ConvertAll(codes,NationLabel));
                }
                SelectCountries(player,enemy);
                lblStatus.ForeColor = Color.LightGreen;
                lblStatus.Text = string.Format(UiLanguage.Text("已读取 {0} 个征服国家或阵营，请核对敌我选择。","Loaded {0} factions. Check player and enemy."),codes.Length);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                lblStatus.ForeColor = Color.Salmon;
                lblStatus.Text = UiLanguage.Text("国家列表未更新，","Nation list unchanged. ") + ex.Message;
            }
            finally { readingNations = false; if (!IsDisposed) nationRefresh.Enabled = true; }
        }
        private ModConfig initialCountries;

        private static readonly string[] KnownCodes = { "ger", "rus", "usa", "eng", "fin", "fra", "hun", "ita", "jap", "pol", "uk", "usaf", "allies", "axis", "ost", "gerita", "itahun", "frabri", "usuk", "enus" };
        private static string[] NationNames { get { return UiLanguage.English
            ? new[] { "Germany", "USSR", "USA", "Britain (ENG)", "Finland", "France", "Hungary", "Italy", "Japan", "Poland", "Britain (UK)", "USAF", "USSR / Britain / USAF", "Germany / Italy / Japan", "Germany / Hungary", "Germany / Italy", "Italy / Hungary", "France / Britain", "USAF / Britain", "ENG / USA" }
            : new[] { "德国", "苏联", "美国 (USA)", "英国 (ENG)", "芬兰", "法国", "匈牙利", "意大利", "日本", "波兰", "英国 (UK)", "美国 (USAF)", "苏联/英国/USAF", "德国/意大利/日本", "德国/匈牙利", "德国/意大利", "意大利/匈牙利", "法国/英国", "USAF/英国", "ENG/USA" }; } }

        private readonly string languagePath;
        private int selectedSection, selectedWeaponPage;

        private void SelectLanguage(bool english)
        {
            if (english == UiLanguage.English || IsDisposed) return;
            ModConfig pending;
            try
            {
                pending = ReadConfigFromUI();
                Directory.CreateDirectory(Path.GetDirectoryName(languagePath));
                File.WriteAllText(languagePath, english ? "en" : "zh", Encoding.ASCII);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, UiLanguage.Text("无法保存语言偏好。", "Could not save the language preference.") +
                    Environment.NewLine + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            UiLanguage.English = english;
            SuspendLayout();
            try
            {
                var old = new Control[Controls.Count];
                Controls.CopyTo(old, 0);
                Controls.Clear();
                foreach (Control control in old) control.Dispose();
                repeatScan = false;
                BuildUI();
                LoadConfigToUI(pending);
                UpdateIntervalHint();
                UpdateWeaponModeUI();
                CheckPakStatus();
            }
            finally { ResumeLayout(true); }
        }

        public MainForm(string modDir)
        {
            _modDir = modDir;
            languagePath = ModInstallation.UserPath(modDir, "mod_language.txt");
            UiLanguage.English = !CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(languagePath))
                {
                    string choice = File.ReadAllText(languagePath).Trim();
                    if (choice == "en" || choice == "zh") UiLanguage.English = choice == "en";
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            Text = UiLanguage.Text("地狱之门：东线 - 征服海量敌人 & 武器/资源/补给 Mod 配置器", "Gates of Hell: Ostfront - Conquest Configurator");
            Size = new Size(886, 748);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9.0F);
            BackColor = Color.FromArgb(30, 32, 36);
            ForeColor = Color.FromArgb(235, 238, 242);

            initialCountries = ModInstallation.LoadConfig(_modDir);
            if (Array.IndexOf(NationCodes,initialCountries.PlayerNation) < 0 ||
                Array.IndexOf(NationCodes,initialCountries.EnemyNation) < 0)
            {
                var previous = new List<string>(NationCodes);
                foreach (string id in new[] { initialCountries.PlayerNation, initialCountries.EnemyNation })
                    if (!previous.Contains(id)) previous.Add(id);
                NationCodes = previous.ToArray();
            }
            BuildUI();
            LoadConfigToUI(initialCountries);

            UpdateIntervalHint();
            UpdateWeaponModeUI();
            CheckPakStatus();
            Shown += delegate { CheckForUpdates(false); };
            Shown += async delegate {
                await RefreshNations();
                if (IsDisposed || initialCountries != null) return;
                try
                {
                    if (ModBuilder.NeedsSync(_modDir) && MessageBox.Show(this,
                        UiLanguage.Text("MOD 已更新或启用列表已变化。现在重新扫描并应用已保存的配置吗？\r\n装甲默认全阵营 1 倍。旧版保存的 2 倍等设置仍会生效。如需调整，请选“否”，在「装备与视野 → 装甲」检查后再保存应用。\r\n若准备重新启用或更换 MOD，请选“否”，先点首页的清理按钮。",
                        "Mod files or the load order changed. Rescan and apply saved settings now?\r\nArmor defaults to 1× for all. Saved overrides such as 2× still apply. Choose No to review Equipment and Sight → Armor before applying.\r\nPlanning to re-enable or switch mods? Choose No and clear overrides first."),
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        ApplySettings(false);
                        return;
                    }
                    string notice = DefenseResearch.OnApply(this, _modDir, chkPlayerAllTech.Checked, true);
                    if (!String.IsNullOrWhiteSpace(notice)) lblStatus.Text = notice.Trim();
                }
                catch (IOException ex) { lblStatus.Text = ex.Message; }
                catch (UnauthorizedAccessException ex) { lblStatus.Text = ex.Message; }
            };
        }

        private bool aiRatioEnabled;
        private int aiTankPercent, aiGunPercent, aiInfantryPercent, aiNationMask;

        private readonly int[] campaignPoints = new int[4];
        private Button pointsButton;

        private void UpdatePointsButton()
        {
            pointsButton.Text = UiLanguage.Text("战役据点数", "Campaign points") + "   " + string.Join(" / ", campaignPoints);
        }

        private void EditCampaignPoints()
        {
            using (var dialog = new Form {
                Text = UiLanguage.Text("作战规模 · 战役据点数", "Operation size · Campaign points"),
                ClientSize = new Size(420, 276), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false
            })
            {
                dialog.Controls.Add(new Label { Bounds = new Rectangle(16, 12, 388, 44),
                    Text = UiLanguage.Text("新建征服时生效，双方总部不计入总数。大规模布局可能过密，游戏上限尚未验证。",
                        "New campaigns only. HQs excluded. Large layouts may overlap. Game limits are untested.") });
                string[] labels = UiLanguage.English ? new[] {"Small","Medium","Large","Very large"} :
                    new[] {"小","中","大","非常大"};
                var inputs = new NumericUpDown[labels.Length];
                for (int i = 0; i < labels.Length; i++)
                {
                    int y = 64 + i * 38;
                    int min = ModConfig.DefaultColumns[i].Length;
                    dialog.Controls.Add(new Label { Text = labels[i], Bounds = new Rectangle(18,y+3,100,24) });
                    inputs[i] = new NumericUpDown { Minimum = min, Maximum = int.MaxValue, Value = campaignPoints[i],
                        Bounds = new Rectangle(122,y,84,26) };
                    dialog.Controls.Add(inputs[i]);
                    dialog.Controls.Add(new Label { Bounds = new Rectangle(220,y+3,182,24),
                        Text = UiLanguage.Text("最少 ", "Min ") + min + UiLanguage.Text("   默认 ", "   Default ") + ModConfig.DefaultPoints[i] });
                }
                var ok = new Button { Text = UiLanguage.Text("确定","OK"), Bounds = new Rectangle(208,226,92,32), DialogResult = DialogResult.OK };
                var cancel = new Button { Text = UiLanguage.Text("取消","Cancel"), Bounds = new Rectangle(310,226,92,32), DialogResult = DialogResult.Cancel };
                dialog.Controls.Add(ok);
                dialog.Controls.Add(cancel);
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                for (int i = 0; i < inputs.Length; i++) campaignPoints[i] = (int)inputs[i].Value;
                UpdatePointsButton();
            }
        }

        private void EditAiRatio()
        {
            using (var dialog = new Form {
                Text = UiLanguage.Text("敌军兵种比例", "Enemy unit proportions"),
                ClientSize = new Size(420, 244), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false
            })
            {
                var enabled = new CheckBox { Bounds = new Rectangle(16, 12, 380, 25), Checked = aiRatioEnabled,
                    Text = UiLanguage.Text("按比例分配敌军单位", "Apply custom unit proportions") };
                dialog.Controls.Add(enabled);
                string[] names = { UiLanguage.Text("坦克与坦克歼击车", "Tanks and tank destroyers"),
                    UiLanguage.Text("火炮", "Artillery"), UiLanguage.Text("步兵", "Infantry") };
                int[] values = { aiTankPercent, aiGunPercent, aiInfantryPercent };
                var inputs = new NumericUpDown[values.Length];
                for (int i = 0; i < values.Length; i++)
                {
                    int y = 46 + 33 * i;
                    dialog.Controls.Add(new Label { Text = names[i], Bounds = new Rectangle(16, y + 3, 266, 24) });
                    inputs[i] = new NumericUpDown { Minimum = 0, Maximum = 100, Value = values[i],
                        Bounds = new Rectangle(294, y, 80, 25), Enabled = enabled.Checked };
                    dialog.Controls.Add(inputs[i]);
                    dialog.Controls.Add(new Label { Text = "%", Bounds = new Rectangle(378, y + 3, 26, 24) });
                }
                enabled.CheckedChanged += delegate { foreach (var input in inputs) input.Enabled = enabled.Checked; };
                dialog.Controls.Add(new Label { Bounds = new Rectangle(16, 149, 388, 47),
                    Text = UiLanguage.Text("三项合计 100%。按成功增援次数累计，兵种不可用时其他单位可补位。",
                        "Total must be 100%. Shares count successful purchases, with other units filling gaps.") });
                var ok = new Button { Text = UiLanguage.Text("确定", "OK"), Bounds = new Rectangle(310, 201, 94, 29) };
                dialog.AcceptButton = ok;
                dialog.Controls.Add(ok);
                ok.Click += delegate {
                    int tank = (int)inputs[0].Value, gun = (int)inputs[1].Value, infantry = (int)inputs[2].Value;
                    if (enabled.Checked && tank + gun + infantry != 100)
                    {
                        MessageBox.Show(dialog, UiLanguage.Text("三项合计必须等于 100%。", "The three shares must total 100%."));
                        return;
                    }
                    aiRatioEnabled = enabled.Checked;
                    if (tank + gun + infantry == 100)
                    {
                        aiTankPercent = tank;
                        aiGunPercent = gun;
                        aiInfantryPercent = infantry;
                    }
                    dialog.DialogResult = DialogResult.OK;
                };
                dialog.ShowDialog(this);
            }
        }

        private void EditAiNations()
        {
            using (var dialog = new Form {
                Text = UiLanguage.Text("多国混编（实验）", "Mixed nations (experimental)"),
                ClientSize = new Size(420, 267), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false
            })
            {
                var indices = new List<int>();
                var choices = new CheckedListBox { CheckOnClick = true, Bounds = new Rectangle(16, 18, 388, 142) };
                foreach (string id in NationCodes)
                {
                    int i = Array.IndexOf(ModConfig.AiNations,id);
                    if (i < 0) continue;
                    indices.Add(i);
                    choices.Items.Add(NationLabel(id), (aiNationMask & (1 << i)) != 0);
                }
                var ok = new Button { Text = UiLanguage.Text("确定", "OK"), Bounds = new Rectangle(310, 222, 94, 29), DialogResult = DialogResult.OK };
                dialog.AcceptButton = ok;
                dialog.Controls.Add(choices);
                dialog.Controls.Add(ok);
                dialog.Controls.Add(new Label { Bounds = new Rectangle(16, 163, 385, 52),
                    Text = UiLanguage.Text("勾选额外兵源。游戏判定可用的单位才进入候选，生成结果写入战斗日志。",
                        "Select extra nations. Only units accepted by the availability check are considered. Spawn results are logged.") });
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                aiNationMask = 0;
                foreach (int i in choices.CheckedIndices) aiNationMask |= 1 << indices[i];
            }
        }

        private void BuildUI()
        {
            armorPanel = new Panel();
            visionPanel = new Panel();
            // === LEFT TOP: Conquest AI ===
            var grpAI = CreateGroupBox(UiLanguage.Text("敌军  /  增援与波次", "Enemy reinforcements and waves"), 16, 64, 412, 310);
            Controls.Add(grpAI);

            int y = 26;
            numEnemyScale = AddNumRow(grpAI, UiLanguage.Text("我方防守时 · 敌军进攻兵力倍率", "Enemy attack strength on defense"), 0.5m, 20.0m, 0.5m, 1, ref y);
            numWaveScale = AddNumRow(grpAI, UiLanguage.Text("敌军进攻波次倍率", "Enemy attack wave count"), 0.5m, 10.0m, 0.5m, 1, ref y);
            numWaveInterval = AddNumRow(grpAI, UiLanguage.Text("进攻波次时间间隔倍率:", "Time between attack waves"), 0.1m, 5.0m, 0.1m, 2, ref y);
            numWaveInterval.ValueChanged += delegate { UpdateIntervalHint(); };

            lblIntervalHint = new Label
            {
                Location = new Point(16, y - 6),
                Size = new Size(375, 18),
                ForeColor = Color.FromArgb(130, 205, 155),
                Text = UiLanguage.Text("估算间隔: 约 2.0 ~ 5.0 分钟/波", "Estimated interval 2.0–5.0 min")
            };
            grpAI.Controls.Add(lblIntervalHint);
            y += 22;

            numCounterScale = AddNumRow(grpAI, UiLanguage.Text("敌方丢旗反击次数倍率:", "Counterattacks per lost flag"), 0.5m, 5.0m, 0.5m, 1, ref y);
            numSpawnIntervalMs = AddNumRow(grpAI, UiLanguage.Text("波内刷兵间隔 (毫秒):", "Spawn interval within a wave (ms)"), 100m, 3000m, 100m, 0, ref y);

            chkAllTech = new CheckBox
            {
                Text = UiLanguage.Text("敌人从第 1 场战斗起解锁全部科技", "Unlock enemy tech from the first battle"),
                Location = new Point(16, y + 2),
                AutoSize = true
            };
            grpAI.Controls.Add(chkAllTech);
            y += 30;

            var lblBias = new Label { Text = UiLanguage.Text("敌人兵种倾向:", "Enemy unit mix"), Location = new Point(16, y + 4), AutoSize = true };
            cmbUnitBias = new ComboBox
            {
                Location = new Point(146, y),
                Width = 240,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbUnitBias.Items.AddRange(new object[] { UiLanguage.Text("原版均衡", "Base game balance"), UiLanguage.Text("偏中高端（推荐）", "Prefer advanced units"), UiLanguage.Text("极致重甲与精锐", "Heavy armor and elite units") });
            grpAI.Controls.Add(lblBias);
            grpAI.Controls.Add(cmbUnitBias);

            // === LEFT BOTTOM: Player Resources & Resupply ===
            var grpPlayer = CreateGroupBox(UiLanguage.Text("己方  /  资源与补给", "Player resources and supply"), 16, 384, 412, 266);
            Controls.Add(grpPlayer);

            chkPlayerAllTech = new CheckBox
            {
                Text = UiLanguage.Text("己方免费科研（启动和应用时检查存档防御科技）", "Free player research and defense tech check"),
                Location = new Point(16, 22),
                AutoSize = true,
                ForeColor = Color.FromArgb(145, 225, 165)
            };
            grpPlayer.Controls.Add(chkPlayerAllTech);

            numStartMP = AddIntCompact(grpPlayer, UiLanguage.Text("援军/资金(MP):", "Funds (MP)"), 16, 52, 500, ModConfig.MaxResource, 1000);
            numStartAP = AddIntCompact(grpPlayer, UiLanguage.Text("弹药(AP):", "Ammo (AP)"), 210, 52, 500, ModConfig.MaxResource, 1000);
            numStartSP = AddIntCompact(grpPlayer, UiLanguage.Text("火力支援(SP):", "Support (SP)"), 16, 86, 0, ModConfig.MaxResource, 5);
            numStartRP = AddIntCompact(grpPlayer, UiLanguage.Text("科研点(RP):", "Research (RP)"), 210, 86, 0, ModConfig.MaxResource, 10);
            numStageCP = AddIntCompact(grpPlayer, UiLanguage.Text("每阶段预备:", "Stage reserves"), 16, 120, 50, 5000, 50);
            numGlobalMaxCP = AddIntCompact(grpPlayer, UiLanguage.Text("总预备队数:", "Total reserves"), 210, 120, 100, ModConfig.MaxResource, 100);
            numAmmoRadius = AddIntCompact(grpPlayer, UiLanguage.Text("弹药车范围(m):", "Supply radius"), 16, 154, 12, 300, 5);

            chkAmmoUnlimited = new CheckBox
            {
                Text = UiLanguage.Text("弹药车无限弹药", "Unlimited truck ammo"),
                Location = new Point(210, 156),
                AutoSize = true,
                ForeColor = Color.FromArgb(145, 225, 165)
            };
            grpPlayer.Controls.Add(chkAmmoUnlimited);

            grpPlayer.Controls.Add(new Label { Text = UiLanguage.Text("人员等级上限", "Level cap"), Location = new Point(16, 192), AutoSize = true });
            cmbVeteranCap = new ComboBox { Location = new Point(120, 188), Width = 274,
                DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = UiLanguage.Text("人员等级上限", "Level cap") };
            cmbVeteranCap.Items.Add(UiLanguage.Text("8 级（关闭扩展，使用原有配置）", "Level 8 (base game)"));
            for (int rank = 9; rank < 15; rank++) cmbVeteranCap.Items.Add(UiLanguage.English ? "Level " + rank : rank + " 级");
            cmbVeteranCap.Items.Add(UiLanguage.Text("15 级（解锁至最高等级）", "Level 15 (maximum)"));
            grpPlayer.Controls.Add(cmbVeteranCap);
            var lblPlayerHint = new Label
            {
                Location = new Point(16, 219), Size = new Size(385, 43),
                ForeColor = Color.FromArgb(185, 194, 207),
                Text = UiLanguage.Text("等级扩展对双方生效，升级仍需经验。每阶段预备含 ★ 支援。\r\n应用后重启游戏，并将本 MOD 排在启用列表最后。", "Both sides use the level cap. XP is required.\r\nStage reserves include support. Load this mod last.")
            };
            grpPlayer.Controls.Add(lblPlayerHint);

            // === RIGHT GROUP: Weapons ===
            var grpWep = CreateGroupBox(UiLanguage.Text("装备  /  分类倍率", "Equipment multipliers"), 442, 64, 418, 586);
            Controls.Add(grpWep);

            grpWep.Controls.Add(new Label { Text = UiLanguage.Text("己方", "Player"), Location = new Point(7, 29), AutoSize = true });
            grpWep.Controls.Add(new Label { Text = UiLanguage.Text("敌方", "Enemy"), Location = new Point(166, 29), AutoSize = true });
            cmbPlayerNation = new ComboBox { Location = new Point(55, 25), Width = 109, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbEnemyNation = new ComboBox { Location = new Point(221, 25), Width = 109, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbPlayerNation.DropDownWidth = cmbEnemyNation.DropDownWidth = 240;
            cmbPlayerNation.MaxDropDownItems = cmbEnemyNation.MaxDropDownItems = 20;
            cmbPlayerNation.Items.AddRange(Array.ConvertAll(NationCodes,NationLabel));
            cmbEnemyNation.Items.AddRange(Array.ConvertAll(NationCodes,NationLabel));
            nationRefresh = new Button { Text = UiLanguage.Text("刷新国家","Refresh"), Bounds = new Rectangle(335,23,76,29),
                FlatStyle=FlatStyle.Flat, BackColor=Color.FromArgb(46,112,96), ForeColor=Color.White, Enabled=!readingNations };
            nationRefresh.FlatAppearance.BorderSize = 0;
            nationRefresh.Click += async delegate { await RefreshNations(); };
            grpWep.Controls.Add(nationRefresh);
            grpWep.Controls.Add(cmbPlayerNation);
            grpWep.Controls.Add(cmbEnemyNation);
            string[] tabs = UiLanguage.English
                ? new[] { "Tank/Art", "Rifle/SR", "SMG/P", "MG/Mtr", "Launcher", "Sight", "Armor" }
                : new[] { "坦克/炮", "步/狙", "冲/手", "机/迫", "火箭筒", "视野", "装甲" };
            int[] tabWidths = { 62, 60, 55, 57, 68, 49, 52 };
            int tabLeft = 8;
            for (int i = 0; i < tabs.Length; i++)
            {
                int page = i;
                var button = new Button { Location = new Point(tabLeft, 57), Size = new Size(tabWidths[i], 29),
                    Text = tabs[i], Font = UiLanguage.English ? new Font("Segoe UI", 8F) : new Font("Microsoft YaHei UI", 8.5F), FlatStyle = FlatStyle.Flat, ForeColor = Color.White };
                button.FlatAppearance.BorderSize = 0;
                button.Click += delegate { ShowPage(page); };
                grpWep.Controls.Add(button);
                pages[i] = button; tabLeft += tabWidths[i] + 1;
            }
            string[] headers = { UiLanguage.Text("项目", "Item"), UiLanguage.Text("控制范围", "Scope"), UiLanguage.Text("统一 / 己方", "All / Player"), UiLanguage.Text("敌方", "Enemy") };
            int[] columns = { 16, 126, 234, 334 };
            for (int i = 0; i < headers.Length; i++)
                grpWep.Controls.Add(weaponLabels[i] = new Label { Text = headers[i], Location = new Point(columns[i], 94),
                    AutoSize = true, ForeColor = Color.FromArgb(145, 225, 165) });
            AddWeaponRow(grpWep, 0, UiLanguage.Text("坦克射程", "Tank range"), out numPTankRange, out numETankRange);
            AddWeaponRow(grpWep, 1, UiLanguage.Text("坦克精度", "Tank accuracy"), out numPTankAcc, out numETankAcc);
            AddWeaponRow(grpWep, 2, UiLanguage.Text("坦克装填速度", "Tank reload"), out numPTankReload, out numETankReload);
            AddWeaponRow(grpWep, 3, UiLanguage.Text("火炮射程", "Gun range"), out numPArtyRange, out numEArtyRange);
            AddWeaponRow(grpWep, 4, UiLanguage.Text("火炮精度", "Gun accuracy"), out numPArtyAcc, out numEArtyAcc);
            AddWeaponRow(grpWep, 5, UiLanguage.Text("火炮装填速度", "Gun reload"), out numPArtyReload, out numEArtyReload);
            string[] labels = { UiLanguage.Text("步枪", "Rifle"), UiLanguage.Text("狙击枪", "Sniper"), UiLanguage.Text("冲锋枪", "SMG"), UiLanguage.Text("手枪", "Pistol"), UiLanguage.Text("机枪", "MG"), UiLanguage.Text("迫击炮", "Mortar"), "" };
            string[] stats = { UiLanguage.Text("射程", " Range"), UiLanguage.Text("精度", " Accuracy"), UiLanguage.Text("装填速度", " Reload") };
            for (int i = 0; i < 22; i++)
            {
                NumericUpDown own, other;
                AddWeaponRow(grpWep, 6 + i, i == 21 ? UiLanguage.Text("穿深", "Penetration") : labels[i / 3] + stats[i % 3], out own, out other);
            }
            grpWep.Controls.Add(weaponLabels[4] = new Label { Text = UiLanguage.Text("按国家时只修改所选两国，缴获后仍按装备原国家计算。\r\n射程、精度上限 20 倍，装填速度上限 5 倍。", "By nation uses the selected nations. Captures retain their original nation.\r\nRange and accuracy up to 20×, reload up to 5×."),
                Location = new Point(15, 335), Size = new Size(388, 43), ForeColor = Color.FromArgb(185, 194, 207) });

            launcherLabel = new Label { Text = UiLanguage.Text("消除散布", "No spread"), AutoSize = true, Location = new Point(16, 269) };
            launcherSpread = new ComboBox { Location = new Point(120, 265), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            launcherSpread.Items.AddRange(new object[] { UiLanguage.Text("关闭（使用精度倍率）","Off (use accuracy)"),
                UiLanguage.Text("仅己方国家或联军","Player nation or coalition"), UiLanguage.Text("全阵营","All nations") });
            grpWep.Controls.Add(launcherLabel);
            grpWep.Controls.Add(launcherSpread);
            launcherSpread.SelectedIndexChanged += delegate { UpdateWeaponModeUI(); };
            BuildVisionPanel(grpWep);
            BuildArmorPanel(grpWep);
            ShowPage(selectedWeaponPage);

            // Global Difficulty Accuracy sub-group with clear explanation
            var grpGlobal = CreateGroupBox(UiLanguage.Text("全局敌我精度设置 (可选)", "Global accuracy (optional)"), 14, 382, 388, 186);
            grpWep.Controls.Add(grpGlobal);

            chkGlobalAcc = new CheckBox
            {
                Text = UiLanguage.Text("启用全局敌我精度差 (multiplayer.dl)", "Separate sides (multiplayer.dl)"),
                Location = new Point(14, 26),
                AutoSize = true
            };
            chkGlobalAcc.CheckedChanged += delegate { UpdateWeaponModeUI(); };
            grpGlobal.Controls.Add(chkGlobalAcc);

            numPGlobalAcc = AddCompactNum(grpGlobal, UiLanguage.Text("己方全局精度:", "Player acc."), 14, 58);
            numEGlobalAcc = AddCompactNum(grpGlobal, UiLanguage.Text("敌方全局精度:", "Enemy acc."), 204, 58);

            grpGlobal.Controls.Add(new Label { Text = UiLanguage.Text("消除散布", "No spread"), Location = new Point(14, 99), AutoSize = true });
            noSpread = new ComboBox { Location = new Point(106, 95), Width = 265,
                DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = UiLanguage.Text("消除散布", "No spread") };
            noSpread.Items.AddRange(new object[] { UiLanguage.Text("关闭（使用精度倍率）", "Off (use accuracy)"), UiLanguage.Text("仅己方国家", "Player nation only"), UiLanguage.Text("全阵营（包括敌方）", "All nations") });
            grpGlobal.Controls.Add(noSpread);
            noSpread.SelectedIndexChanged += delegate { UpdateWeaponModeUI(); };
            var lblGlobalDesc = new Label
            {
                Location = new Point(14, 130), Size = new Size(362, 52),
                ForeColor = Color.FromArgb(185, 194, 207),
                Text = UiLanguage.Text("消除散布优先于分项精度，独立于全局精度开关。\r\n按装备原国家区分，缴获后不变。移动目标仍可能脱靶。", "No spread overrides accuracy. Captured gear keeps its original nation. Moving targets can still be missed.")
            };
            grpGlobal.Controls.Add(lblGlobalDesc);

            // === BOTTOM BAR ===
            var btnApply = new Button
            {
                Text = UiLanguage.Text("保存并应用到 Mod", "Save and Apply"),
                Location = new Point(16, 658),
                Size = new Size(146, 38),
                BackColor = Color.FromArgb(46, 138, 87),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold)
            };
            btnApply.Click += BtnApply_Click;
            Controls.Add(btnApply);
            var applyAndLaunch = new Button
            {
                Text = UiLanguage.Text("应用并启动游戏", "Apply and Launch"),
                Bounds = new Rectangle(170, 658, 148, 38),
                BackColor = Color.FromArgb(46, 138, 87),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            applyAndLaunch.Click += delegate { ApplySettings(true); };
            Controls.Add(applyAndLaunch);

            var btnReset = new Button
            {
                Text = UiLanguage.Text("恢复默认参数", "Restore Defaults"),
                Location = new Point(326, 658),
                Size = new Size(121, 38),
                BackColor = Color.FromArgb(65, 70, 80),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnReset.Click += BtnReset_Click;
            Controls.Add(btnReset);

            var btnOpenDir = new Button
            {
                Text = UiLanguage.Text("打开 Mod 目录", "Open Mod Folder"),
                Location = new Point(455, 658),
                Size = new Size(125, 38),
                BackColor = Color.FromArgb(65, 70, 80),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnOpenDir.Click += delegate { Process.Start("explorer.exe", _modDir); };
            Controls.Add(btnOpenDir);

            lblStatus = new Label
            {
                Location = new Point(594, 658),
                Size = new Size(268, 42),
                ForeColor = Color.FromArgb(165, 200, 240),
                Text = UiLanguage.Text("就绪", "Ready")
            };
            Controls.Add(lblStatus);
            // Keep the cleanup action visible on every page, including first launch.
            AutoScrollPosition = Point.Empty;
            const int stripHeight = 56;
            foreach (Control control in new Control[] { btnApply,applyAndLaunch,btnReset,btnOpenDir,lblStatus })
                control.Top += stripHeight;
            int available = Screen.FromControl(this).WorkingArea.Height - (Height - ClientSize.Height);
            bool compact = available < 710 + stripHeight;
            AutoScroll = compact;
            ClientSize = new Size(878 + (compact ? SystemInformation.VerticalScrollBarWidth : 0),
                Math.Min(710 + stripHeight, available));
            Text = UiLanguage.Text("地狱之门 · 东线   /   征服配置器", "Gates of Hell: Ostfront / Conquest Configurator") + "  v" + CurrentVersion.ToString(3);
            var sections = new Panel[3];
            var nav = new Button[3];
            var names = new [] { UiLanguage.Text("征服设置", "Campaign"), UiLanguage.Text("装备与视野", "Equipment and Sight"), UiLanguage.Text("MOD 检测", "Mod Compatibility") };
            var gold = Color.FromArgb(244,192,96);
            var muted = Color.FromArgb(178,191,207);
            Controls.Add(new Label { Text=UiLanguage.Text("征服配置器", "Conquest Configurator"), Font=new Font(Font.FontFamily,UiLanguage.English ? 11 : 14,FontStyle.Bold),
                ForeColor=gold, AutoSize=true, Location=new Point(14,13) });
            updateButton = new Button { Bounds = new Rectangle(207, 12, 90, 30), FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 8.5f) };
            updateButton.FlatAppearance.BorderSize = 0;
            updateButton.Click += delegate { if (availableUpdate != null) OpenRelease(); else CheckForUpdates(true); };
            Controls.Add(updateButton);
            UpdateButtonText();
            var language = new ComboBox { Bounds = new Rectangle(302, 16, 117, 28),
                DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Language / 语言" };
            language.Items.AddRange(new object[] { "简体中文", "English" });
            language.SelectedIndex = UiLanguage.English ? 1 : 0;
            language.SelectedIndexChanged += delegate
            {
                bool english = language.SelectedIndex == 1;
                BeginInvoke(new Action(() => SelectLanguage(english)));
            };
            Controls.Add(language);
            Action<int> select = delegate(int index) {
                selectedSection = index;
                for (int j=0;j<sections.Length;j++)
                {
                    sections[j].Visible = j == index;
                    nav[j].BackColor = j == index ? gold : Color.FromArgb(49,55,65);
                    nav[j].ForeColor = j == index ? Color.FromArgb(26,30,36) : ForeColor;
                }
                if (index == 2) RefreshMods();
            };
            for (int i=0;i<3;i++)
            {
                int index=i;
                sections[i]=new Panel { Bounds=new Rectangle(16,61+stripHeight,846,588), Visible=false };
                nav[i]=new Button { Text=names[i], Bounds=new Rectangle(436+144*i,11,138,36), FlatStyle=FlatStyle.Flat };
                nav[i].FlatAppearance.BorderSize=0;
                nav[i].Click += delegate { select(index); };
                Controls.Add(nav[i]); Controls.Add(sections[i]);
            }
            grpAI.Parent=sections[0]; grpAI.Location=Point.Empty;
            grpPlayer.Parent=sections[0]; grpPlayer.Location=new Point(434,320);
            var limits=CreateGroupBox(UiLanguage.Text("我方进攻时的敌军兵力  /  单局上限", "Enemy garrison and battle cap"),0,324,412,262);
            var defense=CreateGroupBox(UiLanguage.Text("防守  /  部署与友军", "Defense and friendly AI"),434,0,412,306);
            sections[0].Controls.Add(limits); sections[0].Controls.Add(defense);
            y=28;
            numGarrison=AddNumRow(limits,UiLanguage.Text("敌军开局守军倍率（每个据点）", "Starting garrison per objective"),0.25m,20m,0.25m,2,ref y);
            numResponse=AddNumRow(limits,UiLanguage.Text("敌军丢点后每次反击兵力倍率", "Strength per enemy counterattack"),0.25m,20m,0.25m,2,ref y);
            pointsButton = new Button { Bounds = new Rectangle(16,105,379,34), FlatStyle=FlatStyle.Flat,
                BackColor=Color.FromArgb(58,68,82), ForeColor=gold };
            pointsButton.Click += delegate { EditCampaignPoints(); };
            limits.Controls.Add(pointsButton);
            y=152;
            enemyLimit=AddNumRow(limits,UiLanguage.Text("攻防通用 · 敌军总上限（0 不限）", "Enemy battle cap (0 = unlimited)"),0,999999,1,0,ref y);
            limits.Controls.Add(new Label { Location=new Point(16,191),Size=new Size(380,39),ForeColor=muted,
                Text=UiLanguage.Text("每个敌军 AI 按成功增援次数累计，小队或载具计 1 次。\r\n阵亡不返还名额。敌军资金、指挥点和失败重试仍跟随上方敌军进攻兵力倍率。", "Each successful squad or vehicle reinforcement counts once. Losses do not refund it.\r\nAI funds, command points and retries follow enemy attack strength.") });
            var ratio = new Button { Text = UiLanguage.Text("敌军兵种比例", "Enemy unit proportions"),
                Bounds = new Rectangle(16, 231, 185, 27) };
            ratio.Click += delegate { EditAiRatio(); };
            limits.Controls.Add(ratio);
            var nations = new Button { Text = UiLanguage.Text("多国混编（实验）", "Mixed nations (experimental)"),
                Bounds = new Rectangle(210, 231, 185, 27) };
            nations.Click += delegate { EditAiNations(); };
            limits.Controls.Add(nations);
            y=32;
            defenseMinutes=AddNumRow(defense,UiLanguage.Text("防守部署时间（分钟）", "Defense deployment time (min)"),1,180,1,0,ref y);
            foreach(int value in new [] { 5, 15, 30, 60 })
            {
                int minutes=value;
                var preset=new Button { Text=minutes+UiLanguage.Text(" 分钟", " min"), FlatStyle=FlatStyle.Flat, BackColor=Color.FromArgb(56,64,76),
                    Bounds=new Rectangle(16+96*(defense.Controls.Count-2),70,83,30) };
                preset.FlatAppearance.BorderSize=0;
                preset.Click+=delegate { defenseMinutes.Value=minutes; };
                defense.Controls.Add(preset);
            }
            y=110;
            allyScale=AddNumRow(defense,UiLanguage.Text("友军 AI 守军数量倍率（按预算）", "Friendly garrison budget"),0,20,0.25m,2,ref y);
            defense.Controls.Add(new Label { Text=UiLanguage.Text("据点守军初始等级", "Objective guard veterancy"), AutoSize=true, Location=new Point(16,y+4) });
            allyRank=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Bounds=new Rectangle(270,y,116,25) };
            allyRank.Items.Add(UiLanguage.Text("原版", "Base game"));
            for(int rank=1;rank<=8;rank++) allyRank.Items.Add(UiLanguage.English ? "Level " + rank : rank + " 级");
            defense.Controls.Add(allyRank);
            y+=35;
            allyTanks=AddNumRow(defense,UiLanguage.Text("部署结束托管坦克上限（0 关闭）", "Tank handover limit (0 = off)"),0,100,1,0,ref y);
            defense.Controls.Add(new Label { Text=UiLanguage.Text("仅限己方防守。等级只影响地图预设的 AI 守军。", "Only on defense. Veterancy applies to preset AI guards."),ForeColor=gold,Location=new Point(16,220),AutoSize=true });
            defense.Controls.Add(new Label { Text=UiLanguage.Text("托管需要 Auto Medic，从已部署的玩家坦克中选取，不额外增援。可用 AI 按钮取回控制。仅建议单人使用。", "Tank handover requires Auto Medic. It uses deployed player tanks. Retake control with the AI button. For single player."),ForeColor=muted,Location=new Point(16,246),Size=new Size(380,54) });
            grpWep.Parent=sections[1]; grpWep.Location=Point.Empty; grpWep.Height=395;
            grpGlobal.Parent=sections[1]; grpGlobal.Location=new Point(434,0); grpGlobal.Width=412;
            var tips=CreateGroupBox(UiLanguage.Text("设置说明", "Control scope"),434,206,412,189);
            sections[1].Controls.Add(tips);
            tips.Controls.Add(new Label { Location=new Point(16,32), Size=new Size(375,146),ForeColor=muted,
                Text=UiLanguage.Text("全阵营    使用统一倍率。\r\n按国家    只修改上方选择的两个国家。\r\n\r\n国家归属按装备配置判断，缴获后不会自动切换。共用配置文件的单位可能同时受影响。\r\n\r\n火炮含地面火箭炮。步兵火箭筒单独设置散布，单发抛弃式武器不加快装填。", "All nations uses a shared multiplier. By nation uses the two countries selected above.\r\n\r\nEquipment keeps its original nation after capture. Units may share settings.\r\n\r\nLauncher spread is separate. Disposable weapons cannot reload.") });
            var note=CreateGroupBox(UiLanguage.Text("更换 MOD 后", "When changing mods"),0,414,530,172);
            sections[1].Controls.Add(note);
            note.Controls.Add(new Label { Location=new Point(16,29),Size=new Size(498,132),ForeColor=muted,
                Text=UiLanguage.Text("01    在游戏中启用需要的 MOD，将本 MOD 排在最后，保存后退出游戏。\r\n\r\n02    打开「MOD 检测」查看加载顺序和重叠文件。无需在配置器中手动勾选。\r\n\r\n03    点击「保存并应用到 Mod」重新生成配置，随后启动游戏。", "Enable the desired mods in game. Put this mod last, save the load order and exit.\r\n\r\nUse Mod Compatibility to check overlap and load order.\r\n\r\nSave and Apply to regenerate the files, then restart the game.") });
            var weather = CreateGroupBox(UiLanguage.Text("地图天气", "Map weather"), 550, 414, 296, 172);
            disableMapHaze = new CheckBox
            {
                Text = UiLanguage.Text("关闭地图天气雾霭", "Disable map weather haze"),
                Location = new Point(16,30),
                AutoSize = true
            };
            weather.Controls.Add(disableMapHaze);
            weather.Controls.Add(new Label
            {
                Location = new Point(16,62),
                Size = new Size(266,85),
                ForeColor = muted,
                Text = UiLanguage.Text("关闭天气产生的远景白雾。保留烟幕、战场迷雾和降雨。保存并应用后重启游戏。",
                    "Removes distant haze from weather presets. Smoke, fog of war and rain remain. Apply and restart the game.")
            });
            sections[1].Controls.Add(weather);
            refresh=new Button { Text=UiLanguage.Text("重新检测", "Rescan"),Bounds=new Rectangle(716,0,130,34),FlatStyle=FlatStyle.Flat };
            refresh.Click+=delegate { RefreshMods(); };
            sections[2].Controls.Add(refresh);
            var chooseOptions = new Button
            {
                Text = UiLanguage.Text("选择 options.set", "Select options.set"),
                Bounds = new Rectangle(562,0,146,34),
                FlatStyle = FlatStyle.Flat
            };
            chooseOptions.Click += delegate { ChooseGameOptions(); };
            sections[2].Controls.Add(chooseOptions);
            var cleanupBar = new Panel { Bounds=new Rectangle(16,55,846,52), BackColor=Color.FromArgb(62,51,36) };
            var clearCompat = new Button { Text=UiLanguage.Text("清理第三方兼容文件","Clear mod overrides"),
                Bounds=new Rectangle(6,6,184,40), FlatStyle=FlatStyle.Flat, BackColor=gold,
                ForeColor=Color.FromArgb(35,26,15), Font=new Font(Font.FontFamily,10,FontStyle.Bold) };
            clearCompat.FlatAppearance.BorderSize=0;
            clearCompat.Click += delegate { ClearCompatibility(); };
            cleanupBar.Controls.Add(clearCompat);
            cleanupBar.Controls.Add(new Label { Bounds=new Rectangle(202,5,638,22), ForeColor=Color.White,
                Font=new Font(Font.FontFamily,9,FontStyle.Bold),
                Text=UiLanguage.Text("用过第三方 MOD？重新启用、换用其他 MOD 或改回单独使用前，请先退出游戏并清理。",
                    "Used other mods? Exit and clear before re-enabling, switching or returning to this mod alone.") });
            cleanupBar.Controls.Add(new Label { Bounds=new Rectangle(202,27,638,22), ForeColor=Color.FromArgb(255,211,125),
                Text=UiLanguage.Text("装甲默认全阵营 1 倍，旧设置会保留。MOD 或工具更新后请退出游戏，核对倍率并重新保存应用。",
                    "Armor defaults to 1× for all. After mod or tool updates, exit, check saved values and Save and Apply.") });
            Controls.Add(cleanupBar);
            sections[2].Controls.Add(new Label { Text=UiLanguage.Text("仅刷新国家不会清理旧文件。若启用时闪退，可退出游戏后直接点上方清理按钮。",
                "Refreshing nations leaves old files in place. After a crash, exit the game and clear overrides above."),
                ForeColor=muted, Bounds=new Rectangle(0,3,545,40) });
            report=new TextBox { Multiline=true, ScrollBars=ScrollBars.Both, ReadOnly=true,BackColor=Color.FromArgb(38,42,49),ForeColor=ForeColor,
                BorderStyle=BorderStyle.None, Bounds=new Rectangle(0,47,846,537), MaxLength=0, WordWrap=false };
            sections[2].Controls.Add(report);
            foreach (Button button in new [] {btnApply,applyAndLaunch,btnReset,btnOpenDir}) button.FlatAppearance.BorderSize=0;
            select(selectedSection);
        }

        private bool repeatScan;
        private async void ChooseGameOptions()
        {
            using (var picker = new OpenFileDialog
            {
                Title = UiLanguage.Text("选择游戏存档目录里的 options.set", "Select options.set from the game profile"),
                Filter = "options.set|options.set",
                CheckFileExists = true,
                FileName = "options.set"
            })
            {
                string current = GameProfiles.FindOptions(_modDir);
                if (current != null) picker.InitialDirectory = Path.GetDirectoryName(current);
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (!Path.GetFileName(picker.FileName).Equals("options.set", StringComparison.OrdinalIgnoreCase))
                        throw new IOException(UiLanguage.Text("请选择名为 options.set 的文件。", "Select a file named options.set."));
                    string path = ModInstallation.UserPath(_modDir, GameProfiles.ChoiceFile);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, picker.FileName, Encoding.UTF8);
                    await RefreshNations();
                    RefreshMods();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private async void RefreshMods()
        {
            if (!refresh.Enabled) { repeatScan=true; return; }
            Button scanButton = refresh;
            TextBox scanReport = report;
            bool scanEnglish = UiLanguage.English;
            scanButton.Enabled=false;
            using (var indicator = new ProgressBar { Dock = DockStyle.Bottom, Height = 6,
                Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 24 })
            {
                scanReport.Parent.Controls.Add(indicator);
                indicator.BringToFront();
                report.Text=UiLanguage.Text("正在读取游戏启用列表和资源包目录…", "Reading mod load order and archives…");
                try
                {
                    string result = await System.Threading.Tasks.Task.Run(() =>
                    {
                        bool previousLanguage = UiLanguage.English;
                        try
                        {
                            UiLanguage.English = scanEnglish;
                            return ModBuilder.Compatibility(_modDir);
                        }
                        finally { UiLanguage.English = previousLanguage; }
                    });
                    if (!scanReport.IsDisposed) scanReport.Text=result;
                }
                catch (Exception ex) { if (!scanReport.IsDisposed) scanReport.Text=UiLanguage.Text("检测失败  ", "Scan failed: ")+ex.Message; }
                finally
                {
                    if (!scanButton.IsDisposed)
                    {
                        scanButton.Enabled=true;
                        if (repeatScan) { repeatScan=false; RefreshMods(); }
                    }
                }
            }
        }

        private GroupBox CreateGroupBox(string title, int x, int y, int w, int h)
        {
            return new GroupBox
            {
                Text = title,
                Location = new Point(x, y),
                Size = new Size(w, h),
                ForeColor = Color.FromArgb(220, 226, 234),
                BackColor = Color.FromArgb(38, 41, 47)
            };
        }

        private NumericUpDown AddNumRow(Control parent, string label, decimal min, decimal max, decimal inc, int decimals, ref int y)
        {
            var lbl = new Label { Text = label, Location = new Point(16, y + 4), AutoSize = true };
            var num = new NumericUpDown
            {
                Location = new Point(270, y),
                Width = 116,
                Minimum = min,
                Maximum = max,
                Increment = inc,
                DecimalPlaces = decimals
            };
            parent.Controls.Add(lbl);
            parent.Controls.Add(num);
            y += 35;
            return num;
        }

        private void AddWeaponRow(Control parent, int index, string title, out NumericUpDown player, out NumericUpDown enemy)
        {
            int y = 119 + (index % 6) * 34 + (index % 6 >= 3 ? 6 : 0);
            rowTitles[index] = new Label { Text = title, Location = new Point(16, y + 4), AutoSize = true };
            parent.Controls.Add(rowTitles[index]);
            var mode = new ComboBox { Location = new Point(120, y), Width = 94,
                DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = title + UiLanguage.Text("控制范围", "Scope") };
            mode.Items.AddRange(new object[] { UiLanguage.Text("全阵营", "All nations"), UiLanguage.Text("按国家", "By nation") });
            mode.SelectedIndex = 0;
            modes[index] = mode;
            parent.Controls.Add(mode);
            player = AddCompactNum(parent, null, 139, y);
            enemy = AddCompactNum(parent, null, 232, y);
            player.Maximum = enemy.Maximum = ModConfig.StatLimit(index);
            player.AccessibleName = title + UiLanguage.Text("统一或己方倍率", "All or player multiplier");
            enemy.AccessibleName = title + UiLanguage.Text("敌方倍率", "Enemy multiplier");
            playerValues[index] = player;
            enemyValues[index] = enemy;
            mode.SelectedIndexChanged += delegate { UpdateWeaponModeUI(); };
        }

        private NumericUpDown AddCompactNum(Control parent, string label, int x, int y)
        {
            var lbl = new Label { Text = label, Location = new Point(x, y + 4), AutoSize = true };
            var num = new NumericUpDown
            {
                Location = new Point(x + 92, y),
                Width = 76,
                Minimum = 0.25m,
                Maximum = ModConfig.MaxRangeAccuracy,
                Increment = 0.10m,
                DecimalPlaces = 2
            };
            if (label != null) parent.Controls.Add(lbl);
            parent.Controls.Add(num);
            return num;
        }

        private NumericUpDown AddIntCompact(Control parent, string label, int x, int y, int min, int max, int inc)
        {
            var lbl = new Label { Text = label, Location = new Point(x, y + 4), AutoSize = true };
            var num = new NumericUpDown
            {
                Location = new Point(x + 104, y),
                Width = 82,
                Minimum = min,
                Maximum = max,
                Increment = inc,
                DecimalPlaces = 0
            };
            parent.Controls.Add(lbl);
            parent.Controls.Add(num);
            return num;
        }

        private void UpdateIntervalHint()
        {
            double s = (double)numWaveInterval.Value;
            lblIntervalHint.Text = string.Format(CultureInfo.InvariantCulture,
                UiLanguage.Text("估算波次间隔: 约 {0:0.0} ~ {1:0.0} 分钟/波", "Estimated wave interval: {0:0.0}–{1:0.0} min"), 2.0 * s, 5.0 * s);
        }

        private void UpdateWeaponModeUI()
        {
            bool split = false;
            for (int i = 0; i < modes.Length; i++)
            {
                enemyValues[i].Enabled = modes[i].SelectedIndex == 1;
                split |= enemyValues[i].Enabled;
            }
            for (int i = 0; i < armorModes.Length; i++)
            {
                armorOther[i].Enabled = armorModes[i].SelectedIndex == 1;
                split |= armorOther[i].Enabled;
            }
            cmbPlayerNation.Enabled = split || noSpread.SelectedIndex == 1 || launcherSpread.SelectedIndex == 1;
            cmbEnemyNation.Enabled = split;
            bool gAcc = chkGlobalAcc.Checked;
            numPGlobalAcc.Enabled = gAcc;
            numEGlobalAcc.Enabled = gAcc;
        }

        private void CheckPakStatus()
        {
            string pak1 = ModBuilder.FindPak(_modDir, "gamelogic.pak");
            string pak2 = ModBuilder.FindPak(_modDir, "properties.pak");
            if (pak1 != null && pak2 != null)
            {
                lblStatus.ForeColor = Color.FromArgb(130, 210, 150);
                lblStatus.Text = UiLanguage.Text("已检测到游戏原版资源 (gamelogic.pak & properties.pak)，可直接应用。", "Game archives found. Ready to apply.");
            }
            else
            {
                lblStatus.ForeColor = Color.FromArgb(245, 120, 110);
                lblStatus.Text = UiLanguage.Text("未找到游戏资源。请从工坊下载目录或游戏 mods 目录运行。", "Game archives missing. Run from the Workshop download or the local mods folder.");
            }
        }

        private void LoadConfigToUI(ModConfig cfg)
        {
            disableMapHaze.Checked = cfg.DisableMapHaze;
            allyRank.SelectedIndex=cfg.AllyRank;
            allyTanks.Value=cfg.AllyTanks;
            defenseMinutes.Value = cfg.DefenseMinutes;
            Array.Copy(cfg.CampaignPoints, campaignPoints, campaignPoints.Length);
            UpdatePointsButton();
            enemyLimit.Value = cfg.EnemyUnitLimit;
            allyScale.Value = (decimal)cfg.AllyDefenseScale;
            numGarrison.Value = (decimal)cfg.EnemyGarrisonScale;
            numResponse.Value = (decimal)cfg.EnemyResponseScale;
            numEnemyScale.Value = (decimal)cfg.EnemyScale;
            numWaveScale.Value = (decimal)cfg.AttackWaveScale;
            numWaveInterval.Value = (decimal)cfg.WaveIntervalScale;
            numCounterScale.Value = (decimal)cfg.CounterattackScale;
            numSpawnIntervalMs.Value = cfg.SpawnIntervalMs;
            chkAllTech.Checked = cfg.AllTechUnlock;
            cmbUnitBias.SelectedIndex = cfg.UnitBiasMode;
            aiRatioEnabled = cfg.AiRatioEnabled;
            aiTankPercent = cfg.AiTankPercent;
            aiGunPercent = cfg.AiGunPercent;
            aiInfantryPercent = cfg.AiInfantryPercent;
            aiNationMask = cfg.AiNationMask;

            chkPlayerAllTech.Checked = cfg.PlayerAllTechUnlock;
            cmbVeteranCap.SelectedIndex = cfg.VeteranCap - 8;
            numStageCP.Value = cfg.PlayerStageCP;
            numGlobalMaxCP.Value = cfg.PlayerGlobalMaxCP;
            numStartMP.Value = cfg.PlayerStartMP;
            numStartAP.Value = cfg.PlayerStartAP;
            numStartSP.Value = cfg.PlayerStartSP;
            numStartRP.Value = cfg.PlayerStartRP;
            numAmmoRadius.Value = cfg.AmmoTruckRadius;
            chkAmmoUnlimited.Checked = cfg.AmmoTruckUnlimited;

            for (int i = 0; i < 22; i++)
            {
                modes[i+6].SelectedIndex = cfg.ByNation[i] ? 1 : 0;
                playerValues[i+6].Value = (decimal)cfg.Own[i];
                enemyValues[i+6].Value = (decimal)cfg.Other[i];
            }
            modes[0].SelectedIndex = cfg.SplitTankRange ? 1 : 0;
            modes[1].SelectedIndex = cfg.SplitTankAcc ? 1 : 0;
            modes[2].SelectedIndex = cfg.SplitTankReload ? 1 : 0;
            modes[3].SelectedIndex = cfg.SplitArtyRange ? 1 : 0;
            modes[4].SelectedIndex = cfg.SplitArtyAcc ? 1 : 0;
            modes[5].SelectedIndex = cfg.SplitArtyReload ? 1 : 0;
            SelectCountries(cfg.PlayerNation, cfg.EnemyNation);

            numPTankRange.Value = (decimal)cfg.PlayerTankRange;
            numPTankAcc.Value = (decimal)cfg.PlayerTankAcc;
            numPTankReload.Value = (decimal)cfg.PlayerTankReload;
            numPArtyRange.Value = (decimal)cfg.PlayerArtyRange;
            numPArtyAcc.Value = (decimal)cfg.PlayerArtyAcc;
            numPArtyReload.Value = (decimal)cfg.PlayerArtyReload;

            numETankRange.Value = (decimal)cfg.EnemyTankRange;
            numETankAcc.Value = (decimal)cfg.EnemyTankAcc;
            numETankReload.Value = (decimal)cfg.EnemyTankReload;
            numEArtyRange.Value = (decimal)cfg.EnemyArtyRange;
            numEArtyAcc.Value = (decimal)cfg.EnemyArtyAcc;
            numEArtyReload.Value = (decimal)cfg.EnemyArtyReload;

            for (int i = 0; i < 3; i++)
            {
                armorModes[i].SelectedIndex = cfg.ArmorSplit[i] ? 1 : 0;
                armorOwn[i].Value = (decimal)cfg.ArmorOwn[i];
                armorOther[i].Value = (decimal)cfg.ArmorOther[i];
                visionManual[i].Value = (decimal)cfg.VisionManual[i];
                visionSync[i].Checked = cfg.VisionSync[i];
                RefreshVision(i);
            }
            launcherSpread.SelectedIndex = cfg.LauncherSpreadMode;
            noSpread.SelectedIndex = cfg.NoSpreadMode;
            chkGlobalAcc.Checked = cfg.EnableGlobalDiffAcc;
            numPGlobalAcc.Value = (decimal)cfg.PlayerGlobalAcc;
            numEGlobalAcc.Value = (decimal)cfg.EnemyGlobalAcc;
        }

        private ModConfig ReadConfigFromUI()
        {
            var cfg = new ModConfig
            {
                AllyRank=allyRank.SelectedIndex,
                AllyTanks=(int)allyTanks.Value,
                DefenseMinutes = (int)defenseMinutes.Value,
                DisableMapHaze = disableMapHaze.Checked,
                EnemyUnitLimit = (int)enemyLimit.Value,
                AllyDefenseScale = (double)allyScale.Value,
                EnemyGarrisonScale = (double)numGarrison.Value,
                EnemyResponseScale = (double)numResponse.Value,
                EnemyScale = (double)numEnemyScale.Value,
                AttackWaveScale = (double)numWaveScale.Value,
                WaveIntervalScale = (double)numWaveInterval.Value,
                CounterattackScale = (double)numCounterScale.Value,
                SpawnIntervalMs = (int)numSpawnIntervalMs.Value,
                AllTechUnlock = chkAllTech.Checked,
                UnitBiasMode = cmbUnitBias.SelectedIndex,
                AiRatioEnabled = aiRatioEnabled,
                AiTankPercent = aiTankPercent,
                AiGunPercent = aiGunPercent,
                AiInfantryPercent = aiInfantryPercent,
                AiNationMask = aiNationMask,

                PlayerAllTechUnlock = chkPlayerAllTech.Checked,
                VeteranCap = 8 + cmbVeteranCap.SelectedIndex,
                PlayerStageCP = (int)numStageCP.Value,
                PlayerGlobalMaxCP = (int)numGlobalMaxCP.Value,
                PlayerStartMP = (int)numStartMP.Value,
                PlayerStartAP = (int)numStartAP.Value,
                PlayerStartSP = (int)numStartSP.Value,
                PlayerStartRP = (int)numStartRP.Value,
                AmmoTruckRadius = (int)numAmmoRadius.Value,
                AmmoTruckUnlimited = chkAmmoUnlimited.Checked,

                SplitTankRange = modes[0].SelectedIndex == 1,
                SplitTankAcc = modes[1].SelectedIndex == 1,
                SplitTankReload = modes[2].SelectedIndex == 1,
                SplitArtyRange = modes[3].SelectedIndex == 1,
                SplitArtyAcc = modes[4].SelectedIndex == 1,
                SplitArtyReload = modes[5].SelectedIndex == 1,
                PlayerNation = NationCodes[Math.Max(0, cmbPlayerNation.SelectedIndex)],
                EnemyNation = NationCodes[Math.Max(0, cmbEnemyNation.SelectedIndex)],
                PlayerTankRange = (double)numPTankRange.Value,
                PlayerTankAcc = (double)numPTankAcc.Value,
                PlayerTankReload = (double)numPTankReload.Value,
                PlayerArtyRange = (double)numPArtyRange.Value,
                PlayerArtyAcc = (double)numPArtyAcc.Value,
                PlayerArtyReload = (double)numPArtyReload.Value,
                EnemyTankRange = (double)numETankRange.Value,
                EnemyTankAcc = (double)numETankAcc.Value,
                EnemyTankReload = (double)numETankReload.Value,
                EnemyArtyRange = (double)numEArtyRange.Value,
                EnemyArtyAcc = (double)numEArtyAcc.Value,
                EnemyArtyReload = (double)numEArtyReload.Value,
                LauncherSpreadMode = launcherSpread.SelectedIndex,
                NoSpreadMode = noSpread.SelectedIndex,
                EnableGlobalDiffAcc = chkGlobalAcc.Checked,
                PlayerGlobalAcc = (double)numPGlobalAcc.Value,
                EnemyGlobalAcc = (double)numEGlobalAcc.Value
            };
            for (int i = 0; i < 22; i++)
            {
                cfg.ByNation[i] = modes[i+6].SelectedIndex == 1;
                cfg.Own[i] = (double)playerValues[i+6].Value;
                cfg.Other[i] = (double)enemyValues[i+6].Value;
            }
            for (int i = 0; i < 3; i++)
            {
                cfg.ArmorSplit[i] = armorModes[i].SelectedIndex == 1;
                cfg.ArmorOwn[i] = (double)armorOwn[i].Value;
                cfg.ArmorOther[i] = (double)armorOther[i].Value;
                cfg.VisionSync[i] = visionSync[i].Checked;
                cfg.VisionManual[i] = (double)visionManual[i].Value;
            }
            Array.Copy(campaignPoints, cfg.CampaignPoints, campaignPoints.Length);
            return cfg;
        }

        private void BtnApply_Click(object sender, EventArgs e)
        {
            ApplySettings(false);
        }

        private void ClearCompatibility()
        {
            var games = Process.GetProcessesByName("call_to_arms");
            foreach (var game in games) game.Dispose();
            if (games.Length != 0) {
                MessageBox.Show(this, UiLanguage.Text("请先完全退出游戏。","Exit the game first."));
                return;
            }
            if (MessageBox.Show(this,UiLanguage.Text(
                "清理会暂时移除装甲和视野覆盖，保留已保存的参数，不修改其他 MOD 或存档。可与 West-81 同时启用，随后重新应用参数。继续吗？",
                "Clear compatibility files and temporarily remove armor and sight overrides? Settings, other mods and saves are preserved. Enable both mods together, then reapply."),
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question) != DialogResult.Yes) return;
            try {
                string result = ApplyWithProgress(null, true);
                if (report.Visible) RefreshMods();
                MessageBox.Show(this, UiLanguage.Text("清理完成。现在可同时启用 West-81 等模组和本 MOD，本 MOD 放最后。应用后退出游戏，核对国家并保存应用，以恢复装甲和视野设置。","Enable other mods and this mod together, with this mod last. Apply in game, exit, check nations and click Save and Apply to restore armor and sight settings.") + Environment.NewLine + result);
            }
            catch (Exception ex) { MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error); }
        }

        private string ApplyWithProgress(ModConfig cfg, bool baseOnly = false)
        {
            bool english = UiLanguage.English;
            string result = null;
            Exception failure = null;
            bool running = true;
            using (var dialog = new Form {
                Text = UiLanguage.Text("正在应用配置", "Applying settings"),
                ClientSize = new Size(460, 116), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, ControlBox = false,
                ShowInTaskbar = false, BackColor = BackColor, ForeColor = ForeColor, Font = Font
            })
            {
                var stage = new Label { Bounds = new Rectangle(20, 15, 420, 48),
                    TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.White };
                dialog.Controls.Add(stage);
                dialog.Controls.Add(new ProgressBar { Bounds = new Rectangle(20, 70, 420, 18),
                    Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 24 });
                dialog.FormClosing += delegate(object sender, FormClosingEventArgs e) { e.Cancel = running; };
                dialog.Shown += async delegate {
                    IProgress<string> updates = new Progress<string>(message => {
                        if (!stage.IsDisposed) stage.Text = message;
                    });
                    try
                    {
                        result = await System.Threading.Tasks.Task.Run(() => {
                            bool savedLanguage = UiLanguage.English;
                            try
                            {
                                UiLanguage.English = english;
                                if (baseOnly) return ModBuilder.ClearCompatibility(_modDir, updates.Report);
                                return ModBuilder.ApplyAll(_modDir, cfg, updates.Report);
                            }
                            finally { UiLanguage.English = savedLanguage; }
                        });
                    }
                    catch (Exception ex) { failure = ex; }
                    finally { running = false; dialog.Close(); }
                };
                dialog.ShowDialog(this);
            }
            if (failure != null) throw new IOException(failure.Message, failure);
            return result;
        }

        private void ApplySettings(bool launch)
        {
            if (readingNations) { lblStatus.Text = UiLanguage.Text("请等待国家读取完成后再应用。","Wait for the nation list before applying."); return; }
            try
            {
                ModConfig cfg = ReadConfigFromUI();
                if (cfg.SplitByNation && Array.Exists(ModConfig.Members(cfg.PlayerNation), code => ModConfig.Includes(cfg.EnemyNation, code)))
                {
                    MessageBox.Show(UiLanguage.Text("按国家分敌我控制时，双方不能包含同一个国家。", "Select non-overlapping player and enemy nations."), UiLanguage.Text("提示", "Check settings"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (launch || ModInstallation.WorkshopSteamApps(_modDir) != null)
                {
                    var running = Process.GetProcessesByName("call_to_arms");
                    foreach (var game in running) game.Dispose();
                    if (running.Length > 0)
                    {
                        MessageBox.Show(this, UiLanguage.Text("请先退出游戏，再应用配置。", "Exit the game before applying settings."),
                            Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }
                string msg = ApplyWithProgress(cfg);
                msg += DefenseResearch.OnApply(this,_modDir,cfg.PlayerAllTechUnlock);
                if (cfg.AllyRank>0 || cfg.AllyTanks>0)
                    msg += UiLanguage.Text("\r\n更换地图 MOD 或关闭 Auto Medic 前，请先关闭守军等级与坦克托管并应用。", "\r\nDisable guard veterancy and tank handover before changing map mods or disabling Auto Medic.");
                if (report.Visible) RefreshMods();
                lblStatus.ForeColor = Color.FromArgb(130, 220, 155);
                lblStatus.Text = msg.Split('\r')[0];
                if (launch)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo("steam://rungameid/400750") { UseShellExecute = true });
                        lblStatus.Text = UiLanguage.Text("设置已应用，正在通过 Steam 启动。", "Settings applied. Launching via Steam.");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, UiLanguage.Text("设置已应用，但 Steam 未能启动游戏。", "Settings saved, but Steam could not launch the game.") +
                            Environment.NewLine + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                else
                {
                    MessageBox.Show(msg, UiLanguage.Text("应用成功", "Settings applied"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                lblStatus.ForeColor = Color.FromArgb(245, 110, 110);
                lblStatus.Text = UiLanguage.Text("应用失败: ", "Apply failed: ") + ex.Message;
                MessageBox.Show(UiLanguage.Text("应用失败：\r\n", "Apply failed:\r\n") + ex.Message, UiLanguage.Text("错误", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnReset_Click(object sender, EventArgs e)
        {
            var def = new ModConfig
            {
                EnemyScale = 5.0,
                AttackWaveScale = 1.0,
                WaveIntervalScale = 1.0,
                CounterattackScale = 1.5,
                SpawnIntervalMs = 500,
                AllTechUnlock = true,
                UnitBiasMode = 1,
                PlayerAllTechUnlock = true,
                PlayerStageCP = 200,
                PlayerGlobalMaxCP = 1200,
                PlayerStartMP = 3000,
                PlayerStartAP = 5000,
                PlayerStartSP = 10,
                PlayerStartRP = 999,
                AmmoTruckRadius = 30,
                AmmoTruckUnlimited = true,

            };
            LoadConfigToUI(def);
            UpdateIntervalHint();
            UpdateWeaponModeUI();
            lblStatus.ForeColor = Color.FromArgb(235, 200, 110);
            lblStatus.Text = UiLanguage.Text("已重置界面参数，请点击【保存并应用到 Mod】生效。", "Defaults loaded. Select Save and Apply to write changes.");
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool apply = args.Length > 0 && args[0].Equals("--apply", StringComparison.OrdinalIgnoreCase);
            bool explicitPath = args.Length == 2 && args[0].Equals("--mod-dir", StringComparison.OrdinalIgnoreCase);
            string modDir = explicitPath ? args[1] : AppDomain.CurrentDomain.BaseDirectory;
            if (!explicitPath && !ModInstallation.ValidFolder(modDir))
                modDir = ModInstallation.Locate(!apply);
            if (!ModInstallation.ValidFolder(modDir))
            {
                if (explicitPath) MessageBox.Show("模组目录无效 / Invalid mod folder.");
                Environment.ExitCode = 1;
                return;
            }
            modDir = new DirectoryInfo(modDir).FullName.TrimEnd(Path.DirectorySeparatorChar);
            if (apply)
            {
                Console.WriteLine(ModBuilder.ApplyAll(modDir, ModInstallation.LoadConfig(modDir)));
                return;
            }
            Application.Run(new MainForm(modDir));
        }
    }
}
