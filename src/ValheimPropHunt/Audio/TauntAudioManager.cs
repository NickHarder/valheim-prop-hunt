using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;
using ValheimPropHunt.Match;
using ValheimPropHunt.UI;

namespace ValheimPropHunt.Audio
{
    public static class TauntAudioManager
    {
        private static readonly IReadOnlyList<string> TauntPrefabs = PropCatalog.VerifiedTauntPrefabs;
        private static readonly int[] TauntPrefabHashes = BuildTauntPrefabHashes();
        private static readonly AnimationCurve SpatialRolloffCurve = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(3.5f, 0.90f),
            new Keyframe(12f, 0.52f),
            new Keyframe(25f, 0.22f),
            new Keyframe(38f, 0.06f),
            new Keyframe(48f, 0f));

        public static IReadOnlyList<string> RegisteredTauntPrefabs => PropCatalog.VerifiedTauntPrefabs;

        public static Func<long, bool> ValidateAuthoritativeTauntSender;

        public static event Action<long> OnServerTauntAccepted;
        public static event Action<Vector3> OnServerTauntBroadcast;

        private static readonly Dictionary<long, float> ServerLastTauntByPeer = new Dictionary<long, float>();

        private static float _lastLocalTauntTime = -999f;
        private static float _lastAutoTauntTime = -999f;
        private static float _hiderRoundStartTime = -999f;
        private static bool _climaxPulseTriggered;
        private static PropHuntPhase _lastObservedPhase = PropHuntPhase.Lobby;

        public static float CooldownRemaining
        {
            get
            {
                float cooldown = PropHuntConfig.EffectiveTauntCooldownSeconds;
                float elapsed = Time.unscaledTime - _lastLocalTauntTime;
                return Mathf.Max(0f, cooldown - elapsed);
            }
        }

        public static void ResetTimers()
        {
            _lastLocalTauntTime = -999f;
            _lastAutoTauntTime = -999f;
            _hiderRoundStartTime = Time.unscaledTime;
            _climaxPulseTriggered = false;
            ServerLastTauntByPeer.Clear();
        }

        public static bool TryTriggerLocalTaunt(bool grantReward = true)
        {
            Player local = Player.m_localPlayer;
            if (local == null ||
                !PropHuntState.IsRoundActive ||
                PropHuntState.GetRole(local) != PlayerRole.Hider ||
                !PropHuntState.IsAlive(local) ||
                PropHuntState.IsPlayerPetrified(local))
            {
                return false;
            }

            if (CooldownRemaining > 0.05f)
            {
                return false;
            }

            float now = Time.unscaledTime;
            _lastLocalTauntTime = now;
            _lastAutoTauntTime = now;

            int tauntIndex = UnityEngine.Random.Range(0, TauntPrefabs.Count);
            float pitch = UnityEngine.Random.Range(0.92f, 1.12f);
            DisguiseVisualController.TriggerTauntBounce(local, tauntIndex);
            MatchStateMachine.SendTauntRequest(local.transform.position, tauntIndex, pitch);

            if (grantReward && PropHuntState.IsActiveHunt)
            {
                float heal = PropHuntConfig.EffectiveTauntHealHp;
                if (heal > 0f)
                {
                    local.SetHealth(Mathf.Min(local.GetMaxHealth(), local.GetHealth() + heal));
                }

                PropHuntState.TauntSpeedBurstUntil = now + 2.0f;
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    $"Taunt! (+{heal:0} HP & +15% Speed)",
                    0,
                    null,
                    false);
            }

            return true;
        }

        public static void UpdateInput()
        {
            PropHuntPhase phase = PropHuntState.CurrentPhase;
            if (phase != _lastObservedPhase)
            {
                _lastObservedPhase = phase;
                if (phase == PropHuntPhase.ActiveHunt)
                {
                    _hiderRoundStartTime = Time.unscaledTime;
                    _lastAutoTauntTime = -999f;
                    _climaxPulseTriggered = false;
                }
                else if (phase == PropHuntPhase.PreHide || phase == PropHuntPhase.Lobby || phase == PropHuntPhase.Reset)
                {
                    ResetTimers();
                }
            }

            Player local = Player.m_localPlayer;
            if (local == null || !PropHuntState.IsRoundActive)
            {
                return;
            }

            if (PropHuntState.GetRole(local) != PlayerRole.Hider ||
                !PropHuntState.IsAlive(local) ||
                PropHuntState.IsPlayerPetrified(local))
            {
                return;
            }

            bool inOverdrive = PropHuntState.IsHuntOverdrive;
            float effectiveAutoInterval = inOverdrive
                ? PropHuntConfig.EffectiveOverdriveTauntIntervalSeconds
                : PropHuntConfig.EffectiveAutoTauntReminderSeconds;

            if (!_climaxPulseTriggered &&
                PropHuntState.IsActiveHunt &&
                PropHuntConfig.EffectiveFinalClimaxPulseSeconds > 0f &&
                PropHuntState.PhaseRemainingSec > 0.1f &&
                PropHuntState.PhaseRemainingSec <= PropHuntConfig.EffectiveFinalClimaxPulseSeconds)
            {
                _climaxPulseTriggered = true;
                _lastAutoTauntTime = Time.unscaledTime;
                int idx = UnityEngine.Random.Range(0, TauntPrefabs.Count);
                float pitch = UnityEngine.Random.Range(0.92f, 1.12f);
                DisguiseVisualController.TriggerTauntBounce(local, idx);
                MatchStateMachine.SendTauntRequest(local.transform.position, idx, pitch);
                local.Message(
                    MessageHud.MessageType.Center,
                    "HUNT OVERDRIVE! Sound pulse emitted!",
                    0,
                    null,
                    false);
            }
            else if (PropHuntState.IsActiveHunt && effectiveAutoInterval > 0f)
            {
                float now = Time.unscaledTime;
                float lastActivity = Mathf.Max(Mathf.Max(_lastLocalTauntTime, _lastAutoTauntTime), _hiderRoundStartTime);
                if (now - lastActivity >= effectiveAutoInterval)
                {
                    _lastAutoTauntTime = now;
                    if (PropHuntConfig.EffectiveForceAutoTaunt || inOverdrive)
                    {
                        int idx = UnityEngine.Random.Range(0, TauntPrefabs.Count);
                        float pitch = UnityEngine.Random.Range(0.92f, 1.12f);
                        DisguiseVisualController.TriggerTauntBounce(local, idx);
                        MatchStateMachine.SendTauntRequest(local.transform.position, idx, pitch);
                        local.Message(
                            MessageHud.MessageType.TopLeft,
                            inOverdrive ? "Overdrive pulse emitted!" : "Auto-Taunt triggered!",
                            0,
                            null,
                            false);
                    }
                    else
                    {
                        local.Message(
                            MessageHud.MessageType.Center,
                            "Taunt reminder: press [T] to emit a 3D prop sound!",
                            0,
                            null,
                            true);
                    }
                }
            }

            if (IsUiBlockingInput())
            {
                return;
            }

            KeyCode tauntKey = PropHuntConfig.TauntKey != null ? PropHuntConfig.TauntKey.Value : KeyCode.T;
            if (Input.GetKeyDown(tauntKey))
            {
                TryTriggerLocalTaunt(true);
            }
        }

        public static void HandleTauntServer(long sender, ZPackage pkg)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || pkg == null || !PropHuntState.IsRoundActive)
            {
                return;
            }

            long senderZdoId = pkg.ReadLong();
            Vector3 worldPos = pkg.ReadVector3();
            int tauntIndex = pkg.ReadInt();
            float pitch = Mathf.Clamp(pkg.ReadSingle(), 0.75f, 1.35f);

            float now = Time.realtimeSinceStartup;
            float baseInterval = PropHuntConfig.EffectiveTauntCooldownSeconds;
            if (PropHuntState.IsHuntOverdrive)
            {
                baseInterval = Mathf.Min(baseInterval, PropHuntConfig.EffectiveOverdriveTauntIntervalSeconds);
            }

            float minInterval = Mathf.Max(0.5f, baseInterval * 0.8f);
            if (ServerLastTauntByPeer.TryGetValue(sender, out float prevTime) && now - prevTime < minInterval)
            {
                return;
            }

            if (ValidateAuthoritativeTauntSender != null)
            {
                if (!ValidateAuthoritativeTauntSender(sender))
                {
                    return;
                }
            }

            if (sender != 0L)
            {
                ZNetPeer peer = ZNet.instance.GetPeer(sender);
                if (peer == null)
                {
                    return;
                }

                if (!peer.m_characterID.IsNone() && ZDOMan.instance != null)
                {
                    ZDO zdo = ZDOMan.instance.GetZDO(peer.m_characterID);
                    if (zdo != null)
                    {
                        if (ValidateAuthoritativeTauntSender == null)
                        {
                            bool isAlive = zdo.GetBool(PropHuntState.HashAlive, true);
                            bool isPetrified = (zdo.GetInt(PropHuntState.HashPropFlags, 0) & PropHuntState.PropFlagPetrified) != 0;
                            bool invalidRole = PropHuntState.CurrentMode.IsCompetitive() &&
                                               zdo.GetInt(PropHuntState.HashRole, 0) != (int)PlayerRole.Hider;
                            if (!isAlive || isPetrified || invalidRole)
                            {
                                return;
                            }
                        }

                        Vector3 zdoPos = zdo.GetPosition();
                        if (Vector3.Distance(worldPos, zdoPos) > 15f)
                        {
                            worldPos = zdoPos;
                        }
                    }
                }
            }

            ServerLastTauntByPeer[sender] = now;
            OnServerTauntAccepted?.Invoke(sender);

            int count = TauntPrefabs.Count;
            int safeIndex = count > 0 ? ((tauntIndex % count) + count) % count : 0;
            MatchStateMachine.BroadcastTauntToAll(senderZdoId, worldPos, safeIndex, pitch);
            OnServerTauntBroadcast?.Invoke(worldPos);
        }

        public static void HandleTauntClient(ZPackage pkg)
        {
            if (pkg == null)
            {
                return;
            }

            long senderPlayerId = pkg.ReadLong();
            Vector3 worldPos = pkg.ReadVector3();
            int tauntIndex = pkg.ReadInt();
            float pitch = Mathf.Clamp(pkg.ReadSingle(), 0.75f, 1.35f);

            PlaySpatialTauntAt(worldPos, tauntIndex, pitch);
            if (senderPlayerId == 0L)
            {
                PropHuntBotController.TriggerClientHiderBotTauntBounceNear(worldPos, tauntIndex);
            }
            else
            {
                TriggerTauntBounceForSenderClient(senderPlayerId, tauntIndex);
            }
        }

        private static void TriggerTauntBounceForSenderClient(long senderPlayerId, int tauntIndex)
        {
            if (senderPlayerId == 0L || GUIManager.IsHeadless())
            {
                return;
            }

            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers == null)
            {
                return;
            }

            for (int i = 0; i < allPlayers.Count; i++)
            {
                Player player = allPlayers[i];
                if (player != null && player.GetPlayerID() == senderPlayerId)
                {
                    DisguiseVisualController.TriggerTauntBounce(player, tauntIndex);
                    return;
                }
            }
        }

        public static void PlaySpatialTauntAt(Vector3 worldPos, int tauntIndex, float pitch)
        {
            PlaySpatialTauntAt(worldPos, tauntIndex, pitch, 0.95f);
        }

        public static void PlaySpatialTauntAt(Vector3 worldPos, int tauntIndex, float pitch, float volume)
        {
            if (ZNetScene.instance == null)
            {
                return;
            }

            GameObject sfxPrefab = ResolveTauntPrefab(tauntIndex);
            if (sfxPrefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(sfxPrefab, worldPos, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance == null)
            {
                return;
            }

            ZSFX zsfx = instance.GetComponentInChildren<ZSFX>(true);
            AudioSource source = instance.GetComponentInChildren<AudioSource>(true);

            if (source == null)
            {
                source = instance.AddComponent<AudioSource>();
            }

            float safeVolume = Mathf.Clamp01(volume);
            ConfigureSpatialAudioSource(source, pitch, safeVolume);

            if (zsfx != null)
            {
                zsfx.m_playOnAwake = false;
                zsfx.m_minPitch = pitch;
                zsfx.m_maxPitch = pitch;
                zsfx.m_minVol = safeVolume;
                zsfx.m_maxVol = safeVolume;
                if (zsfx.m_audioSource == null)
                {
                    zsfx.m_audioSource = source;
                }
                zsfx.Play();
            }
            else if (source.clip != null)
            {
                source.Play();
            }

            float lifetime = source.clip != null ? Mathf.Max(2.5f, source.clip.length + 0.5f) : 4.0f;
            UnityEngine.Object.Destroy(instance, lifetime);
        }

        private static GameObject ResolveTauntPrefab(int tauntIndex)
        {
            int count = TauntPrefabHashes.Length;
            if (count == 0)
            {
                return null;
            }

            int start = ((tauntIndex % count) + count) % count;

            for (int offset = 0; offset < count; offset++)
            {
                int idx = (start + offset) % count;
                GameObject prefab = ZNetScene.instance.GetPrefab(TauntPrefabHashes[idx]);
                if (prefab != null)
                {
                    return prefab;
                }
            }

            return null;
        }

        private static int[] BuildTauntPrefabHashes()
        {
            int count = TauntPrefabs.Count;
            int[] hashes = new int[count];
            for (int i = 0; i < count; i++)
            {
                hashes[i] = StringExtensionMethods.GetStableHashCode(TauntPrefabs[i]);
            }

            return hashes;
        }

        private static void ConfigureSpatialAudioSource(AudioSource source, float pitch, float volume)
        {
            if (source == null)
            {
                return;
            }

            if (AudioMan.instance != null && AudioMan.instance.m_ambientMixer != null)
            {
                source.outputAudioMixerGroup = AudioMan.instance.m_ambientMixer;
            }

            source.spatialBlend = 1.0f;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.minDistance = 3.5f;
            source.maxDistance = 48f;
            source.dopplerLevel = 0f;
            source.spread = 22f;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, SpatialRolloffCurve);
            source.pitch = pitch;
            source.volume = volume;
        }

        private static bool IsUiBlockingInput()
        {
            return PropHuntMenuPanel.IsMenuOpen ||
                   global::Console.IsVisible() ||
                   TextInput.IsVisible() ||
                   Menu.IsVisible() ||
                   InventoryGui.IsVisible() ||
                   Minimap.IsOpen() ||
                   (Chat.instance != null && Chat.instance.HasFocus());
        }
    }
}
