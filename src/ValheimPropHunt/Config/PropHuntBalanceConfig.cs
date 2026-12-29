using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
#if !UNIT_TESTS
using System.Runtime.CompilerServices;
using BepInEx;
#endif

namespace ValheimPropHunt.Config
{
    /// <summary>
    /// Live-editable gameplay balance parameters for ValheimPropHunt v1.6.0.
    /// Defaults preserve existing v1.5 gameplay values and add v1.6 twist and AI 2.0 parameters.
    /// </summary>
    public sealed class PropHuntBalanceData
    {
        public int SchemaVersion { get; set; } = 1;

        // Tackle (Ankle-Biter)
        public float TackleDashDistance { get; set; } = 4.2f;
        public float TackleLungeDurationSec { get; set; } = 0.12f;
        public float TackleHitRadiusMeters { get; set; } = 3.2f;
        public float TackleSlowMultiplier { get; set; } = 0.20f;
        public float TacklePushForce { get; set; } = 12f;

        // Odin's Ravens (Hugin & Munin)
        public float MuninCampRadiusMeters { get; set; } = 2.5f;
        public float MuninVisitDurationSec { get; set; } = 6.0f;
        public float MuninSurvivalScoreBonus { get; set; } = 40f;
        public float HuginBaitCooldownSec { get; set; } = 20.0f;

        // Forsaken Surges
        public float ForsakenHiderNearChargePerSec { get; set; } = 4.0f;
        public float ForsakenSeekerPassiveChargePerSec { get; set; } = 1.5f;
        public float ForsakenTauntChargeGain { get; set; } = 25f;
        public float ForsakenHitChargeGain { get; set; } = 40f;
        public float ForsakenTackleChargeGain { get; set; } = 35f;
        public float EikthyrSpeedMultiplier { get; set; } = 1.22f;
        public float BonemassWhiffMultiplier { get; set; } = 0.40f;

        // Portals & Mead
        public float PortalCooldownSec { get; set; } = 12.0f;
        public float PortalArrivalOffsetMeters { get; set; } = 2.2f;
        public float MeadCooldownSec { get; set; } = 25.0f;
        public float MeadBuffDurationSec { get; set; } = 8.0f;
        public float LightfootJumpMultiplier { get; set; } = 1.45f;
        public float RatatoskSpeedMultiplier { get; set; } = 1.18f;

        // Freeze Tag & Speed Cap
        public float FreezeTagThawRadiusMeters { get; set; } = 3.0f;
        public float FreezeTagThawDurationSec { get; set; } = 2.0f;
        public float MaxHiderSpeedMultiplier { get; set; } = 1.55f;

        // Bots (AI Seeker & AI Hider)
        public float BotSeekerSpeed { get; set; } = 5.8f;
        public float BotSeekerVisionRange { get; set; } = 9.0f;
        public float BotSeekerSwingCooldownSec { get; set; } = 2.2f;
        public float BotHiderScurrySpeed { get; set; } = 5.2f;
        public float BotHiderFleeSpeed { get; set; } = 6.6f;
        public float BotHiderSmokeFleeCooldownSec { get; set; } = 10.0f;
        public float WispHuntBotVisionRange { get; set; } = 5.5f;
        public float FogBotVisionRange { get; set; } = 6.5f;

        // Guess Who Mode
        public int GuessWhoDefaultNpcCount { get; set; } = 30;
        public float GuessWhoBodySwapRangeMeters { get; set; } = 5.0f;
        public float GuessWhoBodySwapCooldownSec { get; set; } = 4.0f;
        public float GuessWhoInnocentWhiffMultiplier { get; set; } = 1.5f;
        public float GuessWhoScatterRadiusMeters { get; set; } = 10.0f;
        public float GuessWhoScatterDurationSec { get; set; } = 3.5f;
        public int GuessWhoTaskCount { get; set; } = 3;
        public float GuessWhoTaskScoreBonus { get; set; } = 30f;
        public float GuessWhoNpcJogChance { get; set; } = 0.14f;
        public float GuessWhoNpcSocialClusterChance { get; set; } = 0.25f;
        public float GuessWhoNpcFakeTaskChance { get; set; } = 0.22f;

        // Valheim 1.0 Signature Twists (v1.6.0)
        public float FootprintLifetimeSec { get; set; } = 3.5f;
        public float HearthDryRadiusMeters { get; set; } = 4.0f;
        public float MirageSwapCooldownSec { get; set; } = 18.0f;
        public float BeehiveDistractionDurationSec { get; set; } = 2.5f;
        public float WardBellCooldownSec { get; set; } = 35.0f;
        public float WardBellRadiusMeters { get; set; } = 11.0f;
        public float WardBellForsakenGrant { get; set; } = 35.0f;

        public PropHuntBalanceData Clone()
        {
            return new PropHuntBalanceData
            {
                SchemaVersion = SchemaVersion,
                TackleDashDistance = TackleDashDistance,
                TackleLungeDurationSec = TackleLungeDurationSec,
                TackleHitRadiusMeters = TackleHitRadiusMeters,
                TackleSlowMultiplier = TackleSlowMultiplier,
                TacklePushForce = TacklePushForce,
                MuninCampRadiusMeters = MuninCampRadiusMeters,
                MuninVisitDurationSec = MuninVisitDurationSec,
                MuninSurvivalScoreBonus = MuninSurvivalScoreBonus,
                HuginBaitCooldownSec = HuginBaitCooldownSec,
                ForsakenHiderNearChargePerSec = ForsakenHiderNearChargePerSec,
                ForsakenSeekerPassiveChargePerSec = ForsakenSeekerPassiveChargePerSec,
                ForsakenTauntChargeGain = ForsakenTauntChargeGain,
                ForsakenHitChargeGain = ForsakenHitChargeGain,
                ForsakenTackleChargeGain = ForsakenTackleChargeGain,
                EikthyrSpeedMultiplier = EikthyrSpeedMultiplier,
                BonemassWhiffMultiplier = BonemassWhiffMultiplier,
                PortalCooldownSec = PortalCooldownSec,
                PortalArrivalOffsetMeters = PortalArrivalOffsetMeters,
                MeadCooldownSec = MeadCooldownSec,
                MeadBuffDurationSec = MeadBuffDurationSec,
                LightfootJumpMultiplier = LightfootJumpMultiplier,
                RatatoskSpeedMultiplier = RatatoskSpeedMultiplier,
                FreezeTagThawRadiusMeters = FreezeTagThawRadiusMeters,
                FreezeTagThawDurationSec = FreezeTagThawDurationSec,
                MaxHiderSpeedMultiplier = MaxHiderSpeedMultiplier,
                BotSeekerSpeed = BotSeekerSpeed,
                BotSeekerVisionRange = BotSeekerVisionRange,
                BotSeekerSwingCooldownSec = BotSeekerSwingCooldownSec,
                BotHiderScurrySpeed = BotHiderScurrySpeed,
                BotHiderFleeSpeed = BotHiderFleeSpeed,
                BotHiderSmokeFleeCooldownSec = BotHiderSmokeFleeCooldownSec,
                WispHuntBotVisionRange = WispHuntBotVisionRange,
                FogBotVisionRange = FogBotVisionRange,
                GuessWhoDefaultNpcCount = GuessWhoDefaultNpcCount,
                GuessWhoBodySwapRangeMeters = GuessWhoBodySwapRangeMeters,
                GuessWhoBodySwapCooldownSec = GuessWhoBodySwapCooldownSec,
                GuessWhoInnocentWhiffMultiplier = GuessWhoInnocentWhiffMultiplier,
                GuessWhoScatterRadiusMeters = GuessWhoScatterRadiusMeters,
                GuessWhoScatterDurationSec = GuessWhoScatterDurationSec,
                GuessWhoTaskCount = GuessWhoTaskCount,
                GuessWhoTaskScoreBonus = GuessWhoTaskScoreBonus,
                GuessWhoNpcJogChance = GuessWhoNpcJogChance,
                GuessWhoNpcSocialClusterChance = GuessWhoNpcSocialClusterChance,
                GuessWhoNpcFakeTaskChance = GuessWhoNpcFakeTaskChance,
                FootprintLifetimeSec = FootprintLifetimeSec,
                HearthDryRadiusMeters = HearthDryRadiusMeters,
                MirageSwapCooldownSec = MirageSwapCooldownSec,
                BeehiveDistractionDurationSec = BeehiveDistractionDurationSec,
                WardBellCooldownSec = WardBellCooldownSec,
                WardBellRadiusMeters = WardBellRadiusMeters,
                WardBellForsakenGrant = WardBellForsakenGrant
            };
        }
    }

    /// <summary>
    /// Hot-reloadable, zero-dependency pure-C# Live Balance Config manager for ValheimPropHunt v1.5.0.
    /// </summary>
    public static class PropHuntBalanceConfig
    {
        public const string BalanceFileName = "PropHuntBalance.json";
        public const int MaxDecompressedBytes = 262144;
        private const int MaxJsonDepth = 32;
        private const long ReloadDebounceTicks = 350L * TimeSpan.TicksPerMillisecond;
        private const long SelfWriteSuppressTicks = 600L * TimeSpan.TicksPerMillisecond;

        private static readonly object SyncLock = new object();
        private static PropHuntBalanceData _current = new PropHuntBalanceData();
        private static FileSystemWatcher _watcher;
        private static string _watchedConfigRoot;
        private static bool _reloadPending;
        private static long _lastChangeUtcTicks;
        private static long _ignoreWatcherUntilUtcTicks;

        public static PropHuntBalanceData Current
        {
            get
            {
                lock (SyncLock)
                {
                    return _current;
                }
            }
        }

        public static event Action<PropHuntBalanceData> OnBalanceChanged;

        internal static string ResolveConfigRoot(string configRoot)
        {
            if (!string.IsNullOrWhiteSpace(configRoot))
            {
                return configRoot.Trim();
            }

#if !UNIT_TESTS
            try
            {
                string bepPath = ReadBepInExConfigPathSafe();
                if (!string.IsNullOrWhiteSpace(bepPath))
                {
                    return bepPath;
                }
            }
            catch
            {
                // Unit test or headless host without BepInEx initialized.
            }
#endif

            return Path.Combine("BepInEx", "config");
        }

#if !UNIT_TESTS
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string ReadBepInExConfigPathSafe()
        {
            return Paths.ConfigPath ?? string.Empty;
        }
#endif

        public static string GetBalanceFilePath(string configRoot = null)
        {
            return Path.Combine(ResolveConfigRoot(configRoot), "ValheimPropHunt", BalanceFileName);
        }

        public static void Initialize(string configRoot = null)
        {
            DisposeWatcher();

            string filePath = GetBalanceFilePath(configRoot);
            string directory = Path.GetDirectoryName(filePath);

            try
            {
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                if (!File.Exists(filePath))
                {
                    PropHuntBalanceData defaults = Sanitize(new PropHuntBalanceData());
                    WriteFileSafely(filePath, SerializeToJson(defaults));
                }
            }
            catch
            {
                // Ignore filesystem errors in read-only or headless contexts.
            }

            if (!ReloadFromDisk(out _, configRoot))
            {
                PropHuntBalanceData fallback = Sanitize(new PropHuntBalanceData());
                lock (SyncLock)
                {
                    _current = fallback;
                }
            }

            StartWatcher(configRoot, directory);
        }

        public static void PollPendingReload()
        {
            string rootToReload = null;
            lock (SyncLock)
            {
                if (!_reloadPending)
                {
                    return;
                }

                long elapsed = DateTime.UtcNow.Ticks - _lastChangeUtcTicks;
                if (elapsed < ReloadDebounceTicks)
                {
                    return;
                }

                _reloadPending = false;
                rootToReload = _watchedConfigRoot;
            }

            ReloadFromDisk(out _, rootToReload);
        }

        public static void DisposeWatcher()
        {
            FileSystemWatcher oldWatcher;
            lock (SyncLock)
            {
                oldWatcher = _watcher;
                _watcher = null;
                _watchedConfigRoot = null;
                _reloadPending = false;
                _lastChangeUtcTicks = 0L;
            }

            if (oldWatcher != null)
            {
                try
                {
                    oldWatcher.EnableRaisingEvents = false;
                    oldWatcher.Dispose();
                }
                catch
                {
                    // Ignore disposal errors.
                }
            }
        }

        public static bool ReloadFromDisk(out string status, string configRoot = null)
        {
            string filePath = GetBalanceFilePath(configRoot);
            if (!File.Exists(filePath))
            {
                status = $"Balance file not found at '{filePath}'.";
                return false;
            }

            string json;
            try
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    json = reader.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                status = $"Failed to read balance file '{filePath}': {ex.Message}";
                return false;
            }

            if (!TryDeserializeFromJson(json, out PropHuntBalanceData parsed, out string parseError))
            {
                status = $"Invalid balance JSON in '{filePath}': {parseError}";
                return false;
            }

            PropHuntBalanceData sanitized = Sanitize(parsed);
            lock (SyncLock)
            {
                _current = sanitized;
            }

            OnBalanceChanged?.Invoke(sanitized);
            status = $"Reloaded Prop Hunt balance config (schema v{sanitized.SchemaVersion}).";
            return true;
        }

        public static void SetMaxHiderSpeedMultiplierInMemory(float value)
        {
            float clamped = ClampFloat(value, 1.05f, 2.50f, 1.55f);
            PropHuntBalanceData updated;
            lock (SyncLock)
            {
                if (Math.Abs(_current.MaxHiderSpeedMultiplier - clamped) < 0.0001f)
                {
                    return;
                }

                updated = _current.Clone();
                updated.MaxHiderSpeedMultiplier = clamped;
                _current = updated;
            }

            OnBalanceChanged?.Invoke(updated);
        }

        public static bool ApplyData(PropHuntBalanceData data, bool saveToDisk, out string status, string configRoot = null)
        {
            if (data == null)
            {
                status = "Balance data cannot be null.";
                return false;
            }

            PropHuntBalanceData sanitized = Sanitize(data);
            if (saveToDisk)
            {
                string filePath = GetBalanceFilePath(configRoot);
                try
                {
                    WriteFileSafely(filePath, SerializeToJson(sanitized));
                }
                catch (Exception ex)
                {
                    status = $"Failed to save balance file '{filePath}': {ex.Message}";
                    return false;
                }
            }

            lock (SyncLock)
            {
                _current = sanitized;
            }

            OnBalanceChanged?.Invoke(sanitized);
            status = saveToDisk
                ? $"Applied and saved Prop Hunt balance config (schema v{sanitized.SchemaVersion})."
                : $"Applied Prop Hunt balance config in memory (schema v{sanitized.SchemaVersion}).";
            return true;
        }

        public static bool ResetToDefaults(bool saveToDisk, out string status, string configRoot = null)
        {
            PropHuntBalanceData defaults = Sanitize(new PropHuntBalanceData());
            if (saveToDisk)
            {
                string filePath = GetBalanceFilePath(configRoot);
                try
                {
                    WriteFileSafely(filePath, SerializeToJson(defaults));
                }
                catch (Exception ex)
                {
                    status = $"Failed to write default balance file '{filePath}': {ex.Message}";
                    return false;
                }
            }

            lock (SyncLock)
            {
                _current = defaults;
            }

            OnBalanceChanged?.Invoke(defaults);
            status = saveToDisk
                ? "Reset Prop Hunt balance config to defaults and saved to disk."
                : "Reset Prop Hunt balance config to defaults.";
            return true;
        }

        public static byte[] ToCompressedBytes(PropHuntBalanceData data = null)
        {
            PropHuntBalanceData source = Sanitize(data ?? Current);
            string json = SerializeToJson(source);
            byte[] utf8 = Encoding.UTF8.GetBytes(json);

            using (var output = new MemoryStream())
            {
                using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
                {
                    deflate.Write(utf8, 0, utf8.Length);
                }

                return output.ToArray();
            }
        }

        public static bool ApplyCompressedBytes(byte[] compressed)
        {
            if (compressed == null || compressed.Length == 0)
            {
                return false;
            }

            string json;
            try
            {
                using (var input = new MemoryStream(compressed))
                using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    byte[] buffer = new byte[4096];
                    int totalRead = 0;
                    int read;
                    while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        totalRead += read;
                        if (totalRead > MaxDecompressedBytes)
                        {
                            return false;
                        }

                        output.Write(buffer, 0, read);
                    }

                    json = Encoding.UTF8.GetString(output.ToArray());
                }
            }
            catch
            {
                return false;
            }

            if (!TryDeserializeFromJson(json, out PropHuntBalanceData parsed, out _))
            {
                return false;
            }

            PropHuntBalanceData sanitized = Sanitize(parsed);
            lock (SyncLock)
            {
                _current = sanitized;
            }

            OnBalanceChanged?.Invoke(sanitized);
            return true;
        }

        public static string SerializeToJson(PropHuntBalanceData data)
        {
            PropHuntBalanceData sanitized = Sanitize(data ?? new PropHuntBalanceData());
            var sb = new StringBuilder(3072);
            WriteBalanceObject(sb, sanitized, indentLevel: 0, includeComments: true);
            sb.Append('\n');
            return sb.ToString();
        }

        public static bool TryDeserializeFromJson(string json, out PropHuntBalanceData data, out string error)
        {
            data = new PropHuntBalanceData();
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "JSON input is empty.";
                return false;
            }

            if (!MiniJson.TryParse(json, out object rootObj, out string parseErr))
            {
                error = parseErr;
                return false;
            }

            if (!(rootObj is Dictionary<string, object> rootDict))
            {
                error = "Root JSON value must be an object.";
                return false;
            }

            data = Sanitize(PopulateBalanceDataFromJsonObject(rootDict));
            return true;
        }

        internal static void WriteBalanceObject(StringBuilder sb, PropHuntBalanceData data, int indentLevel, bool includeComments)
        {
            PropHuntBalanceData s = Sanitize(data);
            string indent0 = Indent(indentLevel);
            string indent1 = Indent(indentLevel + 1);
            string indent2 = Indent(indentLevel + 2);

            sb.Append("{\n");
            if (includeComments)
            {
                sb.Append(indent1).Append("\"_comment\": \"ValheimPropHunt v1.6.0 Live Balance Config. Edit values and save to hot-reload live; NaN/Infinity and out-of-range values are clamped safely.\",\n");
            }

            sb.Append(indent1).Append("\"SchemaVersion\": ").Append(s.SchemaVersion.ToString(CultureInfo.InvariantCulture)).Append(",\n");

            sb.Append(indent1).Append("\"Tackle\": {\n");
            WriteFloatField(sb, indent2, "TackleDashDistance", s.TackleDashDistance, trailingComma: true);
            WriteFloatField(sb, indent2, "TackleLungeDurationSec", s.TackleLungeDurationSec, trailingComma: true);
            WriteFloatField(sb, indent2, "TackleHitRadiusMeters", s.TackleHitRadiusMeters, trailingComma: true);
            WriteFloatField(sb, indent2, "TackleSlowMultiplier", s.TackleSlowMultiplier, trailingComma: true);
            WriteFloatField(sb, indent2, "TacklePushForce", s.TacklePushForce, trailingComma: false);
            sb.Append(indent1).Append("},\n");

            sb.Append(indent1).Append("\"Ravens\": {\n");
            WriteFloatField(sb, indent2, "MuninCampRadiusMeters", s.MuninCampRadiusMeters, trailingComma: true);
            WriteFloatField(sb, indent2, "MuninVisitDurationSec", s.MuninVisitDurationSec, trailingComma: true);
            WriteFloatField(sb, indent2, "MuninSurvivalScoreBonus", s.MuninSurvivalScoreBonus, trailingComma: true);
            WriteFloatField(sb, indent2, "HuginBaitCooldownSec", s.HuginBaitCooldownSec, trailingComma: false);
            sb.Append(indent1).Append("},\n");

            sb.Append(indent1).Append("\"Forsaken\": {\n");
            WriteFloatField(sb, indent2, "ForsakenHiderNearChargePerSec", s.ForsakenHiderNearChargePerSec, trailingComma: true);
            WriteFloatField(sb, indent2, "ForsakenSeekerPassiveChargePerSec", s.ForsakenSeekerPassiveChargePerSec, trailingComma: true);
            WriteFloatField(sb, indent2, "ForsakenTauntChargeGain", s.ForsakenTauntChargeGain, trailingComma: true);
            WriteFloatField(sb, indent2, "ForsakenHitChargeGain", s.ForsakenHitChargeGain, trailingComma: true);
            WriteFloatField(sb, indent2, "ForsakenTackleChargeGain", s.ForsakenTackleChargeGain, trailingComma: true);
            WriteFloatField(sb, indent2, "EikthyrSpeedMultiplier", s.EikthyrSpeedMultiplier, trailingComma: true);
            WriteFloatField(sb, indent2, "BonemassWhiffMultiplier", s.BonemassWhiffMultiplier, trailingComma: false);
            sb.Append(indent1).Append("},\n");

            sb.Append(indent1).Append("\"PortalsAndMead\": {\n");
            WriteFloatField(sb, indent2, "PortalCooldownSec", s.PortalCooldownSec, trailingComma: true);
            WriteFloatField(sb, indent2, "PortalArrivalOffsetMeters", s.PortalArrivalOffsetMeters, trailingComma: true);
            WriteFloatField(sb, indent2, "MeadCooldownSec", s.MeadCooldownSec, trailingComma: true);
            WriteFloatField(sb, indent2, "MeadBuffDurationSec", s.MeadBuffDurationSec, trailingComma: true);
            WriteFloatField(sb, indent2, "LightfootJumpMultiplier", s.LightfootJumpMultiplier, trailingComma: true);
            WriteFloatField(sb, indent2, "RatatoskSpeedMultiplier", s.RatatoskSpeedMultiplier, trailingComma: false);
            sb.Append(indent1).Append("},\n");

            sb.Append(indent1).Append("\"FreezeTagAndSpeed\": {\n");
            WriteFloatField(sb, indent2, "FreezeTagThawRadiusMeters", s.FreezeTagThawRadiusMeters, trailingComma: true);
            WriteFloatField(sb, indent2, "FreezeTagThawDurationSec", s.FreezeTagThawDurationSec, trailingComma: true);
            WriteFloatField(sb, indent2, "MaxHiderSpeedMultiplier", s.MaxHiderSpeedMultiplier, trailingComma: false);
            sb.Append(indent1).Append("},\n");

            sb.Append(indent1).Append("\"Bots\": {\n");
            WriteFloatField(sb, indent2, "BotSeekerSpeed", s.BotSeekerSpeed, trailingComma: true);
            WriteFloatField(sb, indent2, "BotSeekerVisionRange", s.BotSeekerVisionRange, trailingComma: true);
            WriteFloatField(sb, indent2, "BotSeekerSwingCooldownSec", s.BotSeekerSwingCooldownSec, trailingComma: true);
            WriteFloatField(sb, indent2, "BotHiderScurrySpeed", s.BotHiderScurrySpeed, trailingComma: true);
            WriteFloatField(sb, indent2, "BotHiderFleeSpeed", s.BotHiderFleeSpeed, trailingComma: true);
            WriteFloatField(sb, indent2, "BotHiderSmokeFleeCooldownSec", s.BotHiderSmokeFleeCooldownSec, trailingComma: true);
            WriteFloatField(sb, indent2, "WispHuntBotVisionRange", s.WispHuntBotVisionRange, trailingComma: true);
            WriteFloatField(sb, indent2, "FogBotVisionRange", s.FogBotVisionRange, trailingComma: false);
            sb.Append(indent1).Append("},\n");

            sb.Append(indent1).Append("\"GuessWho\": {\n");
            WriteIntField(sb, indent2, "GuessWhoDefaultNpcCount", s.GuessWhoDefaultNpcCount, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoBodySwapRangeMeters", s.GuessWhoBodySwapRangeMeters, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoBodySwapCooldownSec", s.GuessWhoBodySwapCooldownSec, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoInnocentWhiffMultiplier", s.GuessWhoInnocentWhiffMultiplier, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoScatterRadiusMeters", s.GuessWhoScatterRadiusMeters, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoScatterDurationSec", s.GuessWhoScatterDurationSec, trailingComma: true);
            WriteIntField(sb, indent2, "GuessWhoTaskCount", s.GuessWhoTaskCount, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoTaskScoreBonus", s.GuessWhoTaskScoreBonus, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoNpcJogChance", s.GuessWhoNpcJogChance, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoNpcSocialClusterChance", s.GuessWhoNpcSocialClusterChance, trailingComma: true);
            WriteFloatField(sb, indent2, "GuessWhoNpcFakeTaskChance", s.GuessWhoNpcFakeTaskChance, trailingComma: false);
            sb.Append(indent1).Append("},\n");

            sb.Append(indent1).Append("\"Twists\": {\n");
            WriteFloatField(sb, indent2, "FootprintLifetimeSec", s.FootprintLifetimeSec, trailingComma: true);
            WriteFloatField(sb, indent2, "HearthDryRadiusMeters", s.HearthDryRadiusMeters, trailingComma: true);
            WriteFloatField(sb, indent2, "MirageSwapCooldownSec", s.MirageSwapCooldownSec, trailingComma: true);
            WriteFloatField(sb, indent2, "BeehiveDistractionDurationSec", s.BeehiveDistractionDurationSec, trailingComma: true);
            WriteFloatField(sb, indent2, "WardBellCooldownSec", s.WardBellCooldownSec, trailingComma: true);
            WriteFloatField(sb, indent2, "WardBellRadiusMeters", s.WardBellRadiusMeters, trailingComma: true);
            WriteFloatField(sb, indent2, "WardBellForsakenGrant", s.WardBellForsakenGrant, trailingComma: false);
            sb.Append(indent1).Append("}\n");

            sb.Append(indent0).Append('}');
        }

        internal static PropHuntBalanceData PopulateBalanceDataFromJsonObject(Dictionary<string, object> root)
        {
            var data = new PropHuntBalanceData();
            if (root == null)
            {
                return data;
            }

            if (TryGetInt(root, "SchemaVersion", out int schemaVer))
            {
                data.SchemaVersion = schemaVer;
            }

            // Support flat root keys as well as grouped section objects.
            ReadAllFields(root, data);

            string[] sections =
            {
                "Tackle",
                "Ravens",
                "Forsaken",
                "PortalsAndMead",
                "FreezeTagAndSpeed",
                "Bots",
                "GuessWho",
                "Twists"
            };

            for (int i = 0; i < sections.Length; i++)
            {
                if (TryGetObject(root, sections[i], out Dictionary<string, object> sectionObj) && sectionObj != null)
                {
                    ReadAllFields(sectionObj, data);
                }
            }

            return data;
        }

        private static void ReadAllFields(Dictionary<string, object> source, PropHuntBalanceData data)
        {
            // Tackle
            if (TryGetFloat(source, "TackleDashDistance", out float tackleDash)) data.TackleDashDistance = tackleDash;
            if (TryGetFloat(source, "TackleLungeDurationSec", out float tackleLunge)) data.TackleLungeDurationSec = tackleLunge;
            if (TryGetFloat(source, "TackleHitRadiusMeters", out float tackleRadius)) data.TackleHitRadiusMeters = tackleRadius;
            if (TryGetFloat(source, "TackleSlowMultiplier", out float tackleSlow)) data.TackleSlowMultiplier = tackleSlow;
            if (TryGetFloat(source, "TacklePushForce", out float tacklePush)) data.TacklePushForce = tacklePush;

            // Ravens
            if (TryGetFloat(source, "MuninCampRadiusMeters", out float muninRadius)) data.MuninCampRadiusMeters = muninRadius;
            if (TryGetFloat(source, "MuninVisitDurationSec", out float muninVisit)) data.MuninVisitDurationSec = muninVisit;
            if (TryGetFloat(source, "MuninSurvivalScoreBonus", out float muninBonus)) data.MuninSurvivalScoreBonus = muninBonus;
            if (TryGetFloat(source, "HuginBaitCooldownSec", out float huginCd)) data.HuginBaitCooldownSec = huginCd;

            // Forsaken
            if (TryGetFloat(source, "ForsakenHiderNearChargePerSec", out float forsakenHiderNear)) data.ForsakenHiderNearChargePerSec = forsakenHiderNear;
            if (TryGetFloat(source, "ForsakenSeekerPassiveChargePerSec", out float forsakenSeekerPassive)) data.ForsakenSeekerPassiveChargePerSec = forsakenSeekerPassive;
            if (TryGetFloat(source, "ForsakenTauntChargeGain", out float forsakenTaunt)) data.ForsakenTauntChargeGain = forsakenTaunt;
            if (TryGetFloat(source, "ForsakenHitChargeGain", out float forsakenHit)) data.ForsakenHitChargeGain = forsakenHit;
            if (TryGetFloat(source, "ForsakenTackleChargeGain", out float forsakenTackle)) data.ForsakenTackleChargeGain = forsakenTackle;
            if (TryGetFloat(source, "EikthyrSpeedMultiplier", out float eikthyrSpeed)) data.EikthyrSpeedMultiplier = eikthyrSpeed;
            if (TryGetFloat(source, "BonemassWhiffMultiplier", out float bonemassWhiff)) data.BonemassWhiffMultiplier = bonemassWhiff;

            // Portals & Mead
            if (TryGetFloat(source, "PortalCooldownSec", out float portalCd)) data.PortalCooldownSec = portalCd;
            if (TryGetFloat(source, "PortalArrivalOffsetMeters", out float portalOffset)) data.PortalArrivalOffsetMeters = portalOffset;
            if (TryGetFloat(source, "MeadCooldownSec", out float meadCd)) data.MeadCooldownSec = meadCd;
            if (TryGetFloat(source, "MeadBuffDurationSec", out float meadDur)) data.MeadBuffDurationSec = meadDur;
            if (TryGetFloat(source, "LightfootJumpMultiplier", out float lightfootJump)) data.LightfootJumpMultiplier = lightfootJump;
            if (TryGetFloat(source, "RatatoskSpeedMultiplier", out float ratatoskSpeed)) data.RatatoskSpeedMultiplier = ratatoskSpeed;

            // Freeze Tag & Speed Cap
            if (TryGetFloat(source, "FreezeTagThawRadiusMeters", out float thawRadius)) data.FreezeTagThawRadiusMeters = thawRadius;
            if (TryGetFloat(source, "FreezeTagThawDurationSec", out float thawDur)) data.FreezeTagThawDurationSec = thawDur;
            if (TryGetFloat(source, "MaxHiderSpeedMultiplier", out float maxHiderSpeed)) data.MaxHiderSpeedMultiplier = maxHiderSpeed;

            // Bots
            if (TryGetFloat(source, "BotSeekerSpeed", out float botSeekerSpeed)) data.BotSeekerSpeed = botSeekerSpeed;
            if (TryGetFloat(source, "BotSeekerVisionRange", out float botVision)) data.BotSeekerVisionRange = botVision;
            if (TryGetFloat(source, "BotSeekerSwingCooldownSec", out float botSwingCd)) data.BotSeekerSwingCooldownSec = botSwingCd;
            if (TryGetFloat(source, "BotHiderScurrySpeed", out float botScurry)) data.BotHiderScurrySpeed = botScurry;
            if (TryGetFloat(source, "BotHiderFleeSpeed", out float botFlee)) data.BotHiderFleeSpeed = botFlee;
            if (TryGetFloat(source, "BotHiderSmokeFleeCooldownSec", out float botSmokeCd)) data.BotHiderSmokeFleeCooldownSec = botSmokeCd;
            if (TryGetFloat(source, "WispHuntBotVisionRange", out float wispBotVision)) data.WispHuntBotVisionRange = wispBotVision;
            if (TryGetFloat(source, "FogBotVisionRange", out float fogBotVision)) data.FogBotVisionRange = fogBotVision;

            // Guess Who
            if (TryGetInt(source, "GuessWhoDefaultNpcCount", out int gwNpcCount)) data.GuessWhoDefaultNpcCount = gwNpcCount;
            if (TryGetFloat(source, "GuessWhoBodySwapRangeMeters", out float gwSwapRange)) data.GuessWhoBodySwapRangeMeters = gwSwapRange;
            if (TryGetFloat(source, "GuessWhoBodySwapCooldownSec", out float gwSwapCd)) data.GuessWhoBodySwapCooldownSec = gwSwapCd;
            if (TryGetFloat(source, "GuessWhoInnocentWhiffMultiplier", out float gwWhiffMult)) data.GuessWhoInnocentWhiffMultiplier = gwWhiffMult;
            if (TryGetFloat(source, "GuessWhoScatterRadiusMeters", out float gwScatterRadius)) data.GuessWhoScatterRadiusMeters = gwScatterRadius;
            if (TryGetFloat(source, "GuessWhoScatterDurationSec", out float gwScatterDur)) data.GuessWhoScatterDurationSec = gwScatterDur;
            if (TryGetInt(source, "GuessWhoTaskCount", out int gwTaskCount)) data.GuessWhoTaskCount = gwTaskCount;
            if (TryGetFloat(source, "GuessWhoTaskScoreBonus", out float gwTaskBonus)) data.GuessWhoTaskScoreBonus = gwTaskBonus;
            if (TryGetFloat(source, "GuessWhoNpcJogChance", out float gwNpcJog)) data.GuessWhoNpcJogChance = gwNpcJog;
            if (TryGetFloat(source, "GuessWhoNpcSocialClusterChance", out float gwNpcSocial)) data.GuessWhoNpcSocialClusterChance = gwNpcSocial;
            if (TryGetFloat(source, "GuessWhoNpcFakeTaskChance", out float gwNpcFakeTask)) data.GuessWhoNpcFakeTaskChance = gwNpcFakeTask;

            // Twists
            if (TryGetFloat(source, "FootprintLifetimeSec", out float footprintLife)) data.FootprintLifetimeSec = footprintLife;
            if (TryGetFloat(source, "HearthDryRadiusMeters", out float hearthDryRadius)) data.HearthDryRadiusMeters = hearthDryRadius;
            if (TryGetFloat(source, "MirageSwapCooldownSec", out float mirageCd)) data.MirageSwapCooldownSec = mirageCd;
            if (TryGetFloat(source, "BeehiveDistractionDurationSec", out float beehiveDur)) data.BeehiveDistractionDurationSec = beehiveDur;
            if (TryGetFloat(source, "WardBellCooldownSec", out float bellCd)) data.WardBellCooldownSec = bellCd;
            if (TryGetFloat(source, "WardBellRadiusMeters", out float bellRadius)) data.WardBellRadiusMeters = bellRadius;
            if (TryGetFloat(source, "WardBellForsakenGrant", out float bellGrant)) data.WardBellForsakenGrant = bellGrant;
        }

        public static PropHuntBalanceData Sanitize(PropHuntBalanceData raw)
        {
            PropHuntBalanceData src = raw ?? new PropHuntBalanceData();
            return new PropHuntBalanceData
            {
                SchemaVersion = src.SchemaVersion < 1 ? 1 : src.SchemaVersion,

                // Tackle
                TackleDashDistance = ClampFloat(src.TackleDashDistance, 0.5f, 20f, 4.2f),
                TackleLungeDurationSec = ClampFloat(src.TackleLungeDurationSec, 0.03f, 2.0f, 0.12f),
                TackleHitRadiusMeters = ClampFloat(src.TackleHitRadiusMeters, 0.5f, 12f, 3.2f),
                TackleSlowMultiplier = ClampFloat(src.TackleSlowMultiplier, 0.05f, 1.0f, 0.20f),
                TacklePushForce = ClampFloat(src.TacklePushForce, 0f, 50f, 12f),

                // Ravens
                MuninCampRadiusMeters = ClampFloat(src.MuninCampRadiusMeters, 0.5f, 25f, 2.5f),
                MuninVisitDurationSec = ClampFloat(src.MuninVisitDurationSec, 1.0f, 30f, 6.0f),
                MuninSurvivalScoreBonus = ClampFloat(src.MuninSurvivalScoreBonus, 0f, 500f, 40f),
                HuginBaitCooldownSec = ClampFloat(src.HuginBaitCooldownSec, 1.0f, 120f, 20.0f),

                // Forsaken
                ForsakenHiderNearChargePerSec = ClampFloat(src.ForsakenHiderNearChargePerSec, 0f, 50f, 4.0f),
                ForsakenSeekerPassiveChargePerSec = ClampFloat(src.ForsakenSeekerPassiveChargePerSec, 0f, 50f, 1.5f),
                ForsakenTauntChargeGain = ClampFloat(src.ForsakenTauntChargeGain, 0f, 100f, 25f),
                ForsakenHitChargeGain = ClampFloat(src.ForsakenHitChargeGain, 0f, 100f, 40f),
                ForsakenTackleChargeGain = ClampFloat(src.ForsakenTackleChargeGain, 0f, 100f, 35f),
                EikthyrSpeedMultiplier = ClampFloat(src.EikthyrSpeedMultiplier, 1.0f, 2.0f, 1.22f),
                BonemassWhiffMultiplier = ClampFloat(src.BonemassWhiffMultiplier, 0.0f, 1.0f, 0.40f),

                // Portals & Mead
                PortalCooldownSec = ClampFloat(src.PortalCooldownSec, 0.5f, 120f, 12.0f),
                PortalArrivalOffsetMeters = ClampFloat(src.PortalArrivalOffsetMeters, 0.5f, 10f, 2.2f),
                MeadCooldownSec = ClampFloat(src.MeadCooldownSec, 1.0f, 180f, 25.0f),
                MeadBuffDurationSec = ClampFloat(src.MeadBuffDurationSec, 1.0f, 60f, 8.0f),
                LightfootJumpMultiplier = ClampFloat(src.LightfootJumpMultiplier, 1.0f, 2.5f, 1.45f),
                RatatoskSpeedMultiplier = ClampFloat(src.RatatoskSpeedMultiplier, 1.0f, 2.0f, 1.18f),

                // Freeze Tag & Speed Cap
                FreezeTagThawRadiusMeters = ClampFloat(src.FreezeTagThawRadiusMeters, 0.5f, 15f, 3.0f),
                FreezeTagThawDurationSec = ClampFloat(src.FreezeTagThawDurationSec, 0.25f, 15f, 2.0f),
                MaxHiderSpeedMultiplier = ClampFloat(src.MaxHiderSpeedMultiplier, 1.05f, 2.50f, 1.55f),

                // Bots
                BotSeekerSpeed = ClampFloat(src.BotSeekerSpeed, 1.0f, 20f, 5.8f),
                BotSeekerVisionRange = ClampFloat(src.BotSeekerVisionRange, 2.0f, 40f, 9.0f),
                BotSeekerSwingCooldownSec = ClampFloat(src.BotSeekerSwingCooldownSec, 0.4f, 15f, 2.2f),
                BotHiderScurrySpeed = ClampFloat(src.BotHiderScurrySpeed, 1.0f, 20f, 5.2f),
                BotHiderFleeSpeed = ClampFloat(src.BotHiderFleeSpeed, 1.0f, 20f, 6.6f),
                BotHiderSmokeFleeCooldownSec = ClampFloat(src.BotHiderSmokeFleeCooldownSec, 1.0f, 120f, 10.0f),
                WispHuntBotVisionRange = ClampFloat(src.WispHuntBotVisionRange, 2.0f, 25f, 5.5f),
                FogBotVisionRange = ClampFloat(src.FogBotVisionRange, 2.0f, 25f, 6.5f),

                // Guess Who
                GuessWhoDefaultNpcCount = ClampInt(src.GuessWhoDefaultNpcCount, 24, 36),
                GuessWhoBodySwapRangeMeters = ClampFloat(src.GuessWhoBodySwapRangeMeters, 1.0f, 25f, 5.0f),
                GuessWhoBodySwapCooldownSec = ClampFloat(src.GuessWhoBodySwapCooldownSec, 0.5f, 60f, 4.0f),
                GuessWhoInnocentWhiffMultiplier = ClampFloat(src.GuessWhoInnocentWhiffMultiplier, 0.5f, 5.0f, 1.5f),
                GuessWhoScatterRadiusMeters = ClampFloat(src.GuessWhoScatterRadiusMeters, 2.0f, 40f, 10.0f),
                GuessWhoScatterDurationSec = ClampFloat(src.GuessWhoScatterDurationSec, 0.5f, 20f, 3.5f),
                GuessWhoTaskCount = ClampInt(src.GuessWhoTaskCount, 1, 10),
                GuessWhoTaskScoreBonus = ClampFloat(src.GuessWhoTaskScoreBonus, 0f, 500f, 30f),
                GuessWhoNpcJogChance = ClampFloat(src.GuessWhoNpcJogChance, 0.0f, 0.75f, 0.14f),
                GuessWhoNpcSocialClusterChance = ClampFloat(src.GuessWhoNpcSocialClusterChance, 0.0f, 0.85f, 0.25f),
                GuessWhoNpcFakeTaskChance = ClampFloat(src.GuessWhoNpcFakeTaskChance, 0.0f, 0.85f, 0.22f),

                // Twists
                FootprintLifetimeSec = ClampFloat(src.FootprintLifetimeSec, 0.5f, 15.0f, 3.5f),
                HearthDryRadiusMeters = ClampFloat(src.HearthDryRadiusMeters, 1.0f, 15.0f, 4.0f),
                MirageSwapCooldownSec = ClampFloat(src.MirageSwapCooldownSec, 2.0f, 90.0f, 18.0f),
                BeehiveDistractionDurationSec = ClampFloat(src.BeehiveDistractionDurationSec, 0.5f, 10.0f, 2.5f),
                WardBellCooldownSec = ClampFloat(src.WardBellCooldownSec, 5.0f, 180.0f, 35.0f),
                WardBellRadiusMeters = ClampFloat(src.WardBellRadiusMeters, 3.0f, 35.0f, 11.0f),
                WardBellForsakenGrant = ClampFloat(src.WardBellForsakenGrant, 0.0f, 100.0f, 35.0f)
            };
        }

        private static void WriteFileSafely(string filePath, string content)
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            lock (SyncLock)
            {
                _ignoreWatcherUntilUtcTicks = DateTime.UtcNow.Ticks + SelfWriteSuppressTicks;
            }

            File.WriteAllText(filePath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        private static void StartWatcher(string configRoot, string directory)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                return;
            }

            try
            {
                var watcher = new FileSystemWatcher(directory, "*.*")
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.Size,
                    IncludeSubdirectories = false
                };

                watcher.Changed += OnWatcherEvent;
                watcher.Created += OnWatcherEvent;
                watcher.Renamed += OnWatcherRenamed;
                watcher.EnableRaisingEvents = true;

                lock (SyncLock)
                {
                    _watcher = watcher;
                    _watchedConfigRoot = configRoot;
                }
            }
            catch
            {
                // Ignore watcher setup failures in restricted filesystems.
            }
        }

        private static void OnWatcherEvent(object sender, FileSystemEventArgs e)
        {
            if (e == null || !IsBalanceFileName(e.FullPath))
            {
                return;
            }

            MarkReloadPending();
        }

        private static void OnWatcherRenamed(object sender, RenamedEventArgs e)
        {
            if (e == null || (!IsBalanceFileName(e.FullPath) && !IsBalanceFileName(e.OldFullPath)))
            {
                return;
            }

            MarkReloadPending();
        }

        private static bool IsBalanceFileName(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string fileName = Path.GetFileName(path);
            return string.Equals(fileName, BalanceFileName, StringComparison.OrdinalIgnoreCase);
        }

        private static void MarkReloadPending()
        {
            long now = DateTime.UtcNow.Ticks;
            lock (SyncLock)
            {
                if (now < _ignoreWatcherUntilUtcTicks)
                {
                    return;
                }

                _reloadPending = true;
                _lastChangeUtcTicks = now;
            }
        }

        private static float ClampFloat(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }

            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static bool TryGetObject(Dictionary<string, object> dict, string key, out Dictionary<string, object> value)
        {
            if (dict.TryGetValue(key, out object raw) && raw is Dictionary<string, object> obj)
            {
                value = obj;
                return true;
            }

            value = null;
            return false;
        }

        private static bool TryGetFloat(Dictionary<string, object> dict, string key, out float value)
        {
            value = 0f;
            if (!dict.TryGetValue(key, out object raw) || raw == null)
            {
                return false;
            }

            if (raw is double d)
            {
                value = (float)d;
                return true;
            }

            if (raw is long l)
            {
                value = l;
                return true;
            }

            if (raw is string s && float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                value = parsed;
                return true;
            }

            return false;
        }

        private static bool TryGetInt(Dictionary<string, object> dict, string key, out int value)
        {
            value = 0;
            if (!dict.TryGetValue(key, out object raw) || raw == null)
            {
                return false;
            }

            if (raw is long l)
            {
                if (l > int.MaxValue) { value = int.MaxValue; return true; }
                if (l < int.MinValue) { value = int.MinValue; return true; }
                value = (int)l;
                return true;
            }

            if (raw is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d))
                {
                    return false;
                }

                double rounded = Math.Round(d);
                if (rounded > int.MaxValue) { value = int.MaxValue; return true; }
                if (rounded < int.MinValue) { value = int.MinValue; return true; }
                value = (int)rounded;
                return true;
            }

            if (raw is string s && int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                value = parsed;
                return true;
            }

            return false;
        }

        private static void WriteFloatField(StringBuilder sb, string indent, string name, float value, bool trailingComma)
        {
            sb.Append(indent);
            MiniJson.WriteEscapedString(sb, name);
            sb.Append(": ").Append(FormatFloat(value));
            if (trailingComma)
            {
                sb.Append(',');
            }

            sb.Append('\n');
        }

        private static void WriteIntField(StringBuilder sb, string indent, string name, int value, bool trailingComma)
        {
            sb.Append(indent);
            MiniJson.WriteEscapedString(sb, name);
            sb.Append(": ").Append(value.ToString(CultureInfo.InvariantCulture));
            if (trailingComma)
            {
                sb.Append(',');
            }

            sb.Append('\n');
        }

        private static string FormatFloat(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return "0";
            }

            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        internal static string Indent(int level)
        {
            return level <= 0 ? string.Empty : new string(' ', level * 2);
        }

        /// <summary>
        /// Zero-dependency pure-C# JSON parser and string escaper supporting // and /* */ comments
        /// and trailing commas. Shared internally by PropHuntBalanceConfig and PropHuntProfileManager.
        /// </summary>
        internal static class MiniJson
        {
            public static bool TryParse(string text, out object result, out string error)
            {
                result = null;
                error = string.Empty;
                if (string.IsNullOrWhiteSpace(text))
                {
                    error = "Empty JSON input.";
                    return false;
                }

                var parser = new Parser(text);
                if (!parser.TryParseRoot(out result, out error))
                {
                    result = null;
                    return false;
                }

                return true;
            }

            public static void WriteEscapedString(StringBuilder sb, string value)
            {
                sb.Append('"');
                if (!string.IsNullOrEmpty(value))
                {
                    for (int i = 0; i < value.Length; i++)
                    {
                        char c = value[i];
                        switch (c)
                        {
                            case '"': sb.Append("\\\""); break;
                            case '\\': sb.Append("\\\\"); break;
                            case '\b': sb.Append("\\b"); break;
                            case '\f': sb.Append("\\f"); break;
                            case '\n': sb.Append("\\n"); break;
                            case '\r': sb.Append("\\r"); break;
                            case '\t': sb.Append("\\t"); break;
                            default:
                                if (c < 0x20)
                                {
                                    sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                                }
                                else
                                {
                                    sb.Append(c);
                                }
                                break;
                        }
                    }
                }

                sb.Append('"');
            }

            private struct Parser
            {
                private readonly string _src;
                private int _pos;

                public Parser(string src)
                {
                    _src = src;
                    _pos = 0;
                    if (_src.Length > 0 && _src[0] == '\uFEFF')
                    {
                        _pos = 1;
                    }
                }

                public bool TryParseRoot(out object value, out string error)
                {
                    if (!SkipWhitespaceAndComments(out error))
                    {
                        value = null;
                        return false;
                    }

                    if (!TryParseValue(0, out value, out error))
                    {
                        return false;
                    }

                    if (!SkipWhitespaceAndComments(out error))
                    {
                        return false;
                    }

                    if (_pos < _src.Length)
                    {
                        error = $"Unexpected trailing character '{_src[_pos]}' at index {_pos}.";
                        return false;
                    }

                    return true;
                }

                private bool TryParseValue(int depth, out object value, out string error)
                {
                    value = null;
                    if (depth > MaxJsonDepth)
                    {
                        error = "JSON nesting depth limit exceeded.";
                        return false;
                    }

                    if (!SkipWhitespaceAndComments(out error))
                    {
                        return false;
                    }

                    if (_pos >= _src.Length)
                    {
                        error = "Unexpected end of JSON input.";
                        return false;
                    }

                    char c = _src[_pos];
                    if (c == '{') return TryParseObject(depth + 1, out value, out error);
                    if (c == '[') return TryParseArray(depth + 1, out value, out error);
                    if (c == '"')
                    {
                        if (!TryParseString(out string str, out error))
                        {
                            return false;
                        }

                        value = str;
                        return true;
                    }

                    if (c == '-' || (c >= '0' && c <= '9'))
                    {
                        return TryParseNumber(out value, out error);
                    }

                    if (MatchLiteral("true"))
                    {
                        value = true;
                        return true;
                    }

                    if (MatchLiteral("false"))
                    {
                        value = false;
                        return true;
                    }

                    if (MatchLiteral("null"))
                    {
                        value = null;
                        return true;
                    }

                    error = $"Unexpected token '{c}' at index {_pos}.";
                    return false;
                }

                private bool TryParseObject(int depth, out object result, out string error)
                {
                    result = null;
                    _pos++; // consume '{'
                    var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

                    if (!SkipWhitespaceAndComments(out error))
                    {
                        return false;
                    }

                    if (_pos < _src.Length && _src[_pos] == '}')
                    {
                        _pos++;
                        result = dict;
                        return true;
                    }

                    while (true)
                    {
                        if (!SkipWhitespaceAndComments(out error))
                        {
                            return false;
                        }

                        if (_pos >= _src.Length)
                        {
                            error = "Unterminated JSON object.";
                            return false;
                        }

                        if (_src[_pos] == '}')
                        {
                            _pos++;
                            result = dict;
                            return true;
                        }

                        if (_src[_pos] != '"')
                        {
                            error = $"Expected string key in object at index {_pos}.";
                            return false;
                        }

                        if (!TryParseString(out string key, out error))
                        {
                            return false;
                        }

                        if (!SkipWhitespaceAndComments(out error))
                        {
                            return false;
                        }

                        if (_pos >= _src.Length || _src[_pos] != ':')
                        {
                            error = $"Expected ':' after key '{key}' at index {_pos}.";
                            return false;
                        }

                        _pos++; // consume ':'
                        if (!TryParseValue(depth, out object val, out error))
                        {
                            return false;
                        }

                        if (!key.StartsWith("_comment", StringComparison.OrdinalIgnoreCase))
                        {
                            dict[key] = val;
                        }

                        if (!SkipWhitespaceAndComments(out error))
                        {
                            return false;
                        }

                        if (_pos >= _src.Length)
                        {
                            error = "Unterminated JSON object.";
                            return false;
                        }

                        if (_src[_pos] == ',')
                        {
                            _pos++;
                            continue;
                        }

                        if (_src[_pos] == '}')
                        {
                            _pos++;
                            result = dict;
                            return true;
                        }

                        error = $"Expected ',' or '}}' in object at index {_pos}.";
                        return false;
                    }
                }

                private bool TryParseArray(int depth, out object result, out string error)
                {
                    result = null;
                    _pos++; // consume '['
                    var list = new List<object>();

                    if (!SkipWhitespaceAndComments(out error))
                    {
                        return false;
                    }

                    if (_pos < _src.Length && _src[_pos] == ']')
                    {
                        _pos++;
                        result = list;
                        return true;
                    }

                    while (true)
                    {
                        if (!SkipWhitespaceAndComments(out error))
                        {
                            return false;
                        }

                        if (_pos >= _src.Length)
                        {
                            error = "Unterminated JSON array.";
                            return false;
                        }

                        if (_src[_pos] == ']')
                        {
                            _pos++;
                            result = list;
                            return true;
                        }

                        if (!TryParseValue(depth, out object elem, out error))
                        {
                            return false;
                        }

                        list.Add(elem);

                        if (!SkipWhitespaceAndComments(out error))
                        {
                            return false;
                        }

                        if (_pos >= _src.Length)
                        {
                            error = "Unterminated JSON array.";
                            return false;
                        }

                        if (_src[_pos] == ',')
                        {
                            _pos++;
                            continue;
                        }

                        if (_src[_pos] == ']')
                        {
                            _pos++;
                            result = list;
                            return true;
                        }

                        error = $"Expected ',' or ']' in array at index {_pos}.";
                        return false;
                    }
                }

                private bool TryParseString(out string result, out string error)
                {
                    result = string.Empty;
                    error = string.Empty;
                    _pos++; // consume opening '"'
                    var sb = new StringBuilder();

                    while (_pos < _src.Length)
                    {
                        char c = _src[_pos++];
                        if (c == '"')
                        {
                            result = sb.ToString();
                            return true;
                        }

                        if (c == '\\')
                        {
                            if (_pos >= _src.Length)
                            {
                                error = "Unterminated escape sequence in string.";
                                return false;
                            }

                            char esc = _src[_pos++];
                            switch (esc)
                            {
                                case '"': sb.Append('"'); break;
                                case '\\': sb.Append('\\'); break;
                                case '/': sb.Append('/'); break;
                                case 'b': sb.Append('\b'); break;
                                case 'f': sb.Append('\f'); break;
                                case 'n': sb.Append('\n'); break;
                                case 'r': sb.Append('\r'); break;
                                case 't': sb.Append('\t'); break;
                                case 'u':
                                    if (_pos + 4 > _src.Length)
                                    {
                                        error = "Incomplete \\uXXXX escape sequence.";
                                        return false;
                                    }

                                    string hex = _src.Substring(_pos, 4);
                                    if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codeUnit))
                                    {
                                        error = $"Invalid \\u escape '\\u{hex}'.";
                                        return false;
                                    }

                                    sb.Append((char)codeUnit);
                                    _pos += 4;
                                    break;
                                default:
                                    error = $"Invalid escape character '\\{esc}'.";
                                    return false;
                            }
                        }
                        else if (c < 0x20)
                        {
                            error = $"Unescaped control character in string at index {_pos - 1}.";
                            return false;
                        }
                        else
                        {
                            sb.Append(c);
                        }
                    }

                    error = "Unterminated string literal.";
                    return false;
                }

                private bool TryParseNumber(out object result, out string error)
                {
                    result = null;
                    error = string.Empty;
                    int start = _pos;

                    if (_src[_pos] == '-')
                    {
                        _pos++;
                    }

                    if (_pos >= _src.Length || _src[_pos] < '0' || _src[_pos] > '9')
                    {
                        error = $"Invalid number at index {start}.";
                        return false;
                    }

                    while (_pos < _src.Length && _src[_pos] >= '0' && _src[_pos] <= '9')
                    {
                        _pos++;
                    }

                    bool isFloat = false;
                    if (_pos < _src.Length && _src[_pos] == '.')
                    {
                        isFloat = true;
                        _pos++;
                        if (_pos >= _src.Length || _src[_pos] < '0' || _src[_pos] > '9')
                        {
                            error = $"Invalid fractional number at index {start}.";
                            return false;
                        }

                        while (_pos < _src.Length && _src[_pos] >= '0' && _src[_pos] <= '9')
                        {
                            _pos++;
                        }
                    }

                    if (_pos < _src.Length && (_src[_pos] == 'e' || _src[_pos] == 'E'))
                    {
                        isFloat = true;
                        _pos++;
                        if (_pos < _src.Length && (_src[_pos] == '+' || _src[_pos] == '-'))
                        {
                            _pos++;
                        }

                        if (_pos >= _src.Length || _src[_pos] < '0' || _src[_pos] > '9')
                        {
                            error = $"Invalid exponent in number at index {start}.";
                            return false;
                        }

                        while (_pos < _src.Length && _src[_pos] >= '0' && _src[_pos] <= '9')
                        {
                            _pos++;
                        }
                    }

                    string token = _src.Substring(start, _pos - start);
                    if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longVal))
                    {
                        result = longVal;
                        return true;
                    }

                    if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleVal))
                    {
                        result = doubleVal;
                        return true;
                    }

                    error = $"Malformed number '{token}' at index {start}.";
                    return false;
                }

                private bool MatchLiteral(string literal)
                {
                    if (_pos + literal.Length > _src.Length)
                    {
                        return false;
                    }

                    for (int i = 0; i < literal.Length; i++)
                    {
                        if (_src[_pos + i] != literal[i])
                        {
                            return false;
                        }
                    }

                    int next = _pos + literal.Length;
                    if (next < _src.Length && (char.IsLetterOrDigit(_src[next]) || _src[next] == '_'))
                    {
                        return false;
                    }

                    _pos = next;
                    return true;
                }

                private bool SkipWhitespaceAndComments(out string error)
                {
                    error = string.Empty;
                    while (_pos < _src.Length)
                    {
                        char c = _src[_pos];
                        if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                        {
                            _pos++;
                            continue;
                        }

                        if (c == '/' && _pos + 1 < _src.Length)
                        {
                            char next = _src[_pos + 1];
                            if (next == '/')
                            {
                                _pos += 2;
                                while (_pos < _src.Length && _src[_pos] != '\n' && _src[_pos] != '\r')
                                {
                                    _pos++;
                                }

                                continue;
                            }

                            if (next == '*')
                            {
                                _pos += 2;
                                bool closed = false;
                                while (_pos + 1 < _src.Length)
                                {
                                    if (_src[_pos] == '*' && _src[_pos + 1] == '/')
                                    {
                                        _pos += 2;
                                        closed = true;
                                        break;
                                    }

                                    _pos++;
                                }

                                if (!closed)
                                {
                                    error = "Unterminated /* block comment.";
                                    return false;
                                }

                                continue;
                            }
                        }

                        break;
                    }

                    return true;
                }
            }
        }
    }
}
