using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Disguise
{
    public static class PropSampler
    {
        // Include: layer 10 (piece), layer 15 (Default_small), layer 20 (static_solid)
        // Exclude: layer 9 (character), 11 (terrain), 21 (piece_nonsolid), 26 (character_trigger)
        private const int SampleLayerMask = (1 << 10) | (1 << 15) | (1 << 20);
        private const float MaxSampleDistance = 8.0f;

        private static readonly RaycastHit[] HitBuffer = new RaycastHit[24];
        private static readonly Regex KeyPromptBracketRegex = new Regex(@"\[[^\]]*\]", RegexOptions.Compiled);
        private static readonly Regex RichTextTagRegex = new Regex(@"</?(?:color|b|i|size|material)[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MultiSpaceRegex = new Regex(@"\s{2,}", RegexOptions.Compiled);

        private static float _lastDisguiseTime = float.NegativeInfinity;

        private static int _cachedColliderId;
        private static int _cachedWhitelistGen = -1;
        private static bool _cachedValid;
        private static PropWhitelistEntry _cachedEntry;
        private static string _cachedDisplayName = string.Empty;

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

            Player local = Player.m_localPlayer;
            if (local == null || !PropHuntState.IsRoundActive || !PropHuntState.IsLocalHider)
            {
                return;
            }

            if (!PropHuntState.IsAlive(local) || local.IsDead() || !local.TakeInput())
            {
                return;
            }

            KeyCode disguiseKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
            if (Input.GetKeyDown(disguiseKey))
            {
                TrySampleAndDisguiseLocalPlayer();
            }
        }

        public static bool TryGetLookedAtWhitelistedProp(
            Player local,
            out PropWhitelistEntry entry,
            out string displayName)
        {
            entry = default;
            displayName = string.Empty;

            if (!TryRaycastNearestZNetView(local, out ZNetView targetNview, out Collider targetCollider))
            {
                return false;
            }

            int colliderId = targetCollider != null ? targetCollider.GetInstanceID() : 0;
            int whitelistGen = PropWhitelist.Generation;

            if (colliderId != 0 && colliderId == _cachedColliderId && whitelistGen == _cachedWhitelistGen)
            {
                if (!_cachedValid)
                {
                    return false;
                }

                entry = _cachedEntry;
                displayName = _cachedDisplayName;
                return true;
            }

            _cachedColliderId = colliderId;
            _cachedWhitelistGen = whitelistGen;

            int prefabHash = targetNview.GetZDO().GetPrefab();
            if (!PropWhitelist.TryGetEntry(prefabHash, out entry))
            {
                _cachedValid = false;
                _cachedEntry = default;
                _cachedDisplayName = string.Empty;
                return false;
            }

            displayName = ResolveDisplayName(targetNview, targetCollider, entry.PrefabName);
            _cachedValid = true;
            _cachedEntry = entry;
            _cachedDisplayName = displayName;
            return true;
        }

        public static bool TrySampleAndDisguiseLocalPlayer()
        {
            Player local = Player.m_localPlayer;
            if (local == null || local.m_nview == null || !local.m_nview.IsValid())
            {
                return false;
            }

            if (!PropHuntState.IsRoundActive || !PropHuntState.IsLocalHider || !PropHuntState.IsAlive(local) || local.IsDead())
            {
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

            if (!TryRaycastNearestZNetView(local, out ZNetView targetNview, out Collider targetCollider))
            {
                return false;
            }

            int prefabHash = targetNview.GetZDO().GetPrefab();
            if (!PropWhitelist.TryGetEntry(prefabHash, out PropWhitelistEntry entry))
            {
                local.Message(MessageHud.MessageType.TopLeft, "Cannot disguise as that object.", 0, null, false);
                return false;
            }

            int propFlags = 0;
            Fireplace fp = targetNview.GetComponentInChildren<Fireplace>(true);
            if (fp == null || fp.IsBurning() || fp.m_infiniteFuel)
            {
                propFlags |= PropHuntState.PropFlagFireplaceBurning;
            }

            GameObject previewHolder = PropCloneFactory.CreateVisualPropClone(prefabHash, local.transform, propFlags);
            if (previewHolder == null)
            {
                return false;
            }

            bool canFit = PropColliderController.CanFitPropBounds(local, previewHolder, entry.ColliderHeightHint, out Vector3 safePos);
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
            string spoofText = hoverable != null ? SanitizeHoverName(hoverable.GetHoverName()) : string.Empty;
            string toastName = !string.IsNullOrEmpty(spoofText) ? spoofText : FormatFallbackPrefabName(entry.PrefabName);
            float newMaxHp = PropWhitelist.GetMaxHp(entry.Tier);

            ApplyDisguiseHealth(local, newMaxHp);

            PropHuntState.SetHoverText(local, spoofText);
            PropHuntState.SetScaleHint(local, entry.ColliderHeightHint);

            float propYaw = Mathf.Repeat(targetNview.transform.eulerAngles.y, 360f);
            PropHuntState.SetLockedYaw(local, propYaw);
            local.transform.rotation = Quaternion.Euler(0f, propYaw, 0f);

            PropHuntState.SetPropFlags(local, propFlags);
            PropHuntState.SetDisguiseHash(local, prefabHash);

            DisguiseVisualController.ApplyPreparedDisguise(local, prefabHash, propFlags, previewHolder);
            _lastDisguiseTime = Time.unscaledTime;

            local.Message(MessageHud.MessageType.TopLeft, $"Disguised as {toastName}", 0, null, false);
            return true;
        }

        public static bool TryApplyFallbackDisguise(Player local, string preferredPrefab = "piece_chest_barrel")
        {
            if (local == null || local.m_nview == null || !local.m_nview.IsValid() ||
                PropHuntState.IsDisguised(local) || !PropHuntState.IsAlive(local) || local.IsDead() ||
                ZNetScene.instance == null)
            {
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

            int propFlags = PropHuntState.PropFlagFireplaceBurning;
            GameObject holder = PropCloneFactory.CreateVisualPropClone(prefabHash, local.transform, propFlags);
            if (holder == null)
            {
                return false;
            }

            bool canFit = PropColliderController.CanFitPropBounds(local, holder, entry.ColliderHeightHint, out Vector3 safePos);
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
            local.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            PropHuntState.SetPropFlags(local, propFlags);
            PropHuntState.SetDisguiseHash(local, prefabHash);

            DisguiseVisualController.ApplyPreparedDisguise(local, prefabHash, propFlags, holder);
            _lastDisguiseTime = Time.unscaledTime;

            local.Message(
                MessageHud.MessageType.TopLeft,
                "Auto-disguised! Aim at any prop and press [G] to swap.",
                0,
                null,
                false);
            return true;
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

        private static bool TryRaycastNearestZNetView(Player local, out ZNetView targetNview, out Collider targetCollider)
        {
            targetNview = null;
            targetCollider = null;

            if (local == null || GameCamera.instance == null)
            {
                return false;
            }

            Transform camTransform = GameCamera.instance.transform;
            int hitCount = Physics.RaycastNonAlloc(
                camTransform.position,
                camTransform.forward,
                HitBuffer,
                MaxSampleDistance,
                SampleLayerMask,
                QueryTriggerInteraction.Ignore);

            if (hitCount <= 0)
            {
                return false;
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

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = HitBuffer[i].collider;
                if (col == null || col.transform.IsChildOf(local.transform))
                {
                    continue;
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
            _cachedColliderId = 0;
            _cachedWhitelistGen = -1;
            _cachedValid = false;
            _cachedEntry = default;
            _cachedDisplayName = string.Empty;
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
