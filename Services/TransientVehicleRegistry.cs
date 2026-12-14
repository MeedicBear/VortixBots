using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SDG.Unturned;
using Logger = VortixStudios.VortixBots.Helpers.PluginLogger;

namespace VortixStudios.VortixBots.Services
{
    public sealed class TransientVehicleRecord
    {
        public uint InstanceId { get; set; }
        public ushort AssetId { get; set; }
        public string MapName { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public DateTime RegisteredUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Tracks temporary bot-spawned vehicles so shutdowns clean them up instead of cluttering
    /// Vehicles.dat, and removes leftover orphan vehicles after ungraceful server restarts.
    /// </summary>
    public sealed class TransientVehicleRegistry
    {
        private readonly string m_FilePath;
        private readonly object m_MemLock = new object();
        private readonly SemaphoreSlim m_IoGate = new SemaphoreSlim(1, 1);
        private long m_StateRevision;
        private volatile bool m_ShuttingDown;

        private readonly HashSet<uint> m_ActiveIds = new HashSet<uint>();
        private readonly List<TransientVehicleRecord> m_PersistedRecords = new List<TransientVehicleRecord>(16);

        public TransientVehicleRegistry(string pluginDirectory)
        {
            if (!Directory.Exists(pluginDirectory))
            {
                Directory.CreateDirectory(pluginDirectory);
            }
            m_FilePath = Path.Combine(pluginDirectory, "TransientVehicles.json");
        }

        public bool IsActiveTransient(uint instanceId)
        {
            if (instanceId == 0) return false;
            lock (m_MemLock)
            {
                return m_ActiveIds.Contains(instanceId);
            }
        }

        public void Register(InteractableVehicle vehicle, string tag, bool persistAsync = true)
        {
            if (vehicle == null || vehicle.instanceID == 0 || vehicle.id == 0) return;

            string mapName = Level.isLoaded ? (Level.info?.name ?? string.Empty) : string.Empty;
            List<TransientVehicleRecord> snapshot = null;
            long rev = 0;

            lock (m_MemLock)
            {
                m_ActiveIds.Add(vehicle.instanceID);
                for (int i = m_PersistedRecords.Count - 1; i >= 0; i--)
                {
                    if (m_PersistedRecords[i].InstanceId == vehicle.instanceID)
                    {
                        m_PersistedRecords.RemoveAt(i);
                    }
                }

                m_PersistedRecords.Add(new TransientVehicleRecord
                {
                    InstanceId = vehicle.instanceID,
                    AssetId = vehicle.id,
                    MapName = mapName,
                    Tag = tag ?? string.Empty,
                    RegisteredUtc = DateTime.UtcNow
                });

                rev = ++m_StateRevision;
                if (persistAsync && !m_ShuttingDown)
                {
                    snapshot = new List<TransientVehicleRecord>(m_PersistedRecords);
                }
            }

            if (snapshot != null)
            {
                _ = SaveRecordsAsync(snapshot, rev);
            }
        }

        public void Unregister(uint instanceId, bool persistAsync = true)
        {
            if (instanceId == 0) return;

            bool removed;
            List<TransientVehicleRecord> snapshot = null;
            long rev = 0;

            lock (m_MemLock)
            {
                removed = m_ActiveIds.Remove(instanceId);
                for (int i = m_PersistedRecords.Count - 1; i >= 0; i--)
                {
                    if (m_PersistedRecords[i].InstanceId == instanceId)
                    {
                        m_PersistedRecords.RemoveAt(i);
                        removed = true;
                    }
                }

                if (removed)
                {
                    rev = ++m_StateRevision;
                    if (persistAsync && !m_ShuttingDown)
                    {
                        snapshot = new List<TransientVehicleRecord>(m_PersistedRecords);
                    }
                }
            }

            if (snapshot != null)
            {
                _ = SaveRecordsAsync(snapshot, rev);
            }
        }

        public IEnumerator CleanupOrphansOnLoadCoroutine(string mapName)
        {
            Task<List<TransientVehicleRecord>> loadTask = LoadRecordsFromDiskAsync();
            while (!loadTask.IsCompleted)
            {
                yield return null;
            }

            List<TransientVehicleRecord> loaded = loadTask.Result;
            if (loaded == null || loaded.Count == 0) yield break;

            var candidates = new List<TransientVehicleRecord>(loaded.Count);
            var retainedOtherMaps = new List<TransientVehicleRecord>(loaded.Count);
            List<TransientVehicleRecord> saveSnapshot = null;
            long rev = 0;

            lock (m_MemLock)
            {
                for (int i = 0; i < loaded.Count; i++)
                {
                    TransientVehicleRecord rec = loaded[i];
                    if (rec == null || rec.InstanceId == 0 || rec.AssetId == 0) continue;

                    bool sameMap = string.IsNullOrWhiteSpace(rec.MapName) ||
                                   string.IsNullOrWhiteSpace(mapName) ||
                                   string.Equals(rec.MapName, mapName, StringComparison.OrdinalIgnoreCase);

                    if (sameMap && !m_ActiveIds.Contains(rec.InstanceId))
                    {
                        candidates.Add(rec);
                    }
                    else if (!sameMap || m_ActiveIds.Contains(rec.InstanceId))
                    {
                        retainedOtherMaps.Add(rec);
                    }
                }

                m_PersistedRecords.Clear();
                for (int i = 0; i < retainedOtherMaps.Count; i++)
                {
                    m_PersistedRecords.Add(retainedOtherMaps[i]);
                }

                rev = ++m_StateRevision;
                if (!m_ShuttingDown)
                {
                    saveSnapshot = new List<TransientVehicleRecord>(m_PersistedRecords);
                }
            }

            int destroyed = 0;
            if (candidates.Count > 0 && VehicleManager.vehicles != null)
            {
                var vehicles = VehicleManager.vehicles;
                for (int vIdx = vehicles.Count - 1; vIdx >= 0; vIdx--)
                {
                    InteractableVehicle veh = vehicles[vIdx];
                    if (veh == null || IsActiveTransient(veh.instanceID)) continue;
                    if (HasAnyPassenger(veh)) continue;

                    if (MatchesAnyOrphan(veh.instanceID, veh.id, candidates))
                    {
                        try
                        {
                            VehicleManager.askVehicleDestroy(veh);
                            destroyed++;
                        }
                        catch
                        {
                        }
                    }
                }
            }

            if (saveSnapshot != null)
            {
                _ = SaveRecordsAsync(saveSnapshot, rev);
            }

            if (destroyed > 0)
            {
                Logger.Log($"[VortixBots] Cleaned up {destroyed} orphaned bot vehicle(s) left over from a previous session.");
            }
        }

        public void ClearActiveRuntimeVehicles(bool destroyVehicles)
        {
            DestroyActiveInternal(destroyVehicles, isShutdown: false);
        }

        public void DestroyAllActiveOnShutdown(bool destroyVehicles)
        {
            DestroyActiveInternal(destroyVehicles, isShutdown: true);
        }

        private void DestroyActiveInternal(bool destroyVehicles, bool isShutdown)
        {
            List<uint> activeSnapshot;
            List<TransientVehicleRecord> saveSnapshot = null;
            long rev;

            lock (m_MemLock)
            {
                if (isShutdown)
                {
                    m_ShuttingDown = true;
                }

                rev = ++m_StateRevision;
                activeSnapshot = new List<uint>(m_ActiveIds);
                m_ActiveIds.Clear();
                m_PersistedRecords.Clear();

                if (!isShutdown && !m_ShuttingDown)
                {
                    saveSnapshot = new List<TransientVehicleRecord>(0);
                }
            }

            if (destroyVehicles && activeSnapshot.Count > 0 && VehicleManager.vehicles != null)
            {
                var activeSet = new HashSet<uint>(activeSnapshot);
                var vehicles = VehicleManager.vehicles;
                for (int i = vehicles.Count - 1; i >= 0; i--)
                {
                    InteractableVehicle veh = vehicles[i];
                    if (veh == null || !activeSet.Contains(veh.instanceID)) continue;
                    if (HasHumanOccupant(veh)) continue;

                    try
                    {
                        VehicleManager.askVehicleDestroy(veh);
                    }
                    catch
                    {
                    }
                }
            }

            if (!isShutdown)
            {
                if (saveSnapshot != null)
                {
                    _ = SaveRecordsAsync(saveSnapshot, rev);
                }
                return;
            }

            bool entered = false;
            try
            {
                entered = m_IoGate.Wait(2000);
                if (File.Exists(m_FilePath))
                {
                    File.WriteAllText(m_FilePath, "[]");
                }
            }
            catch
            {
            }
            finally
            {
                if (entered)
                {
                    m_IoGate.Release();
                }
            }
        }

        public static bool HasHumanOccupant(InteractableVehicle vehicle)
        {
            if (vehicle == null || vehicle.passengers == null) return false;
            var manager = VortixBotsPlugin.Instance?.BotManager;
            for (int i = 0; i < vehicle.passengers.Length; i++)
            {
                var p = vehicle.passengers[i];
                if (p == null || p.player == null || p.player.player == null || p.player.playerID is null) continue;
                ulong sid = p.player.playerID.steamID.m_SteamID;
                if (manager == null || !manager.IsBot(sid))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasAnyPassenger(InteractableVehicle vehicle)
        {
            if (vehicle == null || vehicle.passengers == null) return false;
            for (int i = 0; i < vehicle.passengers.Length; i++)
            {
                if (vehicle.passengers[i]?.player != null) return true;
            }
            return false;
        }

        private static bool MatchesAnyOrphan(uint instanceId, ushort assetId, IReadOnlyList<TransientVehicleRecord> orphans)
        {
            for (int i = 0; i < orphans.Count; i++)
            {
                TransientVehicleRecord r = orphans[i];
                if (r != null && r.InstanceId == instanceId && r.AssetId == assetId)
                {
                    return true;
                }
            }
            return false;
        }

        private async Task<List<TransientVehicleRecord>> LoadRecordsFromDiskAsync()
        {
            await m_IoGate.WaitAsync().ConfigureAwait(false);
            try
            {
                return await Task.Run(() =>
                {
                    if (!File.Exists(m_FilePath)) return new List<TransientVehicleRecord>(0);
                    string json = File.ReadAllText(m_FilePath);
                    if (string.IsNullOrWhiteSpace(json)) return new List<TransientVehicleRecord>(0);
                    return JsonConvert.DeserializeObject<List<TransientVehicleRecord>>(json) ?? new List<TransientVehicleRecord>(0);
                }).ConfigureAwait(false);
            }
            catch
            {
                return new List<TransientVehicleRecord>(0);
            }
            finally
            {
                m_IoGate.Release();
            }
        }

        private async Task SaveRecordsAsync(List<TransientVehicleRecord> snapshot, long revision)
        {
            await m_IoGate.WaitAsync().ConfigureAwait(false);
            try
            {
                lock (m_MemLock)
                {
                    if (m_ShuttingDown || revision != m_StateRevision)
                    {
                        return;
                    }
                }

                await Task.Run(() =>
                {
                    string json = JsonConvert.SerializeObject(snapshot, Formatting.Indented);
                    string tmp = m_FilePath + ".tmp";
                    File.WriteAllText(tmp, json);
                    if (File.Exists(m_FilePath))
                    {
                        File.Delete(m_FilePath);
                    }
                    File.Move(tmp, m_FilePath);
                }).ConfigureAwait(false);
            }
            catch
            {
            }
            finally
            {
                m_IoGate.Release();
            }
        }
    }
}
