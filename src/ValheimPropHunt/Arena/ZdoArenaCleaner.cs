using System.Collections.Generic;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Arena
{
    /// <summary>
    /// Cleans up non-persistent sky arena ZDOs using the UpgradeWorld ownership-claiming
    /// ZDOMan teardown pattern so no orphaned pieces survive match end or ownership transfer.
    /// </summary>
    public static class ZdoArenaCleaner
    {
        private static readonly int PlayerPrefabHash = "Player".GetStableHashCode();

        public static int DestroyTrackedZdos(IReadOnlyList<ZDOID> zdoIds)
        {
            if (zdoIds == null || zdoIds.Count == 0 || ZDOMan.instance == null || ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return 0;
            }

            long myUid = ZDOMan.GetSessionID();
            int count = 0;

            for (int i = 0; i < zdoIds.Count; i++)
            {
                ZDOID id = zdoIds[i];
                if (id.IsNone())
                {
                    continue;
                }

                ZDO zdo = ZDOMan.instance.GetZDO(id);
                if (zdo == null || !zdo.IsValid())
                {
                    continue;
                }

                DestroySingleZdoCleanly(zdo, myUid);
                count++;
            }

            return count;
        }

        public static int CleanupArena(int arenaInstanceId, Vector3 center, float radius)
        {
            if (ZDOMan.instance == null || ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return 0;
            }

            HashSet<ZDOID> protectedPlayerZdos = CollectProtectedPlayerZdos();
            var toDestroy = new List<ZDO>();
            var transientPrefabCache = new Dictionary<int, bool>();
            float radiusSq = radius * radius;

            foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values)
            {
                if (zdo == null || !zdo.IsValid())
                {
                    continue;
                }

                bool isProtectedPlayer = protectedPlayerZdos.Contains(zdo.m_uid);
                bool hasRoleTag = zdo.GetInt(PropHuntState.HashRole, 0) != 0;
                int prefabHash = zdo.GetPrefab();
                bool isPlayerPrefab = prefabHash == PlayerPrefabHash;
                int zdoArenaTag = zdo.GetInt(PropHuntState.HashArenaTag, 0);
                int zdoDecoyTag = zdo.GetInt(PropHuntState.HashDecoyTag, 0);
                Vector3 pos = zdo.GetPosition();

                float dx = pos.x - center.x;
                float dz = pos.z - center.z;
                bool withinCleanupRadius = (dx * dx + dz * dz) <= radiusSq;

                bool isTransientSkyDebris = pos.y >= PropHuntState.SkyArenaMinAltitudeY &&
                                            zdo.Persistent &&
                                            withinCleanupRadius &&
                                            IsTransientSkyDebrisPrefab(prefabHash, transientPrefabCache);

                if (GroundedArenaLocator.ShouldDestroyZdoInArenaCleanup(
                        isProtectedPlayer,
                        hasRoleTag,
                        isPlayerPrefab,
                        zdoArenaTag,
                        zdoDecoyTag,
                        arenaInstanceId,
                        zdo.Persistent,
                        pos.y,
                        PropHuntState.SkyArenaMinAltitudeY,
                        withinCleanupRadius,
                        isTransientSkyDebris))
                {
                    toDestroy.Add(zdo);
                }
            }

            return DestroyZdosWithOwnershipClaim(toDestroy);
        }

        public static int CleanupOrphanedSkyZdos()
        {
            if (ZDOMan.instance == null || ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return 0;
            }

            HashSet<ZDOID> protectedPlayerZdos = CollectProtectedPlayerZdos();
            var toDestroy = new List<ZDO>();

            foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values)
            {
                if (zdo == null || !zdo.IsValid())
                {
                    continue;
                }

                bool isProtectedPlayer = protectedPlayerZdos.Contains(zdo.m_uid);
                bool hasRoleTag = zdo.GetInt(PropHuntState.HashRole, 0) != 0;
                bool isPlayerPrefab = zdo.GetPrefab() == PlayerPrefabHash;
                int zdoArenaTag = zdo.GetInt(PropHuntState.HashArenaTag, 0);
                int zdoDecoyTag = zdo.GetInt(PropHuntState.HashDecoyTag, 0);

                if (GroundedArenaLocator.ShouldDestroyOrphanedArenaZdo(
                        isProtectedPlayer,
                        hasRoleTag,
                        isPlayerPrefab,
                        zdo.Persistent,
                        zdoArenaTag,
                        zdoDecoyTag))
                {
                    toDestroy.Add(zdo);
                }
            }

            int destroyed = DestroyZdosWithOwnershipClaim(toDestroy);
            if (destroyed > 0)
            {
                Jotunn.Logger.LogInfo($"[ZdoArenaCleaner] Swept {destroyed} orphaned arena ZDO(s).");
            }

            return destroyed;
        }

        public static void DestroyZdo(ZDO zdo)
        {
            if (zdo == null || !zdo.IsValid() || ZDOMan.instance == null)
            {
                return;
            }

            DestroyZdosWithOwnershipClaim(new List<ZDO> { zdo });
        }

        private static bool IsTransientSkyDebrisPrefab(int prefabHash, Dictionary<int, bool> cache)
        {
            if (prefabHash == 0 || prefabHash == PlayerPrefabHash || ZNetScene.instance == null)
            {
                return false;
            }

            if (cache.TryGetValue(prefabHash, out bool cached))
            {
                return cached;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            bool isTransient = false;
            if (prefab != null && prefab.GetComponentInChildren<Player>(true) == null)
            {
                isTransient =
                    prefab.GetComponentInChildren<ItemDrop>(true) != null ||
                    prefab.GetComponentInChildren<Projectile>(true) != null;
            }

            cache[prefabHash] = isTransient;
            return isTransient;
        }

        private static int DestroyZdosWithOwnershipClaim(List<ZDO> zdos)
        {
            if (zdos == null || zdos.Count == 0 || ZDOMan.instance == null)
            {
                return 0;
            }

            long myUid = ZDOMan.GetSessionID();
            int count = 0;

            for (int i = 0; i < zdos.Count; i++)
            {
                ZDO zdo = zdos[i];
                if (zdo == null || !zdo.IsValid())
                {
                    continue;
                }

                DestroySingleZdoCleanly(zdo, myUid);
                count++;
            }

            return count;
        }

        private static void DestroySingleZdoCleanly(ZDO zdo, long myUid)
        {
            if (zdo == null || !zdo.IsValid() || ZDOMan.instance == null)
            {
                return;
            }

            if (!zdo.IsOwner())
            {
                zdo.SetOwner(myUid);
            }

            zdo.Set(PropHuntState.HashArenaTag, 0);
            zdo.Set(PropHuntState.HashDecoyTag, 0);
            zdo.Set(PropHuntState.HashDecoyOwner, 0L);

            if (ZNetScene.instance != null &&
                ZNetScene.instance.m_instances != null &&
                ZNetScene.instance.m_instances.TryGetValue(zdo, out ZNetView nv))
            {
                ZNetScene.instance.m_instances.Remove(zdo);
                if (nv != null)
                {
                    UnityEngine.Object.Destroy(nv.gameObject);
                }
            }

            ZDOMan.instance.DestroyZDO(zdo);
        }

        private static HashSet<ZDOID> CollectProtectedPlayerZdos()
        {
            var protectedIds = new HashSet<ZDOID>();

            List<Player> players = Player.GetAllPlayers();
            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    Player p = players[i];
                    if (p != null)
                    {
                        ZDOID id = p.GetZDOID();
                        if (!id.IsNone())
                        {
                            protectedIds.Add(id);
                        }
                    }
                }
            }

            if (ZNet.instance != null)
            {
                List<ZNetPeer> peers = ZNet.instance.GetPeers();
                if (peers != null)
                {
                    for (int i = 0; i < peers.Count; i++)
                    {
                        ZNetPeer peer = peers[i];
                        if (peer != null && !peer.m_characterID.IsNone())
                        {
                            protectedIds.Add(peer.m_characterID);
                        }
                    }
                }
            }

            return protectedIds;
        }
    }
}
