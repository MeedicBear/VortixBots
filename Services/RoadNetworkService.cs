using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SDG.Framework.Water;
using SDG.Unturned;
using UnityEngine;
using VortixStudios.VortixBots.Models;
using Logger = VortixStudios.VortixBots.Helpers.PluginLogger;

namespace VortixStudios.VortixBots.Services
{
    public sealed class RoadGraphNode
    {
        public int Index { get; set; }
        public int RoadIndex { get; set; }
        public Vector3 Position { get; set; }
        public Vector3 Forward { get; set; }
        public List<int> Neighbors { get; } = new List<int>(4);
    }

    public sealed class MapLocationEntry
    {
        public string Name { get; set; }
        public Vector3 Position { get; set; }
        public int NearestRoadNodeIndex { get; set; } = -1;
    }

    /// <summary>
    /// Indexes Unturned's LevelRoads and LocationDevkitNodeSystem, caches road graphs per map,
    /// provides non-alloc ground/water sampling, and computes A* road routes for bots and vehicles.
    /// </summary>
    public sealed class RoadNetworkService
    {
        private sealed class PersistedRoadNodeDto
        {
            public int Index { get; set; }
            public int RoadIndex { get; set; }
            public float X { get; set; }
            public float Y { get; set; }
            public float Z { get; set; }
            public float FwdX { get; set; }
            public float FwdY { get; set; }
            public float FwdZ { get; set; }
            public int[] Neighbors { get; set; }
        }

        private sealed class PersistedRoadGraphModel
        {
            public int FormatVersion { get; set; } = 1;
            public string MapName { get; set; } = string.Empty;
            public string ConfigSignature { get; set; } = string.Empty;
            public int LiveRoadCount { get; set; }
            public int LiveLocationCount { get; set; }
            public List<PersistedRoadNodeDto> Nodes { get; set; } = new List<PersistedRoadNodeDto>();
            public List<MapLocationDto> Locations { get; set; } = new List<MapLocationDto>();
        }

        private sealed class MapLocationDto
        {
            public string Name { get; set; }
            public float X { get; set; }
            public float Y { get; set; }
            public float Z { get; set; }
            public int NearestRoadNodeIndex { get; set; }
        }

        private struct HeapEntry
        {
            public int Node;
            public float F;
        }

        private sealed class MinHeap
        {
            private readonly List<HeapEntry> m_Items = new List<HeapEntry>(128);

            public int Count => m_Items.Count;

            public void Push(int node, float fScore)
            {
                m_Items.Add(new HeapEntry { Node = node, F = fScore });
                int idx = m_Items.Count - 1;
                while (idx > 0)
                {
                    int parent = (idx - 1) >> 1;
                    if (m_Items[idx].F >= m_Items[parent].F) break;
                    HeapEntry tmp = m_Items[idx];
                    m_Items[idx] = m_Items[parent];
                    m_Items[parent] = tmp;
                    idx = parent;
                }
            }

            public int Pop()
            {
                int top = m_Items[0].Node;
                int lastIdx = m_Items.Count - 1;
                m_Items[0] = m_Items[lastIdx];
                m_Items.RemoveAt(lastIdx);

                int idx = 0;
                int count = m_Items.Count;
                while (true)
                {
                    int left = (idx << 1) + 1;
                    if (left >= count) break;
                    int right = left + 1;
                    int smallest = (right < count && m_Items[right].F < m_Items[left].F) ? right : left;
                    if (m_Items[idx].F <= m_Items[smallest].F) break;
                    HeapEntry tmp = m_Items[idx];
                    m_Items[idx] = m_Items[smallest];
                    m_Items[smallest] = tmp;
                    idx = smallest;
                }
                return top;
            }
        }

        private static readonly RaycastHit[] s_GroundHitBuffer = new RaycastHit[32];
        private static readonly float[] s_DryOffsets = { 35f, -35f, 75f, -75f, 125f, -125f, 190f, -190f };
        private readonly string m_CacheDirectory;
        private readonly SemaphoreSlim m_IoGate = new SemaphoreSlim(1, 1);

        private readonly List<RoadGraphNode> m_Nodes = new List<RoadGraphNode>(1024);
        private readonly List<MapLocationEntry> m_Locations = new List<MapLocationEntry>(48);
        private string m_LoadedMapName;

        public IReadOnlyList<RoadGraphNode> Nodes => m_Nodes;
        public IReadOnlyList<MapLocationEntry> Locations => m_Locations;
        public bool IsReady { get; private set; }

        public RoadNetworkService(string pluginDirectory)
        {
            m_CacheDirectory = Path.Combine(pluginDirectory, "RoadGraphCache");
        }

        public IEnumerator InitializeForLoadedLevelCoroutine(PluginSettings settings)
        {
            while (!Level.isLoaded)
            {
                yield return new WaitForSeconds(1f);
            }

            yield return null;

            string mapName = SafeGetMapName();
            string sig = BuildConfigSignature(settings);

            Task<PersistedRoadGraphModel> loadTask = LoadSnapshotFromDiskAsync(mapName);
            while (!loadTask.IsCompleted)
            {
                yield return null;
            }

            PersistedRoadGraphModel cached = loadTask.Result;
            MeasureLiveSources(out int liveRoads, out int liveLocations);

            if (cached != null &&
                cached.Nodes.Count > 0 &&
                string.Equals(cached.ConfigSignature, sig, StringComparison.Ordinal) &&
                cached.LiveRoadCount == liveRoads &&
                cached.LiveLocationCount == liveLocations)
            {
                RestoreFromModel(cached, mapName);
                yield break;
            }

            BuildFreshGraph(settings, mapName, liveRoads, liveLocations, saveAsync: true);
        }

        public void EnsureBuilt(PluginSettings settings, bool forceRescan = false)
        {
            if (IsReady && !forceRescan && string.Equals(m_LoadedMapName, SafeGetMapName(), StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            MeasureLiveSources(out int liveRoads, out int liveLocations);
            BuildFreshGraph(settings, SafeGetMapName(), liveRoads, liveLocations, saveAsync: true);
        }

        public bool TryFindLocation(string query, out MapLocationEntry match)
        {
            match = null;
            if (string.IsNullOrWhiteSpace(query) || m_Locations.Count == 0) return false;

            string trimmed = query.Trim();
            for (int i = 0; i < m_Locations.Count; i++)
            {
                if (m_Locations[i].Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    match = m_Locations[i];
                    return true;
                }
            }

            for (int i = 0; i < m_Locations.Count; i++)
            {
                if (m_Locations[i].Name.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    match = m_Locations[i];
                    return true;
                }
            }

            return false;
        }

        public List<Vector3> BuildRoute(Vector3 startPos, Vector3 endPos, bool sampleEndGround = true)
        {
            var result = new List<Vector3>(64);

            int startNode = FindNearestRoadNode(startPos, 280f);
            int goalNode = FindNearestRoadNode(endPos, 280f);

            if (startNode >= 0 && goalNode >= 0 && TryFindAStarRoadPath(startNode, goalNode, out List<int> pathIndices))
            {
                for (int i = 0; i < pathIndices.Count; i++)
                {
                    Vector3 p = m_Nodes[pathIndices[i]].Position;
                    if (result.Count == 0 || (result[result.Count - 1] - p).sqrMagnitude >= 36f)
                    {
                        result.Add(p);
                    }
                }
            }
            else
            {
                // Overland terrain-sampled fallback with shoreline dry-point bypass
                Vector3 delta = endPos - startPos;
                delta.y = 0f;
                float dist = delta.magnitude;
                Vector3 right = dist > 0.1f ? Vector3.Cross(Vector3.up, delta / dist).normalized : Vector3.right;
                int segments = Mathf.Clamp(Mathf.CeilToInt(dist / 24f), 2, 48);
                for (int s = 1; s < segments; s++)
                {
                    float t = (float)s / segments;
                    Vector3 basePt = Vector3.Lerp(startPos, endPos, t);
                    if (TryFindDryOverlandPoint(basePt, right, out Vector3 dryPt))
                    {
                        result.Add(dryPt);
                    }
                }
            }

            Vector3 finalPos = endPos;
            if (sampleEndGround)
            {
                finalPos.y = SampleRoadGroundY(finalPos, finalPos.y + 8f, 32f);
            }

            if (result.Count == 0 || (result[result.Count - 1] - finalPos).sqrMagnitude >= 9f)
            {
                result.Add(finalPos);
            }

            return result;
        }

        public int FindNearestRoadNode(Vector3 pos, float maxRadiusMeters)
        {
            if (m_Nodes.Count == 0) return -1;
            int bestIdx = -1;
            float bestSqr = maxRadiusMeters * maxRadiusMeters;

            for (int i = 0; i < m_Nodes.Count; i++)
            {
                Vector3 delta = m_Nodes[i].Position - pos;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        public static float SampleGroundY(Vector3 pos, Transform ignoreRoot = null)
        {
            return SampleRoadGroundY(pos, null, 240f, ignoreRoot);
        }

        public static float SampleRoadGroundY(Vector3 pos, float? castTopY = null, float maxDistance = 240f, Transform ignoreRoot = null)
        {
            float terrainY = LevelGround.getHeight(pos);
            float baseRefY = terrainY > -500f ? Mathf.Max(pos.y, terrainY) : pos.y;
            float topY = castTopY ?? (baseRefY + 40f);
            float dist = Mathf.Max(18f, maxDistance);

            int hits = Physics.RaycastNonAlloc(
                new Vector3(pos.x, topY, pos.z),
                Vector3.down,
                s_GroundHitBuffer,
                dist,
                RayMasks.BLOCK_VEHICLE,
                QueryTriggerInteraction.Ignore);

            float bestY = float.MinValue;
            for (int i = 0; i < hits; i++)
            {
                RaycastHit h = s_GroundHitBuffer[i];
                if (h.collider == null) continue;
                if (ignoreRoot != null && h.transform != null && h.transform.IsChildOf(ignoreRoot)) continue;
                if (h.normal.y >= 0.35f && h.point.y > bestY)
                {
                    bestY = h.point.y;
                }
            }

            if (bestY > float.MinValue)
            {
                return bestY;
            }

            return terrainY > -500f ? terrainY : pos.y;
        }

        public static bool IsPointSubmerged(Vector3 point)
        {
            try
            {
                Vector3 probe = point + Vector3.up * 0.45f;
                if (WaterUtility.isPointUnderwater(probe))
                {
                    return true;
                }

                float surfaceY = WaterUtility.getWaterSurfaceElevation(probe);
                return surfaceY > -900f && probe.y < surfaceY;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryFindDryOverlandPoint(Vector3 basePt, Vector3 right, out Vector3 resolved)
        {
            basePt.y = SampleRoadGroundY(basePt);
            if (!IsPointSubmerged(basePt))
            {
                resolved = basePt;
                return true;
            }

            for (int i = 0; i < s_DryOffsets.Length; i++)
            {
                Vector3 cand = basePt + right * s_DryOffsets[i];
                cand.y = SampleRoadGroundY(cand);
                if (!IsPointSubmerged(cand))
                {
                    resolved = cand;
                    return true;
                }
            }

            resolved = basePt;
            return false;
        }

        private void BuildFreshGraph(PluginSettings settings, string mapName, int liveRoads, int liveLocations, bool saveAsync)
        {
            m_Nodes.Clear();
            m_Locations.Clear();

            float step = Mathf.Clamp(settings?.RoadSampleStepMeters ?? 22f, 10f, 45f);
            float snapDist = Mathf.Clamp(settings?.InterRoadSnapMeters ?? 28f, 12f, 55f);
            float snapSqr = snapDist * snapDist;

            var trainRoadIndices = CollectTrainRoadIndices();
            for (int rIdx = 0; rIdx < 4096; rIdx++)
            {
                Road road = LevelRoads.getRoad(rIdx);
                if (road == null) break;
                if (trainRoadIndices.Contains(rIdx)) continue;
                if (road.joints == null || road.joints.Count < 2) continue;

                float len = road.getLengthEstimate();
                if (len <= 12f) continue;

                int firstNodeOfRoad = m_Nodes.Count;
                int segCount = road.isLoop ? road.joints.Count : road.joints.Count - 1;
                float distIntoNext = 0f;

                for (int segIdx = 0; segIdx < segCount; segIdx++)
                {
                    float segLen = Mathf.Max(0.5f, road.getLengthEstimate(segIdx));
                    RoadJoint j0 = road.joints[segIdx];
                    RoadJoint j1 = segIdx < road.joints.Count - 1 ? road.joints[segIdx + 1] : road.joints[0];
                    bool ignoreTerrain = (j0 != null && j0.ignoreTerrain) || (j1 != null && j1.ignoreTerrain);

                    float d = distIntoNext;
                    for (; d < segLen; d += step)
                    {
                        float t = Mathf.Clamp01(d / segLen);
                        AddSampledRoadNode(road, rIdx, segIdx, t, ignoreTerrain, firstNodeOfRoad);
                    }

                    distIntoNext = Mathf.Max(0f, d - segLen);
                }

                if (!road.isLoop && segCount > 0)
                {
                    int lastSeg = segCount - 1;
                    RoadJoint lj0 = road.joints[lastSeg];
                    RoadJoint lj1 = road.joints[lastSeg + 1];
                    bool lastIgnore = (lj0 != null && lj0.ignoreTerrain) || (lj1 != null && lj1.ignoreTerrain);
                    AddSampledRoadNode(road, rIdx, lastSeg, 1f, lastIgnore, firstNodeOfRoad);
                }

                if (road.isLoop && m_Nodes.Count - firstNodeOfRoad >= 3)
                {
                    int lastIdx = m_Nodes.Count - 1;
                    if (!m_Nodes[firstNodeOfRoad].Neighbors.Contains(lastIdx))
                        m_Nodes[firstNodeOfRoad].Neighbors.Add(lastIdx);
                    if (!m_Nodes[lastIdx].Neighbors.Contains(firstNodeOfRoad))
                        m_Nodes[lastIdx].Neighbors.Add(firstNodeOfRoad);
                }
            }

            // O(N) spatial hash intersection stitching
            float invCell = 1.0f / Math.Max(1f, snapDist);
            var grid = new Dictionary<long, List<int>>(m_Nodes.Count);
            for (int i = 0; i < m_Nodes.Count; i++)
            {
                Vector3 pos = m_Nodes[i].Position;
                int gx = Mathf.FloorToInt(pos.x * invCell);
                int gz = Mathf.FloorToInt(pos.z * invCell);
                long key = ((long)gx << 32) ^ (uint)gz;
                if (!grid.TryGetValue(key, out List<int> cell))
                {
                    cell = new List<int>(4);
                    grid[key] = cell;
                }
                cell.Add(i);
            }

            for (int i = 0; i < m_Nodes.Count; i++)
            {
                RoadGraphNode a = m_Nodes[i];
                int gx = Mathf.FloorToInt(a.Position.x * invCell);
                int gz = Mathf.FloorToInt(a.Position.z * invCell);

                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        long nKey = ((long)(gx + dx) << 32) ^ (uint)(gz + dz);
                        if (!grid.TryGetValue(nKey, out List<int> cell)) continue;

                        for (int k = 0; k < cell.Count; k++)
                        {
                            int j = cell[k];
                            if (j <= i) continue;
                            RoadGraphNode b = m_Nodes[j];
                            if (a.RoadIndex == b.RoadIndex && Mathf.Abs(i - j) <= 2) continue;

                            float dxp = a.Position.x - b.Position.x;
                            float dzp = a.Position.z - b.Position.z;
                            if (dxp * dxp + dzp * dzp <= snapSqr)
                            {
                                if (!a.Neighbors.Contains(j)) a.Neighbors.Add(j);
                                if (!b.Neighbors.Contains(i)) b.Neighbors.Add(i);
                            }
                        }
                    }
                }
            }

            DiscoverMapLocations();
            m_LoadedMapName = mapName;
            IsReady = m_Nodes.Count > 0 || m_Locations.Count > 0;

            if (saveAsync && IsReady)
            {
                var snapshot = BuildSnapshot(settings, mapName, liveRoads, liveLocations);
                _ = SaveSnapshotToDiskAsync(mapName, snapshot);
            }

            Logger.Log($"[VortixBots] Indexed {m_Nodes.Count} road node(s) and {m_Locations.Count} map location(s) for '{mapName}'.");
        }

        private void AddSampledRoadNode(Road road, int rIdx, int segIdx, float t, bool ignoreTerrain, int firstNodeOfRoad)
        {
            try
            {
                Vector3 pos = road.getPosition(segIdx, t);
                Vector3 dir = road.getVelocity(segIdx, t);
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                dir.Normalize();

                if (ignoreTerrain && road.joints != null && segIdx < road.joints.Count)
                {
                    RoadJoint j0 = road.joints[segIdx];
                    RoadJoint j1 = segIdx < road.joints.Count - 1 ? road.joints[segIdx + 1] : road.joints[0];
                    if (j0 != null && j1 != null)
                        pos.y += Mathf.Lerp(j0.offset, j1.offset, t);
                    pos.y = SampleRoadGroundY(pos, pos.y + 4.5f, 18f);
                }
                else
                {
                    pos.y = SampleRoadGroundY(pos, pos.y + 60f, 220f);
                }

                if (m_Nodes.Count > firstNodeOfRoad)
                {
                    Vector3 prevPos = m_Nodes[m_Nodes.Count - 1].Position;
                    if ((pos - prevPos).sqrMagnitude < 16f) return;
                }

                var node = new RoadGraphNode
                {
                    Index = m_Nodes.Count,
                    RoadIndex = rIdx,
                    Position = pos,
                    Forward = dir
                };
                m_Nodes.Add(node);

                if (m_Nodes.Count - firstNodeOfRoad > 1)
                {
                    int prevIdx = node.Index - 1;
                    node.Neighbors.Add(prevIdx);
                    m_Nodes[prevIdx].Neighbors.Add(node.Index);
                }
            }
            catch
            {
            }
        }

        private void DiscoverMapLocations()
        {
            m_Locations.Clear();
            IReadOnlyList<LocationDevkitNode> rawNodes = LocationDevkitNodeSystem.Get()?.GetAllNodes();
            if (rawNodes == null) return;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rawNodes.Count; i++)
            {
                LocationDevkitNode loc = rawNodes[i];
                if (loc == null || string.IsNullOrWhiteSpace(loc.locationName)) continue;

                string name = loc.locationName.Trim();
                if (!seen.Add(name)) continue;

                Vector3 rawPos = loc.transform.position;
                int nearest = FindNearestRoadNode(rawPos, 300f);
                Vector3 resolved = nearest >= 0 ? m_Nodes[nearest].Position : new Vector3(rawPos.x, SampleRoadGroundY(rawPos), rawPos.z);

                m_Locations.Add(new MapLocationEntry
                {
                    Name = name,
                    Position = resolved,
                    NearestRoadNodeIndex = nearest
                });
            }
        }

        private bool TryFindAStarRoadPath(int startIdx, int goalIdx, out List<int> path)
        {
            path = null;
            if (startIdx == goalIdx)
            {
                path = new List<int> { startIdx };
                return true;
            }

            int n = m_Nodes.Count;
            float[] gScore = new float[n];
            int[] cameFrom = new int[n];
            bool[] closed = new bool[n];

            for (int i = 0; i < n; i++)
            {
                gScore[i] = float.MaxValue;
                cameFrom[i] = -1;
            }

            Vector3 goalPos = m_Nodes[goalIdx].Position;
            gScore[startIdx] = 0f;
            float startF = Vector3.Distance(m_Nodes[startIdx].Position, goalPos);

            var open = new MinHeap();
            open.Push(startIdx, startF);

            while (open.Count > 0)
            {
                int current = open.Pop();
                if (closed[current]) continue;

                if (current == goalIdx)
                {
                    path = new List<int>(64);
                    int walk = current;
                    while (walk != -1)
                    {
                        path.Add(walk);
                        walk = cameFrom[walk];
                    }
                    path.Reverse();
                    return true;
                }

                closed[current] = true;
                List<int> neighbors = m_Nodes[current].Neighbors;
                Vector3 curPos = m_Nodes[current].Position;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    int nb = neighbors[i];
                    if (closed[nb]) continue;

                    float stepCost = Vector3.Distance(curPos, m_Nodes[nb].Position);
                    float tentativeG = gScore[current] + stepCost;

                    if (tentativeG < gScore[nb])
                    {
                        cameFrom[nb] = current;
                        gScore[nb] = tentativeG;
                        open.Push(nb, tentativeG + Vector3.Distance(m_Nodes[nb].Position, goalPos));
                    }
                }
            }

            return false;
        }

        private static void MeasureLiveSources(out int liveRoadCount, out int liveLocationCount)
        {
            liveRoadCount = 0;
            liveLocationCount = 0;

            try
            {
                var trainIndices = CollectTrainRoadIndices();
                for (int rIdx = 0; rIdx < 4096; rIdx++)
                {
                    Road road = LevelRoads.getRoad(rIdx);
                    if (road == null) break;
                    if (trainIndices.Contains(rIdx)) continue;
                    if (road.joints == null || road.joints.Count < 2) continue;
                    if (road.getLengthEstimate() <= 12f) continue;
                    liveRoadCount++;
                }
            }
            catch
            {
            }

            try
            {
                IReadOnlyList<LocationDevkitNode> nodes = LocationDevkitNodeSystem.Get()?.GetAllNodes();
                if (nodes != null)
                {
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        if (nodes[i] != null && !string.IsNullOrWhiteSpace(nodes[i].locationName))
                        {
                            liveLocationCount++;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static HashSet<int> CollectTrainRoadIndices()
        {
            var set = new HashSet<int>();
            try
            {
                var trains = Level.info?.configData?.Trains;
                if (trains != null)
                {
                    for (int i = 0; i < trains.Count; i++)
                    {
                        if (trains[i] != null) set.Add(trains[i].RoadIndex);
                    }
                }
            }
            catch
            {
            }
            return set;
        }

        private static string BuildConfigSignature(PluginSettings settings)
        {
            float step = Mathf.Clamp(settings?.RoadSampleStepMeters ?? 22f, 10f, 45f);
            float snap = Mathf.Clamp(settings?.InterRoadSnapMeters ?? 28f, 12f, 55f);
            return string.Format(CultureInfo.InvariantCulture, "v1|{0:0.##}|{1:0.##}", step, snap);
        }

        private static string SafeGetMapName()
        {
            try { return Level.info?.name ?? "Unknown"; }
            catch { return "Unknown"; }
        }

        private string GetCacheFilePath(string mapName)
        {
            string safe = string.IsNullOrWhiteSpace(mapName) ? "Unknown" : mapName.Trim();
            char[] chars = safe.ToLowerInvariant().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))) chars[i] = '_';
            }
            return Path.Combine(m_CacheDirectory, $"RoadGraph_{new string(chars).Trim('_')}.json");
        }

        private void RestoreFromModel(PersistedRoadGraphModel model, string mapName)
        {
            m_Nodes.Clear();
            m_Locations.Clear();

            int nCount = model.Nodes?.Count ?? 0;
            if (model.Nodes != null)
            {
                for (int i = 0; i < model.Nodes.Count; i++)
                {
                    PersistedRoadNodeDto dto = model.Nodes[i];
                    if (dto == null) continue;
                    var node = new RoadGraphNode
                    {
                        Index = i,
                        RoadIndex = dto.RoadIndex,
                        Position = new Vector3(dto.X, dto.Y, dto.Z),
                        Forward = new Vector3(dto.FwdX, dto.FwdY, dto.FwdZ)
                    };
                    if (dto.Neighbors != null)
                    {
                        for (int k = 0; k < dto.Neighbors.Length; k++)
                        {
                            int nb = dto.Neighbors[k];
                            if (nb >= 0 && nb < nCount && nb != i && !node.Neighbors.Contains(nb))
                            {
                                node.Neighbors.Add(nb);
                            }
                        }
                    }
                    m_Nodes.Add(node);
                }
            }

            if (model.Locations != null)
            {
                for (int i = 0; i < model.Locations.Count; i++)
                {
                    MapLocationDto loc = model.Locations[i];
                    if (loc == null) continue;
                    m_Locations.Add(new MapLocationEntry
                    {
                        Name = loc.Name,
                        Position = new Vector3(loc.X, loc.Y, loc.Z),
                        NearestRoadNodeIndex = loc.NearestRoadNodeIndex
                    });
                }
            }

            m_LoadedMapName = mapName;
            IsReady = m_Nodes.Count > 0 || m_Locations.Count > 0;
            Logger.Log($"[VortixBots] Restored {m_Nodes.Count} road node(s) and {m_Locations.Count} location(s) from cache for '{mapName}'.");
        }

        private PersistedRoadGraphModel BuildSnapshot(PluginSettings settings, string mapName, int liveRoads, int liveLocations)
        {
            var model = new PersistedRoadGraphModel
            {
                FormatVersion = 1,
                MapName = mapName,
                ConfigSignature = BuildConfigSignature(settings),
                LiveRoadCount = liveRoads,
                LiveLocationCount = liveLocations,
                Nodes = new List<PersistedRoadNodeDto>(m_Nodes.Count),
                Locations = new List<MapLocationDto>(m_Locations.Count)
            };

            for (int i = 0; i < m_Nodes.Count; i++)
            {
                RoadGraphNode n = m_Nodes[i];
                model.Nodes.Add(new PersistedRoadNodeDto
                {
                    Index = n.Index,
                    RoadIndex = n.RoadIndex,
                    X = n.Position.x,
                    Y = n.Position.y,
                    Z = n.Position.z,
                    FwdX = n.Forward.x,
                    FwdY = n.Forward.y,
                    FwdZ = n.Forward.z,
                    Neighbors = n.Neighbors.Count > 0 ? n.Neighbors.ToArray() : Array.Empty<int>()
                });
            }

            for (int i = 0; i < m_Locations.Count; i++)
            {
                MapLocationEntry loc = m_Locations[i];
                model.Locations.Add(new MapLocationDto
                {
                    Name = loc.Name,
                    X = loc.Position.x,
                    Y = loc.Position.y,
                    Z = loc.Position.z,
                    NearestRoadNodeIndex = loc.NearestRoadNodeIndex
                });
            }

            return model;
        }

        private async Task<PersistedRoadGraphModel> LoadSnapshotFromDiskAsync(string mapName)
        {
            string path = GetCacheFilePath(mapName);
            await m_IoGate.WaitAsync().ConfigureAwait(false);
            try
            {
                return await Task.Run(() =>
                {
                    if (!File.Exists(path)) return null;
                    string json = File.ReadAllText(path);
                    if (string.IsNullOrWhiteSpace(json)) return null;
                    return JsonConvert.DeserializeObject<PersistedRoadGraphModel>(json);
                }).ConfigureAwait(false);
            }
            catch
            {
                return null;
            }
            finally
            {
                m_IoGate.Release();
            }
        }

        private async Task SaveSnapshotToDiskAsync(string mapName, PersistedRoadGraphModel snapshot)
        {
            string path = GetCacheFilePath(mapName);
            await m_IoGate.WaitAsync().ConfigureAwait(false);
            try
            {
                await Task.Run(() =>
                {
                    string json = JsonConvert.SerializeObject(snapshot, Formatting.None);
                    if (!Directory.Exists(m_CacheDirectory)) Directory.CreateDirectory(m_CacheDirectory);
                    string tmp = path + ".tmp";
                    File.WriteAllText(tmp, json);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmp, path);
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
