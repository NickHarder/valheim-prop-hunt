using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.UI;

namespace ValheimPropHunt.Disguise
{
    public static class PropSampler
    {
        // Include: layer 10 (piece), layer 15 (Default_small), layer 20 (static_solid)
        // Exclude: layer 9 (character), 11 (terrain), 21 (piece_nonsolid), 26 (character_trigger)
        private const int SampleLayerMask = (1 << 10) | (1 << 15) | (1 << 20);
        private const int OpenWorldSampleLayerMask = (1 << 0) | (1 << 10) | (1 << 12) | (1 << 15) | (1 << 20);
        private const float MaxSampleDistance = 8.0f;

        private static readonly RaycastHit[] HitBuffer = new RaycastHit[24];
        private static readonly List<Renderer> SharedSampleRenderers = new List<Renderer>(16);
        private static readonly List<Collider> SharedSampleColliders = new List<Collider>(8);
        private static readonly Regex KeyPromptBracketRegex = new Regex(@"\[[^\]]*\]", RegexOptions.Compiled);
        private static readonly Regex RichTextTagRegex = new Regex(@"</?(?:color|b|i|size|material)[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MultiSpaceRegex = new Regex(@"\s{2,}", RegexOptions.Compiled);

        private static float _lastDisguiseTime = float.NegativeInfinity;

        private static int _cachedColliderId;
        private static int _cachedWhitelistGen = -1;
        private static bool _cachedOpenWorld;
        private static bool _cachedValid;
        private static PropWhitelistEntry _cachedEntry;
        private static string _cachedDisplayName = string.Empty;
        private static ZNetView _cachedNview;
        private static SkyArenaManager.CustomArenaPropProxy _cachedCustomProxy;

        // 3D Reticle Prop Highlight (reversible MaterialPropertyBlock warm-emerald tint, zero material leaks)
        private static readonly int ShaderPropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Color ReticleHighlightEmissionColor = new Color(0.14f, 0.44f, 0.22f, 1.0f);
        private static MaterialPropertyBlock _reticleHighlightBlock;
        private static GameObject _highlightedTargetRoot;
        private static readonly List<Renderer> _highlightedRenderers = new List<Renderer>(16);

        public static event Action<ZDOID> OnLocalPossessPropRequested;

        public static bool CanLocalHiderSamplePropNow(Player local)
        {
            if (local == null ||
                !PropHuntState.IsRoundActive ||
                !PropHuntState.IsLocalHider ||
                !PropHuntState.IsAlive(local) ||
                local.IsDead() ||
                PropHuntState.IsPlayerPetrified(local))
            {
                return false;
            }

            if (ShouldBlockPropSampling(PropHuntState.CurrentMode, PropHuntState.CurrentPhase))
            {
                return false;
            }

            int maxSwaps = PropHuntConfig.EffectiveMaxHuntDisguiseSwaps;
            if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt &&
                maxSwaps >= 0 &&
                PropHuntState.LocalDisguiseSwapsUsed >= maxSwaps)
            {
                return false;
            }

            return true;
        }

        public static void UpdateReticlePropHighlight(GameObject targetRoot)
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            if (targetRoot == null)
            {
                ClearReticlePropHighlight();
                return;
            }

            if (_highlightedTargetRoot == targetRoot)
            {
                return;
            }

            ClearReticlePropHighlight();

            if (_reticleHighlightBlock == null)
            {
                _reticleHighlightBlock = new MaterialPropertyBlock();
                _reticleHighlightBlock.SetColor(ShaderPropEmissionColor, ReticleHighlightEmissionColor);
            }

            _highlightedTargetRoot = targetRoot;
            _highlightedRenderers.Clear();
            targetRoot.GetComponentsInChildren(false, _highlightedRenderers);
            for (int i = 0; i < _highlightedRenderers.Count; i++)
            {
                Renderer r = _highlightedRenderers[i];
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                {
                    continue;
                }

                r.SetPropertyBlock(_reticleHighlightBlock);
            }
        }

        public static void ClearReticlePropHighlight()
        {
            for (int i = 0; i < _highlightedRenderers.Count; i++)
            {
                Renderer r = _highlightedRenderers[i];
                if (r != null)
                {
                    r.SetPropertyBlock(null);
                }
            }

            _highlightedRenderers.Clear();
            _highlightedTargetRoot = null;
        }

        public static string ResolveLocalizedPropNameForHash(int prefabHash)
        {
            if (prefabHash == 0)
            {
                return string.Empty;
            }

            string fallbackName = PropWhitelist.TryGetEntry(prefabHash, out PropWhitelistEntry entry) && entry != null
                ? entry.PrefabName
                : string.Empty;

            if (ZNetScene.instance != null)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
                if (prefab != null)
                {
                    string resolved = ResolvePrefabHoverText(prefab, string.IsNullOrEmpty(fallbackName) ? prefab.name : fallbackName);
                    if (!string.IsNullOrEmpty(resolved))
                    {
                        return resolved;
                    }
                }
            }

            return FormatFallbackPrefabName(fallbackName);
        }

        public static bool ShouldBlockPropSampling(MatchMode mode, PropHuntPhase phase)
        {
            if (mode == MatchMode.GuessWho)
            {
                return true;
            }

            return mode == MatchMode.PropRoulette && phase == PropHuntPhase.ActiveHunt;
        }

        public static void Update()
        {
            if (!PropHuntState.IsInMatch && !DisguiseVisualController.HasActiveDisguises)
            {
                return;
            }

            List<Player> players = Player.GetAllPlayers();
            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    Player p = players[i];
                    if (p == null || p.m_nview == null || !p.m_nview.IsValid())
                    {
                        continue;
                    }

                    DisguiseVisualController.SyncDisguiseVisuals(p);
                }
            }

            if (PropHuntState.CurrentMode == MatchMode.GuessWho)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || !PropHuntState.IsRoundActive || !PropHuntState.IsLocalHider)
            {
                return;
            }

            if (!PropHuntState.IsAlive(local) || local.IsDead() || !local.TakeInput() || IsUiBlockingInput())
            {
                return;
            }

            KeyCode disguiseKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
            bool pressedDisguise = Input.GetKeyDown(disguiseKey);
            bool pressedOpenWorldInteractMorph =
                !pressedDisguise &&
                IsOpenWorldDynamicMorphActive() &&
                !PropHuntState.IsLocalDisguised &&
                Input.GetKeyDown(KeyCode.E) &&
                TrySamplePropUnderCrosshair(local, out _, out _, out _, out _);

            if (pressedDisguise || pressedOpenWorldInteractMorph)
            {
                TrySampleAndDisguiseLocalPlayer();
            }
        }

        internal static bool IsOpenWorldDynamicMorphActive()
        {
            return PropHuntState.IsInMatch &&
                   (PropHuntState.IsOpenWorldMatch ||
                    ValheimPropHunt.Arena.GroundedArenaLocator.IsOpenWorldArenaName(PropHuntState.ActiveArenaName));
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

        public static bool TrySamplePropUnderCrosshair(
            Player local,
            out ZNetView targetNview,
            out Collider targetCollider,
            out PropWhitelistEntry entry,
            out string displayName)
        {
            return TrySamplePropUnderCrosshairInternal(
                local,
                out targetNview,
                out _,
                out targetCollider,
                out entry,
                out displayName);
        }

        private static bool TrySamplePropUnderCrosshairInternal(
            Player local,
            out ZNetView targetNview,
            out SkyArenaManager.CustomArenaPropProxy customProxy,
            out Collider targetCollider,
            out PropWhitelistEntry entry,
            out string displayName)
        {
            targetNview = null;
            customProxy = null;
            targetCollider = null;
            entry = default;
            displayName = string.Empty;

            if (local == null || PropHuntState.CurrentMode == MatchMode.GuessWho)
            {
                return false;
            }

            int hitCount = RaycastSortedHits(local);
            if (hitCount <= 0)
            {
                return false;
            }

            int whitelistGen = PropWhitelist.Generation;
            bool isOpenWorld = IsOpenWorldDynamicMorphActive();

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = HitBuffer[i].collider;
                if (col == null || col.transform.IsChildOf(local.transform))
                {
                    continue;
                }

                int colliderId = col.GetInstanceID();
                if (colliderId != 0 &&
                    colliderId == _cachedColliderId &&
                    whitelistGen == _cachedWhitelistGen &&
                    isOpenWorld == _cachedOpenWorld &&
                    ((_cachedNview != null && _cachedNview.IsValid() && _cachedNview.GetZDO() != null) ||
                     _cachedCustomProxy != null))
                {
                    if (!_cachedValid)
                    {
                        return false;
                    }

                    targetNview = _cachedNview;
                    customProxy = _cachedCustomProxy;
                    targetCollider = col;
                    entry = _cachedEntry;
                    displayName = _cachedDisplayName;
                    return true;
                }

                ZNetView nview = col.GetComponentInParent<ZNetView>();
                if (nview == null || !nview.IsValid() || nview.GetZDO() == null)
                {
                    SkyArenaManager.CustomArenaPropProxy proxy = col.GetComponentInParent<SkyArenaManager.CustomArenaPropProxy>();
                    if (proxy == null || string.IsNullOrWhiteSpace(proxy.MappedVanillaPrefabName))
                    {
                        continue;
                    }

                    _cachedColliderId = colliderId;
                    _cachedWhitelistGen = whitelistGen;
                    _cachedOpenWorld = isOpenWorld;
                    _cachedNview = null;
                    _cachedCustomProxy = proxy;

                    int mappedHash = StringExtensionMethods.GetStableHashCode(proxy.MappedVanillaPrefabName);
                    if (!PropWhitelist.TryGetEntry(mappedHash, out entry) || entry == null)
                    {
                        _cachedValid = false;
                        _cachedEntry = default;
                        _cachedDisplayName = string.Empty;
                        return false;
                    }

                    displayName = !string.IsNullOrWhiteSpace(proxy.DisplayName)
                        ? proxy.DisplayName
                        : FormatFallbackPrefabName(entry.PrefabName);
                    _cachedValid = true;
                    _cachedEntry = entry;
                    _cachedDisplayName = displayName;
                    customProxy = proxy;
                    targetCollider = col;
                    return true;
                }

                _cachedColliderId = colliderId;
                _cachedWhitelistGen = whitelistGen;
                _cachedOpenWorld = isOpenWorld;
                _cachedNview = nview;
                _cachedCustomProxy = null;

                int prefabHash = nview.GetZDO().GetPrefab();
                bool resolved = PropWhitelist.TryGetStaticEntry(prefabHash, out entry);
                if (!resolved && isOpenWorld)
                {
                    resolved = TryValidateDynamicOpenWorldVillageProp(nview, out entry);
                }

                if (!resolved || entry == null)
                {
                    _cachedValid = false;
                    _cachedEntry = default;
                    _cachedDisplayName = string.Empty;
                    return false;
                }

                displayName = ResolveDisplayName(nview, col, entry.PrefabName);
                _cachedValid = true;
                _cachedEntry = entry;
                _cachedDisplayName = displayName;
                targetNview = nview;
                targetCollider = col;
                return true;
            }

            return false;
        }

        private static bool TryValidateDynamicOpenWorldVillageProp(
            ZNetView targetNview,
            out PropWhitelistEntry entry)
        {
            entry = null;
            if (targetNview == null || !targetNview.IsValid() || ZNetScene.instance == null)
            {
                return false;
            }

            ZDO zdo = targetNview.GetZDO();
            if (zdo == null)
            {
                return false;
            }

            // Enforce Open-World play radius
            Vector3 origin = PropHuntState.ArenaOrigin;
            if (origin.sqrMagnitude > 1f)
            {
                float playRadius = Mathf.Max(25f, Mathf.Max(PropHuntState.ActiveArenaRadius, PropHuntConfig.EffectiveOpenWorldRadius));
                Vector3 pos = targetNview.transform.position;
                float dx = pos.x - origin.x;
                float dz = pos.z - origin.z;
                if ((dx * dx + dz * dz) > (playRadius * playRadius))
                {
                    return false;
                }
            }

            int prefabHash = zdo.GetPrefab();
            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab == null)
            {
                return false;
            }

            bool isCharacterOrPlayer =
                targetNview.GetComponentInParent<Player>() != null ||
                targetNview.GetComponentInParent<Character>() != null ||
                targetNview.GetComponentInChildren<Character>(true) != null;
            bool isDoorOrPortal =
                targetNview.GetComponentInParent<Door>() != null ||
                targetNview.GetComponentInChildren<Door>(true) != null ||
                targetNview.GetComponentInParent<TeleportWorld>() != null ||
                targetNview.GetComponentInChildren<TeleportWorld>(true) != null;

            if (isCharacterOrPlayer || isDoorOrPortal ||
                targetNview.GetComponentInParent<Bed>() != null ||
                targetNview.GetComponentInChildren<Bed>(true) != null ||
                targetNview.GetComponentInParent<Ship>() != null ||
                targetNview.GetComponentInChildren<Ship>(true) != null ||
                targetNview.GetComponentInParent<Vagon>() != null ||
                targetNview.GetComponentInChildren<Vagon>(true) != null ||
                targetNview.GetComponentInParent<TombStone>() != null ||
                targetNview.GetComponentInChildren<TombStone>(true) != null ||
                targetNview.GetComponentInParent<PrivateArea>() != null ||
                targetNview.GetComponentInChildren<PrivateArea>(true) != null ||
                targetNview.GetComponentInParent<MineRock5>() != null ||
                targetNview.GetComponentInChildren<MineRock5>(true) != null)
            {
                return false;
            }

            if (!TryMeasureLivePropSize(targetNview.gameObject, out Vector3 size))
            {
                return false;
            }

            float maxAxis = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            float minAxis = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            if (!PropCatalog.IsSafeDynamicVillagePropNameAndBounds(
                    prefab.name,
                    maxAxis,
                    minAxis,
                    isCharacterOrPlayer,
                    isDoorOrPortal))
            {
                return false;
            }

            PropSizeTier tier = PropCatalog.ClassifyDynamicPropTier(maxAxis);
            if (!PropWhitelist.MatchesTierFilter(tier, PropHuntConfig.EffectivePropTierFilter))
            {
                return false;
            }

            float radiusHint = Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.45f, 0.28f, 0.55f);
            float heightHint = Mathf.Clamp(size.y, 0.50f, 1.80f);
            entry = new PropWhitelistEntry(
                prefab.name,
                prefabHash,
                tier,
                PropCatalog.GetDefaultTierMaxHp(tier),
                radiusHint,
                heightHint);
            PropWhitelist.RegisterDynamicOpenWorldEntry(entry);
            return true;
        }

        private static bool TryMeasureLivePropSize(GameObject targetObj, out Vector3 size)
        {
            size = Vector3.zero;
            if (targetObj == null)
            {
                return false;
            }

            bool hasBounds = false;
            Bounds combined = default;

            try
            {
                SharedSampleRenderers.Clear();
                targetObj.GetComponentsInChildren(false, SharedSampleRenderers);
                for (int i = 0; i < SharedSampleRenderers.Count; i++)
                {
                    Renderer r = SharedSampleRenderers[i];
                    if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                    {
                        continue;
                    }

                    Bounds rb = r.bounds;
                    if (rb.size.sqrMagnitude <= 1e-5f)
                    {
                        continue;
                    }

                    if (!hasBounds)
                    {
                        combined = rb;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(rb);
                    }
                }

                if (!hasBounds)
                {
                    SharedSampleColliders.Clear();
                    targetObj.GetComponentsInChildren(false, SharedSampleColliders);
                    for (int i = 0; i < SharedSampleColliders.Count; i++)
                    {
                        Collider c = SharedSampleColliders[i];
                        if (c == null || !c.enabled || c.isTrigger)
                        {
                            continue;
                        }

                        Bounds cb = c.bounds;
                        if (cb.size.sqrMagnitude <= 1e-5f)
                        {
                            continue;
                        }

                        if (!hasBounds)
                        {
                            combined = cb;
                            hasBounds = true;
                        }
                        else
                        {
                            combined.Encapsulate(cb);
                        }
                    }
                }
            }
            finally
            {
                SharedSampleRenderers.Clear();
                SharedSampleColliders.Clear();
            }

            if (!hasBounds)
            {
                return false;
            }

            size = combined.size;
            return size.sqrMagnitude > 1e-5f;
        }

        public static bool TryGetLookedAtWhitelistedProp(
            Player local,
            out PropWhitelistEntry entry,
            out string displayName)
        {
            return TryGetLookedAtWhitelistedProp(local, out entry, out displayName, out _);
        }

        public static bool TryGetLookedAtWhitelistedProp(
            Player local,
            out PropWhitelistEntry entry,
            out string displayName,
            out GameObject targetRoot)
        {
            targetRoot = null;
            if (!TrySamplePropUnderCrosshairInternal(
                    local,
                    out ZNetView nview,
                    out SkyArenaManager.CustomArenaPropProxy proxy,
                    out _,
                    out entry,
                    out displayName))
            {
                return false;
            }

            if (nview != null)
            {
                targetRoot = nview.gameObject;
            }
            else if (proxy != null)
            {
                targetRoot = proxy.gameObject;
            }

            return true;
        }

        public static bool TrySampleAndDisguiseLocalPlayer()
        {
            if (PropHuntState.CurrentMode == MatchMode.GuessWho)
            {
                return false;
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.m_nview == null || !local.m_nview.IsValid())
            {
                return false;
            }

            if (!PropHuntState.IsRoundActive || !PropHuntState.IsLocalHider || !PropHuntState.IsAlive(local) || local.IsDead())
            {
                return false;
            }

            if (PropHuntState.IsPlayerPetrified(local))
            {
                local.Message(MessageHud.MessageType.TopLeft, "Petrified! Wait for a teammate to rescue you!", 0, null, false);
                return false;
            }

            if (PropHuntState.CurrentMode == MatchMode.PropRoulette &&
                PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
            {
                local.Message(MessageHud.MessageType.TopLeft, "Prop Roulette active — disguises morph automatically!", 0, null, false);
                return false;
            }

            int maxSwaps = PropHuntConfig.EffectiveMaxHuntDisguiseSwaps;
            if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt &&
                maxSwaps >= 0 &&
                PropHuntState.LocalDisguiseSwapsUsed >= maxSwaps)
            {
                local.Message(MessageHud.MessageType.TopLeft, "No disguise swaps remaining this round!", 0, null, false);
                return false;
            }

            if (GameCamera.instance == null)
            {
                return false;
            }

            float cooldown = PropHuntConfig.DisguiseCooldownSeconds != null
                ? Mathf.Max(0f, PropHuntConfig.EffectiveDisguiseCooldownSeconds)
                : 2.0f;

            float elapsed = Time.unscaledTime - _lastDisguiseTime;
            if (elapsed < cooldown)
            {
                float remaining = cooldown - elapsed;
                local.Message(MessageHud.MessageType.TopLeft, $"Disguise cooldown: {remaining:0.0}s", 0, null, false);
                return false;
            }

            if (!TrySamplePropUnderCrosshairInternal(
                    local,
                    out ZNetView targetNview,
                    out SkyArenaManager.CustomArenaPropProxy customProxy,
                    out Collider targetCollider,
                    out PropWhitelistEntry entry,
                    out string sampledDisplayName))
            {
                if (TryRaycastNearestZNetView(local, out _, out _))
                {
                    local.Message(MessageHud.MessageType.TopLeft, "Cannot disguise as that object.", 0, null, false);
                }

                return false;
            }

            ZDO targetZdo = targetNview != null ? targetNview.GetZDO() : null;
            int prefabHash = targetZdo != null ? targetZdo.GetPrefab() : entry.PrefabHash;

            int propFlags = 0;
            Fireplace fp = targetNview != null ? targetNview.GetComponentInChildren<Fireplace>(true) : null;
            if (fp != null && (fp.IsBurning() || fp.m_infiniteFuel))
            {
                propFlags |= PropHuntState.PropFlagFireplaceBurning;
            }

            bool canPossessTarget =
                PropHuntConfig.EffectivePossessPropMode &&
                targetNview != null &&
                targetZdo != null &&
                !targetZdo.m_uid.IsNone() &&
                targetZdo.GetInt(PropHuntState.HashArenaTag, 0) != 0 &&
                targetZdo.GetInt(PropHuntState.HashDecoyTag, 0) == 0 &&
                targetNview.GetComponentInParent<Player>() == null &&
                targetNview.GetComponentInParent<Character>() == null &&
                targetNview.GetComponentInParent<Door>() == null;
            Transform targetPropTransform = targetNview != null
                ? targetNview.transform
                : (customProxy != null ? customProxy.transform : local.transform);
            Vector3 targetPropWorldPos = targetPropTransform.position;
            ZDOID targetZdoId = targetZdo != null ? targetZdo.m_uid : ZDOID.None;

            GameObject previewHolder = PropCloneFactory.CreateVisualPropClone(prefabHash, local.transform, propFlags);
            if (previewHolder == null)
            {
                return false;
            }

            bool canFit = PropColliderController.CanFitPropBounds(
                local,
                previewHolder,
                entry.ColliderHeightHint,
                out Vector3 safePos,
                entry.ColliderRadiusHint);
            if (!canFit)
            {
                previewHolder.SetActive(false);
                previewHolder.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(previewHolder);
                local.Message(MessageHud.MessageType.TopLeft, "Not enough room for that prop size here!", 0, null, false);
                return false;
            }

            if ((safePos - local.transform.position).sqrMagnitude > 1e-5f)
            {
                local.transform.position = safePos;
            }

            Hoverable hoverable = GetHoverable(targetNview, targetCollider);
            string spoofText = hoverable != null
                ? SanitizeHoverName(hoverable.GetHoverName())
                : (!string.IsNullOrEmpty(sampledDisplayName) ? sampledDisplayName : string.Empty);
            string toastName = !string.IsNullOrEmpty(spoofText) ? spoofText : FormatFallbackPrefabName(entry.PrefabName);
            float newMaxHp = PropWhitelist.GetMaxHp(entry.Tier);

            ApplyDisguiseHealth(local, newMaxHp);

            PropHuntState.SetHoverText(local, spoofText);
            PropHuntState.SetScaleHint(local, entry.ColliderHeightHint);

            float propYaw = Mathf.Repeat(targetPropTransform.eulerAngles.y, 360f);
            PropHuntState.SetLockedYaw(local, propYaw);
            PropOrbitCameraPatches.SyncLocalLockedYaw(propYaw);
            local.transform.rotation = Quaternion.Euler(0f, propYaw, 0f);

            PropHuntState.SetPropFlags(local, propFlags);
            PropHuntState.SetDisguiseHash(local, prefabHash);

            ClearReticlePropHighlight();
            DisguiseVisualController.ApplyPreparedDisguise(local, prefabHash, propFlags, previewHolder);

            if (canPossessTarget)
            {
                Vector3 snapTargetPos = new Vector3(targetPropWorldPos.x, local.transform.position.y, targetPropWorldPos.z);
                if (PropColliderController.CanFitPropBoundsAt(
                        local,
                        snapTargetPos,
                        previewHolder,
                        entry.ColliderHeightHint,
                        out Vector3 possessSafePos,
                        entry.ColliderRadiusHint,
                        targetPropTransform))
                {
                    local.transform.position = possessSafePos;
                    if (local.m_body != null && !local.m_body.isKinematic)
                    {
                        Vector3 vel = local.m_body.linearVelocity;
                        local.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
                    }

                    PropHuntState.SetLockedYaw(local, propYaw);
                    PropOrbitCameraPatches.SyncLocalLockedYaw(propYaw);
                    local.transform.rotation = Quaternion.Euler(0f, propYaw, 0f);
                    OnLocalPossessPropRequested?.Invoke(targetZdoId);
                }
            }

            _lastDisguiseTime = Time.unscaledTime;

            if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
            {
                PropHuntState.LocalDisguiseSwapsUsed++;
            }

            local.Message(MessageHud.MessageType.TopLeft, $"Disguised as {toastName}", 0, null, false);
            return true;
        }

        public static bool TryApplyRandomRouletteDisguise(Player local)
        {
            if (PropHuntState.CurrentMode == MatchMode.GuessWho ||
                local == null ||
                local.m_nview == null ||
                !local.m_nview.IsValid() ||
                !PropHuntState.IsRoundActive ||
                PropHuntState.GetRole(local) != PlayerRole.Hider ||
                !PropHuntState.IsAlive(local) ||
                local.IsDead() ||
                PropHuntState.IsPlayerPetrified(local) ||
                ZNetScene.instance == null)
            {
                return false;
            }

            IReadOnlyCollection<PropWhitelistEntry> entries = PropWhitelist.Entries;
            if (entries == null || entries.Count == 0)
            {
                return false;
            }

            int currentHash = PropHuntState.GetDisguiseHash(local);
            bool wildernessOnly = ValheimPropHunt.Arena.GroundedArenaLocator.IsWildernessOpenWorldArenaName(PropHuntState.ActiveArenaName);
            bool indoorHall = ValheimPropHunt.Arena.GroundedArenaLocator.IsIndoorHallArenaName(PropHuntState.ActiveArenaName);
            var primaryCandidates = new List<PropWhitelistEntry>(entries.Count);
            var smallFallbacks = new List<PropWhitelistEntry>();
            var sameHashFallbacks = new List<PropWhitelistEntry>();

            foreach (PropWhitelistEntry candidate in entries)
            {
                if (candidate == null || candidate.PrefabHash == 0)
                {
                    continue;
                }

                if (wildernessOnly && !ValheimPropHunt.Arena.GroundedArenaLocator.IsWildernessNaturalPropName(candidate.PrefabName))
                {
                    continue;
                }

                if (indoorHall && ValheimPropHunt.Arena.GroundedArenaLocator.IsOutdoorNaturePropName(candidate.PrefabName))
                {
                    continue;
                }

                if (candidate.PrefabHash != currentHash)
                {
                    primaryCandidates.Add(candidate);
                    if (candidate.Tier == PropSizeTier.Small)
                    {
                        smallFallbacks.Add(candidate);
                    }
                }
                else
                {
                    sameHashFallbacks.Add(candidate);
                }
            }

            ShuffleEntries(primaryCandidates);
            ShuffleEntries(smallFallbacks);

            if (TryApplyFirstFittingRouletteEntry(local, primaryCandidates))
            {
                return true;
            }

            if (TryApplyFirstFittingRouletteEntry(local, smallFallbacks))
            {
                return true;
            }

            return TryApplyFirstFittingRouletteEntry(local, sameHashFallbacks);
        }

        private static bool TryApplyFirstFittingRouletteEntry(Player local, List<PropWhitelistEntry> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                PropWhitelistEntry entry = candidates[i];
                GameObject prefab = ZNetScene.instance.GetPrefab(entry.PrefabHash);
                if (prefab == null)
                {
                    continue;
                }

                int propFlags = ResolvePrefabPropFlags(prefab);
                GameObject holder = PropCloneFactory.CreateVisualPropClone(entry.PrefabHash, local.transform, propFlags);
                if (holder == null)
                {
                    continue;
                }

                bool canFit = PropColliderController.CanFitPropBounds(
                    local,
                    holder,
                    entry.ColliderHeightHint,
                    out Vector3 safePos,
                    entry.ColliderRadiusHint);
                if (!canFit)
                {
                    holder.SetActive(false);
                    holder.transform.SetParent(null, false);
                    UnityEngine.Object.Destroy(holder);
                    continue;
                }

                if ((safePos - local.transform.position).sqrMagnitude > 1e-5f)
                {
                    local.transform.position = safePos;
                }

                string spoofText = ResolvePrefabHoverText(prefab, entry.PrefabName);
                string toastName = !string.IsNullOrEmpty(spoofText) ? spoofText : FormatFallbackPrefabName(entry.PrefabName);
                ApplyDisguiseHealth(local, PropWhitelist.GetMaxHp(entry.Tier));

                PropHuntState.SetHoverText(local, spoofText);
                PropHuntState.SetScaleHint(local, entry.ColliderHeightHint);

                float yaw = Mathf.Repeat(local.transform.eulerAngles.y, 360f);
                PropHuntState.SetLockedYaw(local, yaw);
                PropOrbitCameraPatches.SyncLocalLockedYaw(yaw);
                local.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                PropHuntState.SetPropFlags(local, propFlags);
                PropHuntState.SetDisguiseHash(local, entry.PrefabHash);

                DisguiseVisualController.ApplyPreparedDisguise(local, entry.PrefabHash, propFlags, holder);
                _lastDisguiseTime = Time.unscaledTime;

                HiderAbilityController.PlaySmokePuffAt(local.transform.position);
                local.Message(MessageHud.MessageType.TopLeft, $"PROP ROULETTE! Morphed into {toastName}!", 0, null, false);
                return true;
            }

            return false;
        }

        private static void ShuffleEntries(List<PropWhitelistEntry> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                PropWhitelistEntry tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        public static bool TryApplyFallbackDisguise(Player local, string preferredPrefab = "piece_chest_barrel")
        {
            if (PropHuntState.CurrentMode == MatchMode.GuessWho ||
                local == null || local.m_nview == null || !local.m_nview.IsValid() ||
                PropHuntState.IsDisguised(local) || !PropHuntState.IsAlive(local) || local.IsDead() ||
                ZNetScene.instance == null)
            {
                return false;
            }

            bool wildernessOnly = PropHuntState.IsInMatch &&
                                  ValheimPropHunt.Arena.GroundedArenaLocator.IsWildernessOpenWorldArenaName(PropHuntState.ActiveArenaName);
            if (wildernessOnly)
            {
                string[] wildernessPrefabs = ValheimPropHunt.Arena.GroundedArenaLocator.WildernessOpenWorldPropPrefabs;
                int startOffset = UnityEngine.Random.Range(0, wildernessPrefabs.Length);
                for (int i = 0; i < wildernessPrefabs.Length; i++)
                {
                    string name = wildernessPrefabs[(startOffset + i) % wildernessPrefabs.Length];
                    int hash = name.GetStableHashCode();
                    if (PropWhitelist.TryGetEntry(hash, out PropWhitelistEntry wildEntry) &&
                        TryApplyFallbackEntry(local, hash, wildEntry))
                    {
                        return true;
                    }
                }

                foreach (PropWhitelistEntry entry in PropWhitelist.Entries)
                {
                    if (entry != null &&
                        ValheimPropHunt.Arena.GroundedArenaLocator.IsWildernessNaturalPropName(entry.PrefabName) &&
                        TryApplyFallbackEntry(local, entry.PrefabHash, entry))
                    {
                        return true;
                    }
                }

                return false;
            }

            bool indoorHall = PropHuntState.IsInMatch &&
                              ValheimPropHunt.Arena.GroundedArenaLocator.IsIndoorHallArenaName(PropHuntState.ActiveArenaName);
            if (indoorHall)
            {
                string[] indoorPrefabs = ValheimPropHunt.Arena.GroundedArenaLocator.IndoorHallPreferredPropPrefabs;
                if (!string.IsNullOrEmpty(preferredPrefab) &&
                    !ValheimPropHunt.Arena.GroundedArenaLocator.IsOutdoorNaturePropName(preferredPrefab))
                {
                    int prefHash = preferredPrefab.GetStableHashCode();
                    if (PropWhitelist.TryGetEntry(prefHash, out PropWhitelistEntry prefEntry) &&
                        TryApplyFallbackEntry(local, prefHash, prefEntry))
                    {
                        return true;
                    }
                }

                int startOffset = UnityEngine.Random.Range(0, indoorPrefabs.Length);
                for (int i = 0; i < indoorPrefabs.Length; i++)
                {
                    string name = indoorPrefabs[(startOffset + i) % indoorPrefabs.Length];
                    int hash = name.GetStableHashCode();
                    if (PropWhitelist.TryGetEntry(hash, out PropWhitelistEntry indoorEntry) &&
                        TryApplyFallbackEntry(local, hash, indoorEntry))
                    {
                        return true;
                    }
                }

                foreach (PropWhitelistEntry entry in PropWhitelist.Entries)
                {
                    if (entry != null &&
                        !ValheimPropHunt.Arena.GroundedArenaLocator.IsOutdoorNaturePropName(entry.PrefabName) &&
                        TryApplyFallbackEntry(local, entry.PrefabHash, entry))
                    {
                        return true;
                    }
                }

                return false;
            }

            int preferredHash = !string.IsNullOrEmpty(preferredPrefab) ? preferredPrefab.GetStableHashCode() : 0;
            if (preferredHash != 0 &&
                PropWhitelist.TryGetEntry(preferredHash, out PropWhitelistEntry preferredEntry) &&
                TryApplyFallbackEntry(local, preferredHash, preferredEntry))
            {
                return true;
            }

            int woodChestHash = "piece_chest_wood".GetStableHashCode();
            if (woodChestHash != preferredHash &&
                PropWhitelist.TryGetEntry(woodChestHash, out PropWhitelistEntry woodEntry) &&
                TryApplyFallbackEntry(local, woodChestHash, woodEntry))
            {
                return true;
            }

            if (ZNetScene.instance.m_namedPrefabs != null)
            {
                foreach (KeyValuePair<int, GameObject> kvp in ZNetScene.instance.m_namedPrefabs)
                {
                    if (kvp.Key == preferredHash || kvp.Key == woodChestHash || kvp.Value == null)
                    {
                        continue;
                    }

                    if (PropWhitelist.TryGetEntry(kvp.Key, out PropWhitelistEntry candidate) &&
                        TryApplyFallbackEntry(local, kvp.Key, candidate))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryApplyFallbackEntry(Player local, int prefabHash, PropWhitelistEntry entry)
        {
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefabHash) : null;
            if (prefab == null)
            {
                return false;
            }

            int propFlags = ResolvePrefabPropFlags(prefab);
            GameObject holder = PropCloneFactory.CreateVisualPropClone(prefabHash, local.transform, propFlags);
            if (holder == null)
            {
                return false;
            }

            bool canFit = PropColliderController.CanFitPropBounds(
                local,
                holder,
                entry.ColliderHeightHint,
                out Vector3 safePos,
                entry.ColliderRadiusHint);
            if (!canFit)
            {
                holder.SetActive(false);
                holder.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(holder);
                return false;
            }

            if ((safePos - local.transform.position).sqrMagnitude > 1e-5f)
            {
                local.transform.position = safePos;
            }

            string spoofText = ResolvePrefabHoverText(prefab, entry.PrefabName);
            ApplyDisguiseHealth(local, PropWhitelist.GetMaxHp(entry.Tier));

            PropHuntState.SetHoverText(local, spoofText);
            PropHuntState.SetScaleHint(local, entry.ColliderHeightHint);

            float yaw = Mathf.Repeat(local.transform.eulerAngles.y, 360f);
            PropHuntState.SetLockedYaw(local, yaw);
            PropOrbitCameraPatches.SyncLocalLockedYaw(yaw);
            local.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            PropHuntState.SetPropFlags(local, propFlags);
            PropHuntState.SetDisguiseHash(local, prefabHash);

            DisguiseVisualController.ApplyPreparedDisguise(local, prefabHash, propFlags, holder);
            _lastDisguiseTime = Time.unscaledTime;

            string disguiseKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.DisguiseKey, KeyCode.G);
            local.Message(
                MessageHud.MessageType.TopLeft,
                $"Auto-disguised! Aim at any prop and press [{disguiseKeyLabel}] to swap.",
                0,
                null,
                false);
            return true;
        }

        private static int ResolvePrefabPropFlags(GameObject prefab)
        {
            if (prefab == null)
            {
                return 0;
            }

            Fireplace fp = prefab.GetComponentInChildren<Fireplace>(true);
            if (fp != null && (fp.m_infiniteFuel || fp.m_startFuel > 0f))
            {
                return PropHuntState.PropFlagFireplaceBurning;
            }

            return 0;
        }

        private static string ResolvePrefabHoverText(GameObject prefab, string prefabName)
        {
            if (prefab == null)
            {
                return string.Empty;
            }

            Hoverable hoverable = prefab.GetComponentInChildren<Hoverable>(true);
            if (hoverable == null)
            {
                return string.Empty;
            }

            try
            {
                string raw = hoverable.GetHoverName();
                string sanitized = SanitizeHoverName(raw);
                if (!string.IsNullOrEmpty(sanitized))
                {
                    return sanitized;
                }
            }
            catch
            {
                // Uninstantiated prefab Hoverable may reference m_nview; fall back to Piece.m_name below.
            }

            Piece piece = prefab.GetComponent<Piece>();
            if (piece != null && !string.IsNullOrEmpty(piece.m_name))
            {
                string sanitizedPiece = SanitizeHoverName(piece.m_name);
                if (!string.IsNullOrEmpty(sanitizedPiece))
                {
                    return sanitizedPiece;
                }
            }

            return FormatFallbackPrefabName(prefabName);
        }

        private static int RaycastSortedHits(Player local)
        {
            if (local == null || GameCamera.instance == null)
            {
                return 0;
            }

            Transform camTransform = GameCamera.instance.transform;
            int mask = (PropHuntState.IsOpenWorldMatch ||
                        ValheimPropHunt.Arena.GroundedArenaLocator.IsOpenWorldArenaName(PropHuntState.ActiveArenaName))
                ? OpenWorldSampleLayerMask
                : SampleLayerMask;
            int hitCount = Physics.RaycastNonAlloc(
                camTransform.position,
                camTransform.forward,
                HitBuffer,
                MaxSampleDistance,
                mask,
                QueryTriggerInteraction.Ignore);

            if (hitCount <= 1)
            {
                return hitCount;
            }

            // Insertion sort nearest first within hitCount (zero allocation)
            for (int i = 1; i < hitCount; i++)
            {
                RaycastHit key = HitBuffer[i];
                float keyDist = key.distance;
                int j = i - 1;
                while (j >= 0 && HitBuffer[j].distance > keyDist)
                {
                    HitBuffer[j + 1] = HitBuffer[j];
                    j--;
                }
                HitBuffer[j + 1] = key;
            }

            return hitCount;
        }

        private static bool TryRaycastNearestZNetView(Player local, out ZNetView targetNview, out Collider targetCollider)
        {
            targetNview = null;
            targetCollider = null;

            int hitCount = RaycastSortedHits(local);
            if (hitCount <= 0)
            {
                return false;
            }

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = HitBuffer[i].collider;
                if (col == null || col.transform.IsChildOf(local.transform))
                {
                    continue;
                }

                int colliderId = col.GetInstanceID();
                if (colliderId != 0 &&
                    colliderId == _cachedColliderId &&
                    _cachedNview != null &&
                    _cachedNview.IsValid() &&
                    _cachedNview.GetZDO() != null)
                {
                    targetNview = _cachedNview;
                    targetCollider = col;
                    return true;
                }

                ZNetView nview = col.GetComponentInParent<ZNetView>();
                if (nview != null && nview.IsValid() && nview.GetZDO() != null)
                {
                    targetNview = nview;
                    targetCollider = col;
                    return true;
                }
            }

            return false;
        }

        public static void ResetCooldown()
        {
            _lastDisguiseTime = float.NegativeInfinity;
            PropHuntState.LocalDisguiseSwapsUsed = 0;
            _cachedColliderId = 0;
            _cachedWhitelistGen = -1;
            _cachedOpenWorld = false;
            _cachedValid = false;
            _cachedEntry = default;
            _cachedDisplayName = string.Empty;
            _cachedNview = null;
            _cachedCustomProxy = null;
            ClearReticlePropHighlight();
        }

        private static void ApplyDisguiseHealth(Player player, float newMaxHp)
        {
            float clampedMax = Mathf.Max(1f, newMaxHp);
            float prevMax = player.GetMaxHealth();
            float prevHp = player.GetHealth();

            player.SetMaxHealth(clampedMax);

            if (PropHuntState.CurrentPhase == PropHuntPhase.PreHide)
            {
                player.SetHealth(clampedMax);
            }
            else
            {
                float ratio = prevMax > 0f ? Mathf.Clamp01(prevHp / prevMax) : 1f;
                float scaledHp = Mathf.Clamp(clampedMax * ratio, 1f, clampedMax);
                player.SetHealth(scaledHp);
            }
        }

        private static Hoverable GetHoverable(ZNetView nview, Collider hitCollider)
        {
            Hoverable hoverable = null;
            if (hitCollider != null)
            {
                hoverable = hitCollider.GetComponentInParent<Hoverable>();
            }

            if (hoverable == null && nview != null)
            {
                hoverable = nview.GetComponentInChildren<Hoverable>();
            }

            return hoverable;
        }

        private static string ResolveDisplayName(ZNetView nview, Collider hitCollider, string fallbackPrefabName)
        {
            Hoverable hoverable = GetHoverable(nview, hitCollider);
            string raw = hoverable != null ? hoverable.GetHoverName() : null;
            string sanitized = SanitizeHoverName(raw);

            if (!string.IsNullOrEmpty(sanitized))
            {
                return sanitized;
            }

            return FormatFallbackPrefabName(fallbackPrefabName);
        }

        internal static string SanitizeHoverName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string localized = Localization.instance != null ? Localization.instance.Localize(raw) : raw;
            if (string.IsNullOrWhiteSpace(localized))
            {
                return string.Empty;
            }

            string noBrackets = KeyPromptBracketRegex.Replace(localized, string.Empty);
            string noTags = RichTextTagRegex.Replace(noBrackets, string.Empty);

            string[] lines = noTags.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = MultiSpaceRegex.Replace(lines[i], " ").Trim();
                if (!string.IsNullOrEmpty(line))
                {
                    return line;
                }
            }

            return string.Empty;
        }

        private static string FormatFallbackPrefabName(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                return "Prop";
            }

            string cleaned = prefabName;
            if (cleaned.StartsWith("piece_", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring("piece_".Length);
            }

            cleaned = cleaned.Replace('_', ' ').Trim();
            return string.IsNullOrEmpty(cleaned) ? prefabName : cleaned;
        }
    }
}
