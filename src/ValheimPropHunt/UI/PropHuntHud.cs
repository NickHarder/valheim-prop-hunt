using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;

namespace ValheimPropHunt.UI
{
    public static class PropHuntHud
    {
        private static readonly Color DefaultTopBarColor = new Color(0.98f, 0.86f, 0.56f, 1f);
        private static readonly Color PreHideCountdownColor = new Color(1.0f, 0.72f, 0.25f, 1f);
        private static readonly Color ActiveHuntCountdownColor = new Color(1.0f, 0.42f, 0.28f, 1f);
        private static readonly Color DefaultBlindfoldColor = Color.white;

        private static bool _initialized;
        private static bool _isHudHidden;
        private static GameObject _rootObj;
        private static GameObject _blindfoldObj;
        private static Text _blindfoldText;
        private static GameObject _topBarObj;
        private static Text _topBarText;
        private static GameObject _controlsHintObj;
        private static Text _controlsHintText;
        private static GameObject _roundBannerObj;
        private static Text _roundBannerText;
        private static GameObject _scoreboardObj;
        private static Text _scoreboardText;

        private static readonly List<ScoreboardEntry> ScoreboardEntries = new List<ScoreboardEntry>();
        private static readonly StringBuilder ScoreboardSb = new StringBuilder(512);
        private static bool _scoreboardDirty = true;
        private static int _lastScoreboardRound = -1;

        // Cached keybind strings (zero Enum/KeyCode.ToString() per frame)
        private static KeyCode _cachedDisguiseKey = KeyCode.None;
        private static string _cachedDisguiseKeyLabel;
        private static KeyCode _cachedRotLeftKey = KeyCode.None;
        private static string _cachedRotLeftKeyLabel;
        private static KeyCode _cachedRotRightKey = KeyCode.None;
        private static string _cachedRotRightKeyLabel;
        private static KeyCode _cachedLockKey = KeyCode.None;
        private static string _cachedLockKeyLabel;
        private static KeyCode _cachedTauntKey = KeyCode.None;
        private static string _cachedTauntKeyLabel;
        private static KeyCode _cachedScoreboardKey = KeyCode.None;
        private static string _cachedScoreboardKeyLabel;

        // Dirty-state caches for HUD texts
        private static int _lastBlindfoldSec = -1;

        private static PropHuntPhase _lastTopBarPhase = (PropHuntPhase)(-1);
        private static int _lastTopBarSec = -1;
        private static PlayerRole _lastTopBarRole = (PlayerRole)(-1);
        private static MatchMode _lastTopBarMode = (MatchMode)(-1);
        private static string _lastTopBarArena;
        private static int _lastTopBarCountA = -1;
        private static int _lastTopBarCountB = -1;
        private static int _lastTopBarCountC = -1;

        private static int _lastHintKind;
        private static MatchMode _lastHintMode = (MatchMode)(-1);
        private static bool _lastHintLocked;
        private static int _lastHintTauntSec = -1;
        private static KeyCode _lastHintDisguiseKey = KeyCode.None;
        private static KeyCode _lastHintRotLeftKey = KeyCode.None;
        private static KeyCode _lastHintRotRightKey = KeyCode.None;
        private static KeyCode _lastHintLockKey = KeyCode.None;
        private static KeyCode _lastHintTauntKey = KeyCode.None;
        private static KeyCode _lastHintScoreboardKey = KeyCode.None;
        private static string _lastHintSpectateLabel;

        private static WinningTeam _lastBannerWinner = (WinningTeam)(-1);
        private static string _lastBannerSummary;
        private static int _lastBannerSec = -1;

        // Countdown audio/visual tracking
        private static PropHuntPhase _lastCountdownPhase = PropHuntPhase.Lobby;
        private static int _lastCountdownWholeSec = -1;

        public struct ScoreboardEntry
        {
            public string PlayerName;
            public PlayerRole Role;
            public int Wins;
            public int Eliminations;
            public bool Alive;
        }

        public static void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            GUIManager.OnCustomGUIAvailable += BuildGui;

            if (GUIManager.CustomGUIFront != null)
            {
                BuildGui();
            }
        }

        public static void Dispose()
        {
            if (!_initialized)
            {
                return;
            }

            _initialized = false;
            GUIManager.OnCustomGUIAvailable -= BuildGui;
            DestroyGui();
        }

        public static void ResetHudState()
        {
            ScoreboardEntries.Clear();
            _scoreboardDirty = true;
            _lastScoreboardRound = -1;
            ResetDirtyTextCaches();
            ResetCountdownTrackers();
            HideAllPanels();
            _isHudHidden = true;
        }

        public static void UpdateScoreboardEntries(List<ScoreboardEntry> entries)
        {
            ScoreboardEntries.Clear();
            if (entries != null)
            {
                ScoreboardEntries.AddRange(entries);
            }

            _scoreboardDirty = true;
        }

        public static void ShowCenterNotification(string message)
        {
            Player local = Player.m_localPlayer;
            if (local != null && !string.IsNullOrEmpty(message))
            {
                local.Message(MessageHud.MessageType.Center, message, 0, null, true);
            }
        }

        public static void UpdateHud()
        {
            if (!_initialized)
            {
                return;
            }

            if (_rootObj == null && GUIManager.CustomGUIFront != null)
            {
                BuildGui();
            }

            if (_rootObj == null)
            {
                return;
            }

            if (!PropHuntState.IsInMatch)
            {
                if (!_isHudHidden)
                {
                    HideAllPanels();
                    ResetCountdownTrackers();
                    _isHudHidden = true;
                }
                return;
            }

            _isHudHidden = false;

            if ((ZNet.instance == null || !ZNet.instance.IsServer()) && PropHuntState.PhaseRemainingSec > 0f)
            {
                PropHuntState.PhaseRemainingSec = Mathf.Max(0f, PropHuntState.PhaseRemainingSec - Time.deltaTime);
            }

            PropHuntPhase phase = PropHuntState.CurrentPhase;
            Player local = Player.m_localPlayer;
            PlayerRole localRole = local != null ? PropHuntState.GetRole(local) : PlayerRole.None;
            int wholeSec = Mathf.Max(0, Mathf.CeilToInt(PropHuntState.PhaseRemainingSec));

            UpdateCountdownCues(phase, wholeSec, local);

            // 1. Seeker Blindfold Overlay during PreHide
            bool showBlindfold = phase == PropHuntPhase.PreHide && localRole == PlayerRole.Seeker;
            SetActiveSafe(_blindfoldObj, showBlindfold);
            if (showBlindfold && _blindfoldText != null)
            {
                Color targetBlindfoldColor = (wholeSec >= 1 && wholeSec <= 5) ? PreHideCountdownColor : DefaultBlindfoldColor;
                if (_blindfoldText.color != targetBlindfoldColor)
                {
                    _blindfoldText.color = targetBlindfoldColor;
                }

                if (_lastBlindfoldSec != wholeSec)
                {
                    _lastBlindfoldSec = wholeSec;
                    _blindfoldText.text =
                        $"SEEKERS BLINDFOLDED\nSEEKERS RELEASE IN {FormatTime(wholeSec)}\n\nHiders are choosing props...";
                }
            }

            // 2. Top-Center Phase / Timer / Alive Bar
            bool showTopBar = phase != PropHuntPhase.Lobby;
            SetActiveSafe(_topBarObj, showTopBar);
            if (showTopBar && _topBarText != null)
            {
                Color targetTopBarColor;
                if (phase == PropHuntPhase.PreHide && wholeSec >= 1 && wholeSec <= 5)
                {
                    targetTopBarColor = PreHideCountdownColor;
                }
                else if (phase == PropHuntPhase.ActiveHunt && wholeSec >= 1 && wholeSec <= 10)
                {
                    targetTopBarColor = ActiveHuntCountdownColor;
                }
                else
                {
                    targetTopBarColor = DefaultTopBarColor;
                }

                if (_topBarText.color != targetTopBarColor)
                {
                    _topBarText.color = targetTopBarColor;
                }

                MatchMode mode = PropHuntState.CurrentMode;
                string arenaName = PropHuntState.ActiveArenaName ?? string.Empty;
                int countA = mode == MatchMode.PracticeSeeker ? PropHuntState.DecoysRemaining : PropHuntState.HidersAlive;
                int countB = mode == MatchMode.PracticeSeeker ? PropHuntState.DecoysTotal : PropHuntState.SeekersCount;
                int countC = PropHuntState.SeekersCount;

                if (_lastTopBarPhase != phase ||
                    _lastTopBarSec != wholeSec ||
                    _lastTopBarRole != localRole ||
                    _lastTopBarMode != mode ||
                    _lastTopBarCountA != countA ||
                    _lastTopBarCountB != countB ||
                    _lastTopBarCountC != countC ||
                    !string.Equals(_lastTopBarArena, arenaName, StringComparison.Ordinal))
                {
                    _lastTopBarPhase = phase;
                    _lastTopBarSec = wholeSec;
                    _lastTopBarRole = localRole;
                    _lastTopBarMode = mode;
                    _lastTopBarArena = arenaName;
                    _lastTopBarCountA = countA;
                    _lastTopBarCountB = countB;
                    _lastTopBarCountC = countC;

                    string phaseLabel = GetPhaseLabel(phase);
                    string roleLabel = localRole == PlayerRole.None ? "Observer" : PropHuntState.RoleToString(localRole);
                    string arenaSegment = arenaName.Length > 0 ? $"{arenaName}   |   " : string.Empty;
                    string countsSegment = mode == MatchMode.PracticeSeeker
                        ? $"Decoys: {countA}/{countB}   Seekers: {countC}"
                        : $"Hiders: {countA}   Seekers: {countB}";

                    _topBarText.text =
                        $"{arenaSegment}{phaseLabel}   |   {FormatTime(wholeSec)}   |   {countsSegment}   |   You: {roleLabel}";
                }
            }

            // 3. Bottom-Left Hider / Seeker / Spectator Controls Hint
            KeyCode scoreboardKey = PropHuntConfig.ScoreboardKey != null ? PropHuntConfig.ScoreboardKey.Value : KeyCode.F3;
            int hintKind = 0;
            if (PropHuntState.IsRoundActive && localRole == PlayerRole.Hider && local != null && PropHuntState.IsAlive(local))
            {
                hintKind = 1;
            }
            else if (PropHuntState.IsActiveHunt && localRole == PlayerRole.Seeker && local != null && PropHuntState.IsAlive(local))
            {
                hintKind = 2;
            }
            else if (localRole == PlayerRole.Spectator)
            {
                hintKind = 3;
            }

            bool showControlsHint = hintKind != 0;
            SetActiveSafe(_controlsHintObj, showControlsHint);
            if (showControlsHint && _controlsHintText != null)
            {
                if (hintKind == 1)
                {
                    KeyCode disguiseKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
                    KeyCode rotLeftKey = PropHuntConfig.RotateLeftKey != null ? PropHuntConfig.RotateLeftKey.Value : KeyCode.Q;
                    KeyCode rotRightKey = PropHuntConfig.RotateRightKey != null ? PropHuntConfig.RotateRightKey.Value : KeyCode.E;
                    KeyCode lockKey = PropHuntConfig.LockPositionKey != null ? PropHuntConfig.LockPositionKey.Value : KeyCode.F;
                    KeyCode tauntKey = PropHuntConfig.TauntKey != null ? PropHuntConfig.TauntKey.Value : KeyCode.T;

                    float cd = TauntAudioManager.CooldownRemaining;
                    int tauntSec = cd > 0.05f ? Mathf.CeilToInt(cd) : 0;
                    bool isLocked = PropHuntState.IsPositionLocked(local);
                    MatchMode mode = PropHuntState.CurrentMode;

                    if (_lastHintKind != 1 ||
                        _lastHintMode != mode ||
                        _lastHintLocked != isLocked ||
                        _lastHintTauntSec != tauntSec ||
                        _lastHintDisguiseKey != disguiseKey ||
                        _lastHintRotLeftKey != rotLeftKey ||
                        _lastHintRotRightKey != rotRightKey ||
                        _lastHintLockKey != lockKey ||
                        _lastHintTauntKey != tauntKey)
                    {
                        _lastHintKind = 1;
                        _lastHintMode = mode;
                        _lastHintLocked = isLocked;
                        _lastHintTauntSec = tauntSec;
                        _lastHintDisguiseKey = disguiseKey;
                        _lastHintRotLeftKey = rotLeftKey;
                        _lastHintRotRightKey = rotRightKey;
                        _lastHintLockKey = lockKey;
                        _lastHintTauntKey = tauntKey;

                        string disguiseStr = GetCachedKeyLabel(ref _cachedDisguiseKey, ref _cachedDisguiseKeyLabel, disguiseKey);
                        string rotLeftStr = GetCachedKeyLabel(ref _cachedRotLeftKey, ref _cachedRotLeftKeyLabel, rotLeftKey);
                        string rotRightStr = GetCachedKeyLabel(ref _cachedRotRightKey, ref _cachedRotRightKeyLabel, rotRightKey);
                        string lockStr = GetCachedKeyLabel(ref _cachedLockKey, ref _cachedLockKeyLabel, lockKey);
                        string tauntStr = GetCachedKeyLabel(ref _cachedTauntKey, ref _cachedTauntKeyLabel, tauntKey);

                        string tauntStatus = tauntSec > 0 ? $"{tauntSec}s" : "Ready";
                        string lockState = isLocked ? "LOCKED" : "Free";
                        string practiceSuffix = mode == MatchMode.PracticeHider
                            ? "  |  /ph practice seeker  |  /ph stop"
                            : string.Empty;

                        _controlsHintText.text =
                            $"[{disguiseStr}] Copy Prop  [{rotLeftStr}/{rotRightStr}] Rotate (Shift=Smooth)  [{lockStr}] Freeze ({lockState})  [{tauntStr}] Taunt ({tauntStatus}){practiceSuffix}";
                    }
                }
                else if (hintKind == 2)
                {
                    MatchMode mode = PropHuntState.CurrentMode;
                    if (_lastHintKind != 2 || _lastHintMode != mode || _lastHintScoreboardKey != scoreboardKey)
                    {
                        _lastHintKind = 2;
                        _lastHintMode = mode;
                        _lastHintScoreboardKey = scoreboardKey;

                        if (mode == MatchMode.PracticeSeeker)
                        {
                            _controlsHintText.text =
                                "[LMB] Smash Decoy Props (-5 HP wrong prop)  |  Decoys taunt every 12s  |  /ph stop to exit";
                        }
                        else
                        {
                            string scoreboardStr = GetCachedKeyLabel(ref _cachedScoreboardKey, ref _cachedScoreboardKeyLabel, scoreboardKey);
                            _controlsHintText.text =
                                $"[LMB] Melee Check Props (-5 HP wrong, +10/+25 HP Hider)  |  Listen for 3D Taunts  |  [{scoreboardStr}] Scoreboard";
                        }
                    }
                }
                else
                {
                    string spectateLabel = PropOrbitCameraPatches.CurrentSpectateTargetLabel ?? "Free-Fly";
                    if (_lastHintKind != 3 || !string.Equals(_lastHintSpectateLabel, spectateLabel, StringComparison.Ordinal))
                    {
                        _lastHintKind = 3;
                        _lastHintSpectateLabel = spectateLabel;
                        _controlsHintText.text =
                            $"[LMB/RMB] Cycle Players   [WASD+Space/Ctrl] Free-Fly   Viewing: {spectateLabel}";
                    }
                }
            }

            // 4. End-of-Round Banner
            bool showRoundBanner = phase == PropHuntPhase.RoundEnd;
            SetActiveSafe(_roundBannerObj, showRoundBanner);
            if (showRoundBanner && _roundBannerText != null)
            {
                WinningTeam winner = PropHuntState.LastWinningTeam;
                string summary = PropHuntState.LastRoundSummary ?? string.Empty;

                if (_lastBannerWinner != winner ||
                    _lastBannerSec != wholeSec ||
                    !string.Equals(_lastBannerSummary, summary, StringComparison.Ordinal))
                {
                    _lastBannerWinner = winner;
                    _lastBannerSummary = summary;
                    _lastBannerSec = wholeSec;

                    string winnerTitle;
                    switch (winner)
                    {
                        case WinningTeam.Hiders:
                            winnerTitle = "HIDERS WIN!";
                            break;
                        case WinningTeam.Seekers:
                            winnerTitle = "SEEKERS WIN!";
                            break;
                        default:
                            winnerTitle = "ROUND OVER";
                            break;
                    }

                    _roundBannerText.text =
                        $"{winnerTitle}\n{summary}\nResetting in {wholeSec}s";
                }
            }

            // 5. Scoreboard Overlay
            bool showScoreboard =
                PropHuntState.IsLocalParticipant &&
                !IsTextInputBlocking() &&
                Input.GetKey(scoreboardKey) &&
                ScoreboardEntries.Count > 0;

            if (showScoreboard && scoreboardKey == KeyCode.Tab && InventoryGui.IsVisible() && InventoryGui.instance != null)
            {
                InventoryGui.instance.Hide();
            }

            SetActiveSafe(_scoreboardObj, showScoreboard);
            if (showScoreboard && _scoreboardText != null)
            {
                int roundNum = Math.Max(1, PropHuntState.RoundNumber);
                if (_scoreboardDirty || _lastScoreboardRound != roundNum)
                {
                    _scoreboardText.text = BuildScoreboardString(roundNum);
                    _scoreboardDirty = false;
                    _lastScoreboardRound = roundNum;
                }
            }
        }

        private static void UpdateCountdownCues(PropHuntPhase phase, int wholeSec, Player local)
        {
            if (phase != _lastCountdownPhase)
            {
                if (_lastCountdownPhase == PropHuntPhase.PreHide && phase == PropHuntPhase.ActiveHunt && local != null)
                {
                    TauntAudioManager.PlaySpatialTauntAt(local.transform.position, 3, 1.0f);
                }

                _lastCountdownPhase = phase;
                _lastCountdownWholeSec = -1;
            }

            if (wholeSec == _lastCountdownWholeSec || (_lastCountdownWholeSec >= 0 && wholeSec > _lastCountdownWholeSec))
            {
                return;
            }

            _lastCountdownWholeSec = wholeSec;

            if (local == null)
            {
                return;
            }

            if (phase == PropHuntPhase.PreHide && wholeSec >= 1 && wholeSec <= 5)
            {
                float pitch = 0.85f + (5 - wholeSec) * 0.08f;
                TauntAudioManager.PlaySpatialTauntAt(local.transform.position, 5, pitch);
            }
            else if (phase == PropHuntPhase.ActiveHunt && wholeSec >= 1 && wholeSec <= 10)
            {
                if (wholeSec == 10)
                {
                    ShowCenterNotification("10 SECONDS REMAINING!");
                }

                float pitch = 0.85f + (10 - wholeSec) * 0.045f;
                TauntAudioManager.PlaySpatialTauntAt(local.transform.position, 5, pitch);
            }
        }

        private static void HideAllPanels()
        {
            SetActiveSafe(_blindfoldObj, false);
            SetActiveSafe(_topBarObj, false);
            SetActiveSafe(_controlsHintObj, false);
            SetActiveSafe(_roundBannerObj, false);
            SetActiveSafe(_scoreboardObj, false);

            if (_topBarText != null)
            {
                _topBarText.color = DefaultTopBarColor;
            }

            if (_blindfoldText != null)
            {
                _blindfoldText.color = DefaultBlindfoldColor;
            }
        }

        private static void ResetDirtyTextCaches()
        {
            _lastBlindfoldSec = -1;
            _lastTopBarPhase = (PropHuntPhase)(-1);
            _lastTopBarSec = -1;
            _lastTopBarRole = (PlayerRole)(-1);
            _lastTopBarMode = (MatchMode)(-1);
            _lastTopBarArena = null;
            _lastTopBarCountA = -1;
            _lastTopBarCountB = -1;
            _lastTopBarCountC = -1;
            _lastHintKind = 0;
            _lastHintMode = (MatchMode)(-1);
            _lastHintTauntSec = -1;
            _lastHintSpectateLabel = null;
            _lastBannerWinner = (WinningTeam)(-1);
            _lastBannerSummary = null;
            _lastBannerSec = -1;
        }

        private static void ResetCountdownTrackers()
        {
            _lastCountdownPhase = PropHuntPhase.Lobby;
            _lastCountdownWholeSec = -1;
        }

        private static bool IsTextInputBlocking()
        {
            return global::Console.IsVisible() ||
                   TextInput.IsVisible() ||
                   (Chat.instance != null && Chat.instance.HasFocus());
        }

        private static void BuildGui()
        {
            DestroyGui();

            if (GUIManager.CustomGUIFront == null || GUIManager.Instance == null)
            {
                return;
            }

            Font font = GUIManager.Instance.AveriaSerifBold;

            _rootObj = new GameObject("PropHuntHudRoot", typeof(RectTransform));
            _rootObj.transform.SetParent(GUIManager.CustomGUIFront.transform, false);
            StretchFull(_rootObj.GetComponent<RectTransform>());

            // Blindfold overlay (full screen)
            _blindfoldObj = CreatePanel(
                "PropHuntBlindfold",
                _rootObj.transform,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                new Color(0.02f, 0.02f, 0.04f, 1.0f));
            _blindfoldText = CreateTextElement(
                "BlindfoldText",
                _blindfoldObj.transform,
                font,
                34,
                DefaultBlindfoldColor,
                TextAnchor.MiddleCenter,
                new Vector2(0.15f, 0.25f),
                new Vector2(0.85f, 0.75f),
                Vector2.zero,
                Vector2.zero);

            // Top-center match bar
            _topBarObj = CreatePanel(
                "PropHuntTopBar",
                _rootObj.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-460f, -52f),
                new Vector2(460f, -12f),
                new Color(0.05f, 0.05f, 0.08f, 0.78f));
            _topBarText = CreateTextElement(
                "TopBarText",
                _topBarObj.transform,
                font,
                20,
                DefaultTopBarColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(10f, 2f),
                new Vector2(-10f, -2f));

            // Bottom-left Hider / Seeker / Spectator controls hint
            _controlsHintObj = CreatePanel(
                "PropHuntControlsHint",
                _rootObj.transform,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(20f, 20f),
                new Vector2(960f, 58f),
                new Color(0.05f, 0.05f, 0.08f, 0.72f));
            _controlsHintText = CreateTextElement(
                "ControlsHintText",
                _controlsHintObj.transform,
                font,
                16,
                Color.white,
                TextAnchor.MiddleLeft,
                Vector2.zero,
                Vector2.one,
                new Vector2(12f, 2f),
                new Vector2(-12f, -2f));

            // End-of-round banner
            _roundBannerObj = CreatePanel(
                "PropHuntRoundBanner",
                _rootObj.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(-380f, 15f),
                new Vector2(380f, 220f),
                new Color(0.06f, 0.05f, 0.09f, 0.88f));
            _roundBannerText = CreateTextElement(
                "RoundBannerText",
                _roundBannerObj.transform,
                font,
                23,
                new Color(1f, 0.85f, 0.45f, 1f),
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(16f, 10f),
                new Vector2(-16f, -10f));
            _roundBannerText.verticalOverflow = VerticalWrapMode.Overflow;

            // Scoreboard overlay
            _scoreboardObj = CreatePanel(
                "PropHuntScoreboard",
                _rootObj.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(-330f, -235f),
                new Vector2(330f, 215f),
                new Color(0.04f, 0.04f, 0.07f, 0.90f));
            _scoreboardText = CreateTextElement(
                "ScoreboardText",
                _scoreboardObj.transform,
                font,
                18,
                Color.white,
                TextAnchor.UpperLeft,
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 16f),
                new Vector2(-20f, -16f));

            ResetDirtyTextCaches();
            _scoreboardDirty = true;
            _lastScoreboardRound = -1;
            HideAllPanels();
            _isHudHidden = true;
        }

        private static void DestroyGui()
        {
            if (_rootObj != null)
            {
                UnityEngine.Object.Destroy(_rootObj);
                _rootObj = null;
            }

            _blindfoldObj = null;
            _blindfoldText = null;
            _topBarObj = null;
            _topBarText = null;
            _controlsHintObj = null;
            _controlsHintText = null;
            _roundBannerObj = null;
            _roundBannerText = null;
            _scoreboardObj = null;
            _scoreboardText = null;
            _isHudHidden = false;
        }

        private static GameObject CreatePanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color backgroundColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = go.GetComponent<Image>();
            img.color = backgroundColor;
            img.raycastTarget = false;
            return go;
        }

        private static Text CreateTextElement(
            string name,
            Transform parent,
            Font font,
            int fontSize,
            Color color,
            TextAnchor alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Text text = go.GetComponent<Text>();
            if (font != null)
            {
                text.font = font;
            }
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.supportRichText = false;
            text.raycastTarget = false;

            Outline outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);

            return text;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }

        private static string FormatTime(int totalSeconds)
        {
            int total = Math.Max(0, totalSeconds);
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }

        private static string GetCachedKeyLabel(ref KeyCode cachedKey, ref string cachedLabel, KeyCode current)
        {
            if (cachedLabel == null || cachedKey != current)
            {
                cachedKey = current;
                cachedLabel = current.ToString();
            }

            return cachedLabel;
        }

        private static string GetPhaseLabel(PropHuntPhase phase)
        {
            switch (phase)
            {
                case PropHuntPhase.PreHide:
                    return "PRE-HIDE";
                case PropHuntPhase.ActiveHunt:
                    return "ACTIVE HUNT";
                case PropHuntPhase.RoundEnd:
                    return "ROUND END";
                case PropHuntPhase.Reset:
                    return "RESETTING";
                default:
                    return "LOBBY";
            }
        }

        private static string BuildScoreboardString(int roundNum)
        {
            ScoreboardSb.Clear();
            ScoreboardSb.Append("VALHEIM PROP HUNT  —  ROUND ");
            ScoreboardSb.Append(roundNum);
            ScoreboardSb.AppendLine();
            ScoreboardSb.AppendLine("----------------------------------------------------------");
            ScoreboardSb.AppendLine("Player                 Role        Wins  Elims  Status");
            ScoreboardSb.AppendLine("----------------------------------------------------------");

            for (int i = 0; i < ScoreboardEntries.Count; i++)
            {
                ScoreboardEntry e = ScoreboardEntries[i];
                string name = (e.PlayerName ?? "Viking").PadRight(22);
                if (name.Length > 22)
                {
                    name = name.Substring(0, 22);
                }

                string role = PropHuntState.RoleToString(e.Role).PadRight(11);
                string status = e.Alive ? "Alive" : "Out";
                ScoreboardSb.AppendLine($"{name} {role} {e.Wins,4}  {e.Eliminations,5}  {status}");
            }

            return ScoreboardSb.ToString();
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show), new[] { typeof(Container), typeof(int) })]
        private static class InventoryGuiShowPatch
        {
            private static bool Prefix(Container container)
            {
                if (PropHuntState.IsLocalParticipant &&
                    container == null &&
                    (PropHuntConfig.ScoreboardKey?.Value ?? KeyCode.F3) == KeyCode.Tab &&
                    Input.GetKey(KeyCode.Tab))
                {
                    return false;
                }

                return true;
            }
        }
    }
}
