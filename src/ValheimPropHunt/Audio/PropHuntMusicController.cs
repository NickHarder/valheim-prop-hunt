using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Audio
{
    /// <summary>
    /// Client-side dynamic Valheim 1.0 audio atmosphere controller:
    /// suppresses high-altitude sky wind roar via <see cref="AudioMan.SetIndoor"/>
    /// and drives authentic vanilla <see cref="MusicMan"/> combat tension stingers
    /// during Final-30s Overdrive, Storm Ring shrinking, and Hunter Revenge frenzy.
    /// </summary>
    public static class PropHuntMusicController
    {
        private const float SkyArenaWindSuppressMinY = 5400f;
        private const float CombatMusicRefreshIntervalSec = 6.0f;
        private const string CombatTrackKey = "combat";

        private static bool _indoorOverrideActive;
        private static bool _isInternalAudioCall;
        private static bool _combatMusicActive;
        private static float _combatRefreshAccum;

        public static bool IsIndoorOverrideActive => _indoorOverrideActive;
        public static bool IsCombatMusicActive => _combatMusicActive;

        public static void UpdateMusic(float dt)
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            if (!PropHuntState.IsInMatch || !PropHuntConfig.EffectiveMusicStingersEnabled)
            {
                if (_indoorOverrideActive || _combatMusicActive)
                {
                    Reset();
                }

                return;
            }

            // 1. Suppress high-altitude sky wind roar while inside the sky arena (Y >= 5400m).
            Player local = Player.m_localPlayer;
            bool inSkyArena = local != null
                ? local.transform.position.y >= SkyArenaWindSuppressMinY
                : PropHuntState.ArenaOrigin.y >= SkyArenaWindSuppressMinY;

            if (inSkyArena)
            {
                ApplyIndoorWindSuppression(true);
            }
            else if (_indoorOverrideActive)
            {
                ApplyIndoorWindSuppression(false);
            }

            // 2. Drive MusicMan "combat" track during high-tension hunt phases; reset on round end / lobby.
            PropHuntPhase phase = PropHuntState.CurrentPhase;
            bool shouldPlayCombat =
                phase == PropHuntPhase.ActiveHunt &&
                (PropHuntState.IsHuntOverdrive ||
                 PropHuntState.IsStormRingActive ||
                 PropHuntState.CurrentMode == MatchMode.HunterRevenge);

            if (shouldPlayCombat)
            {
                MusicMan music = MusicMan.instance;
                if (music != null)
                {
                    if (!_combatMusicActive)
                    {
                        _combatMusicActive = true;
                        _combatRefreshAccum = 0f;
                        music.LocationMusic(CombatTrackKey);
                        music.TriggerMusic(CombatTrackKey);
                        music.ResetCombatTimer();
                    }
                    else
                    {
                        _combatRefreshAccum += dt > 0f ? dt : 0f;
                        if (_combatRefreshAccum >= CombatMusicRefreshIntervalSec)
                        {
                            _combatRefreshAccum = 0f;
                            music.ResetCombatTimer();
                            music.TriggerMusic(CombatTrackKey);
                        }
                    }
                }
            }
            else if (_combatMusicActive &&
                     (phase == PropHuntPhase.RoundEnd ||
                      phase == PropHuntPhase.Reset ||
                      phase == PropHuntPhase.Lobby ||
                      phase == PropHuntPhase.PreHide))
            {
                ClearCombatMusic();
            }
        }

        public static void Reset()
        {
            if (GUIManager.IsHeadless())
            {
                _indoorOverrideActive = false;
                _combatMusicActive = false;
                _combatRefreshAccum = 0f;
                return;
            }

            if (_indoorOverrideActive)
            {
                ApplyIndoorWindSuppression(false);
            }

            if (_combatMusicActive)
            {
                ClearCombatMusic();
            }
        }

        private static void ApplyIndoorWindSuppression(bool suppress)
        {
            _indoorOverrideActive = suppress;

            AudioMan audio = AudioMan.instance;
            if (audio == null)
            {
                return;
            }

            if (suppress && audio.m_indoor)
            {
                return;
            }

            _isInternalAudioCall = true;
            try
            {
                audio.SetIndoor(suppress);
            }
            finally
            {
                _isInternalAudioCall = false;
            }
        }

        private static void ClearCombatMusic()
        {
            _combatMusicActive = false;
            _combatRefreshAccum = 0f;

            MusicMan music = MusicMan.instance;
            if (music == null)
            {
                return;
            }

            music.LocationMusic(string.Empty);
            music.Reset();
        }

        [HarmonyPatch(typeof(AudioMan), nameof(AudioMan.SetIndoor), new[] { typeof(bool) })]
        private static class AudioManSetIndoorPatch
        {
            private static void Prefix([HarmonyArgument(0)] ref bool indoor)
            {
                if (!_isInternalAudioCall && _indoorOverrideActive && !indoor)
                {
                    indoor = true;
                }
            }
        }
    }
}
