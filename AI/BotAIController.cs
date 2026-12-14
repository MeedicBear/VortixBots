using System;
using System.Collections;
using System.Collections.Generic;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using VortixStudios.VortixBotCore;
using VortixStudios.VortixBots.API;
using VortixStudios.VortixBots.Helpers;
using VortixStudios.VortixBots.Models;
using VortixStudios.VortixBots.Services;
using Random = UnityEngine.Random;

namespace VortixStudios.VortixBots.AI
{
    public enum EBotState
    {
        Idle,
        Patrol,
        Chase,
        Attack,
        Flee,
        Dead
    }

    public class BotAIController : MonoBehaviour
    {
        private const float VanillaStandSpeed = 4.5f;
        private const float VanillaSprintSpeed = 7.0f;
        private const ushort JumpKeyMask = 1 << 0;
        private const ushort SprintKeyMask = 1 << 5;

        public Player Player { get; private set; }
        public Animal Animal { get; private set; }
        public bool IsAnimalBot => Animal != null;
        public ulong BotId { get; internal set; }
        public string DisplayName { get; internal set; }
        public BotProfile Profile { get; private set; }
        public BotType Type { get; set; }
        public BotType BotType => Type;
        public bool IsInVehicle => Player != null && Player.movement != null && Player.movement.getVehicle() != null;
        public bool IsEntityAlive => !m_IsDead && (IsAnimalBot ? (Animal != null && !Animal.isDead) : (Player != null && Player.life != null && !Player.life.isDead));
        public float HealthPercent
        {
            get
            {
                if (m_IsDead) return 0f;
                if (EffectiveMaxHealth > 0.5f)
                {
                    return Mathf.Clamp(Mathf.CeilToInt((VirtualHealth / EffectiveMaxHealth) * 100f), 0, 100);
                }
                if (IsAnimalBot)
                {
                    ushort maxNative = Animal != null && Animal.asset != null && Animal.asset.health > 0 ? Animal.asset.health : (ushort)100;
                    return Animal != null ? Mathf.Clamp(Mathf.RoundToInt((Animal.GetHealth() / maxNative) * 100f), 0, 100) : 0f;
                }
                return Player != null && Player.life != null ? Player.life.health : 0f;
            }
        }
        public bool IsFrozen { get; set; } = false;
        public BotWeaponOption SelectedWeapon { get; private set; }
        public BotSpawnZone SpawnZone { get; set; }
        public PatrolPath PatrolPath { get; set; }
        public PersistentBotData PersistentData { get; set; }
        public Vector3 SpawnPosition { get; set; }

        private EBotState m_State = EBotState.Idle;
        public EBotState State
        {
            get => m_State;
            private set
            {
                if (m_State == value) return;
                var old = m_State;
                m_State = value;
                BotLogger.LogState(Player, old, value);
            }
        }
        public Player TargetPlayer { get; private set; }
        public Zombie TargetZombie { get; private set; }

        public Player LastAttacker { get; private set; }
        public float LastDamageTime { get; private set; }
        public float EffectiveMaxHealth { get; private set; } = 100f;
        public float VirtualHealth { get; internal set; } = 100f;
        public InteractableVehicle SpawnedVehicle { get; set; }
        public float ChassisGroundOffset { get; set; } = 0.05f;

        public BotMission ActiveMission { get; private set; }
        public int CurrentMissionStageIndex { get; private set; }

        // Squad & Formations
        public BotAIController SquadLeader { get; private set; }
        public List<BotAIController> SquadMembers { get; } = new List<BotAIController>();
        public SquadFormation Formation { get; set; } = SquadFormation.Wedge;
        public float FormationSpacing { get; set; } = 3.5f;
        public bool IsSquadLeader => SquadLeader == null && SquadMembers.Count > 0;
        public bool IsSquadMember => SquadLeader != null;
        public SquadRole SquadRole { get; private set; } = SquadRole.None;
        public SquadRoleDefinition RoleDefinition { get; private set; }

        // Non-alloc static buffers shared across all bot instances
        private static readonly Collider[] s_ZombieOverlapBuffer = new Collider[32];
        private static readonly Collider[] s_AllyOverlapBuffer = new Collider[16];
        internal static readonly List<InteractableVehicle> s_NearbyVehiclesBuffer = new List<InteractableVehicle>(16);

        internal static InteractableVehicle FindClosestVehicle(Vector3 fromPos, List<InteractableVehicle> list)
        {
            if (list == null || list.Count == 0) return null;
            InteractableVehicle closest = null;
            float shortestDistSqr = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                var v = list[i];
                if (v == null || v.isDead || v.isExploded) continue;
                float d = (v.transform.position - fromPos).sqrMagnitude;
                if (d < shortestDistSqr)
                {
                    shortestDistSqr = d;
                    closest = v;
                }
            }
            return closest;
        }

        // Cached input queue and flags + shared VortixBotCore locomotion/driving/hostility state
        private Queue<PlayerInputPacket> m_InputQueue;
        private ushort[] m_InputFlags;
        private readonly BotFootLocomotionState m_FootState = new BotFootLocomotionState();
        private readonly BotVehicleDriveState m_DriveState = new BotVehicleDriveState();
        private readonly BotAnimalMoveState m_AnimalMoveState = new BotAnimalMoveState();
        private readonly BotHostilityTracker m_HostilityTracker = new BotHostilityTracker();

        private ItemGunAsset m_CachedWeaponGunAsset;
        private float m_PendingRawDamage = -1f;

        private int m_CurrentWaypointIndex;
        private Vector3 m_TargetDestination;
        private float m_NextPerceptionCheckTime;
        private float m_NextAttackTime;
        private float m_NextHealTime;
        private float m_NextWeaponCheckTime;
        private float m_IdleWaitTimer;
        private float m_FleeTimer;
        private float m_CurrentSpeedOverride;
        private bool m_IsDead;
        private Player m_PendingDamageInstigator;
        private float m_PendingDamageTimestamp = -999f;
        private EDeathCause m_LastDeathCause = EDeathCause.GUN;
        private BotSpawnZone m_ActiveTransitionZone;
        private float m_NextAutoBoardTime;
        private Vector3 m_CachedFormationSlot;
        private float m_NextFormationSlotUpdateTime;
        private float m_LastVehicleGroundY = float.NaN;
        private ushort m_CachedTurretItemId;
        private ItemGunAsset m_CachedTurretGunAsset;
        private float m_NextSurvivalTickTime;
        private bool m_HasDriveCommand;
        private Vector3 m_DriveDest;
        private float m_DriveSpeed;
        private float m_DriveThrottle;
        private Vector3 m_LastDriveProgressPos;
        private float m_LastDriveProgressTime;
        private float m_NextParkedPacketTime;
        private uint m_ChassisOffsetVehicleId;

        private void Awake()
        {
            Player = GetComponent<Player>();
            Animal = GetComponent<Animal>();
        }

        private void Start()
        {
            SpawnPosition = transform.position;
            m_TargetDestination = SpawnPosition;
            m_NextPerceptionCheckTime = Time.time + Random.Range(0.1f, 0.4f);

            if (IsAnimalBot)
            {
                m_AnimalMoveState.Reset(SpawnPosition, transform.rotation.eulerAngles.y, Time.time);

                if (Profile != null && !string.IsNullOrEmpty(Profile.DefaultMissionName))
                {
                    var mission = VortixBotsPlugin.Instance?.BotManager?.GetMission(Profile.DefaultMissionName);
                    if (mission != null)
                    {
                        StartMission(mission);
                    }
                }

                VortixBotsAPI.FireOnBotSpawned(this);
                return;
            }

            if (Player == null) return;

            Player.life.onDamaged += OnDamaged;
            Player.life.onLifeUpdated += OnLifeUpdated;

            if (Player.input != null)
            {
                m_InputQueue = ReflectionHelper.GetServersidePacketsQueue(Player.input);
                m_InputFlags = ReflectionHelper.GetInputFlags(Player.input);
            }

            m_FootState.LastFootProgressPos = SpawnPosition;
            m_FootState.LastFootProgressCheckTime = Time.time;
            m_FootState.CurrentFootYaw = transform.rotation.eulerAngles.y;
            m_FootState.FootDesiredYaw = m_FootState.CurrentFootYaw;
            m_FootState.FootDesiredPitch = 90f;

            // In Unturned, 90f is horizontal level eye level (0 = sky, 180 = feet)
            ReflectionHelper.SetLook(Player.look, m_FootState.CurrentFootYaw, 90f);

            // Small delay to ensure player equipment component is fully ready
            StartCoroutine(DelayedInitializeLoadout());

            if (Profile != null && !string.IsNullOrEmpty(Profile.DefaultMissionName))
            {
                var mission = VortixBotsPlugin.Instance?.BotManager?.GetMission(Profile.DefaultMissionName);
                if (mission != null)
                {
                    StartMission(mission);
                }
            }

            VortixBotsAPI.FireOnBotSpawned(this);
        }

        private IEnumerator DelayedInitializeLoadout()
        {
            yield return new WaitForSeconds(0.25f);
            if (Player == null || m_IsDead) yield break;

            if (ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle) == null)
            {
                InitializeLoadout();
            }
            else if (SelectedWeapon != null && SelectedWeapon.AmmoId > 0 && SelectedWeapon.AmmoCount > 0)
            {
                for (int i = 0; i < SelectedWeapon.AmmoCount; i++)
                {
                    Player.inventory.tryAddItem(new Item(SelectedWeapon.AmmoId, true), true);
                }
            }

            yield return new WaitForSeconds(0.25f);
            if (Player != null && !m_IsDead && ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle) == null)
            {
                EnsureWeaponEquipped();
            }
        }

        private void OnDestroy()
        {
            if (Player != null)
            {
                Player.life.onDamaged -= OnDamaged;
                Player.life.onLifeUpdated -= OnLifeUpdated;
            }
            if (Animal != null)
            {
                BotAnimalEngine.ReleaseManagedAnimal(Animal, killIfAlive: false, Vector3.zero);
            }
        }

        public void Initialize(BotProfile profile, BotType type, BotWeaponOption weapon, BotSpawnZone zone = null, PatrolPath path = null, PersistentBotData persistentData = null, SquadRoleDefinition roleDef = null, SquadRole role = SquadRole.None)
        {
            Profile = profile ?? new BotProfile();
            Type = type;
            SelectedWeapon = weapon;
            SpawnZone = zone;
            PatrolPath = path;
            PersistentData = persistentData;
            RoleDefinition = roleDef;
            SquadRole = role != SquadRole.None ? role : (roleDef?.Role ?? SquadRole.None);
            Formation = Profile.DefaultFormation;
            FormationSpacing = Profile.DefaultFormationSpacing;

            BotId = Player != null && Player.channel != null && Player.channel.owner != null && !(Player.channel.owner.playerID is null)
                ? Player.channel.owner.playerID.steamID.m_SteamID
                : 0UL;
            DisplayName = Player?.channel?.owner?.playerID?.characterName ?? Profile.Name;

            float maxHealth = Profile.MaxHealth;
            if (RoleDefinition != null && RoleDefinition.HealthMultiplier > 0f)
            {
                maxHealth *= RoleDefinition.HealthMultiplier;
            }

            EffectiveMaxHealth = Mathf.Max(1f, maxHealth > 0f ? maxHealth : 100f);
            VirtualHealth = EffectiveMaxHealth;

            if (SelectedWeapon != null && SelectedWeapon.WeaponId > 0)
            {
                m_CachedWeaponGunAsset = Assets.find(EAssetType.ITEM, SelectedWeapon.WeaponId) as ItemGunAsset;
            }

            if (Player != null)
            {
                Player.life.askHeal(100, true, true);
            }
        }

        public void InitializeAnimal(ulong botId, string displayName, BotProfile profile, BotType type, BotSpawnZone zone = null, PatrolPath path = null, PersistentBotData persistentData = null, SquadRoleDefinition roleDef = null, SquadRole role = SquadRole.None)
        {
            BotId = botId;
            DisplayName = !string.IsNullOrEmpty(displayName) ? displayName : (profile != null ? profile.Name : $"Animal_{botId}");
            Profile = profile ?? new BotProfile();
            Type = type;
            SelectedWeapon = null;
            SpawnZone = zone;
            PatrolPath = path;
            PersistentData = persistentData;
            RoleDefinition = roleDef;
            SquadRole = role != SquadRole.None ? role : (roleDef?.Role ?? SquadRole.None);
            Formation = Profile.DefaultFormation;
            FormationSpacing = Profile.DefaultFormationSpacing;

            float maxHealth = Profile.MaxHealth;
            if (RoleDefinition != null && RoleDefinition.HealthMultiplier > 0f)
            {
                maxHealth *= RoleDefinition.HealthMultiplier;
            }

            EffectiveMaxHealth = Mathf.Max(1f, maxHealth > 0f ? maxHealth : 100f);
            VirtualHealth = EffectiveMaxHealth;
            float virtualHp = VirtualHealth;
            BotAnimalEngine.ApplyAnimalHeal(Animal, ref virtualHp, EffectiveMaxHealth, 100);
            VirtualHealth = virtualHp;
        }

        public void TeleportBot(Vector3 pos, float yaw)
        {
            if (IsAnimalBot)
            {
                BotAnimalEngine.TeleportAnimal(Animal, m_AnimalMoveState, pos, yaw);
            }
            else if (Player != null)
            {
                Player.teleportToLocation(pos, yaw);
            }
        }

        public void HealBot(byte amount)
        {
            if (m_IsDead) return;
            float maxHp = EffectiveMaxHealth > 0f ? EffectiveMaxHealth : 100f;
            byte scaledHp = EffectiveMaxHealth > 0f && Mathf.Abs(EffectiveMaxHealth - 100f) > 0.5f
                ? (byte)Mathf.Clamp(Mathf.CeilToInt((amount / 100f) * EffectiveMaxHealth), 1, 255)
                : amount;
            float virtualHp = VirtualHealth;

            if (IsAnimalBot)
            {
                if (Animal == null || Animal.isDead) return;
                BotAnimalEngine.ApplyAnimalHeal(Animal, ref virtualHp, maxHp, scaledHp);
            }
            else
            {
                if (Player == null || Player.life == null) return;
                BotVirtualHealth.ApplyHeal(Player, ref virtualHp, maxHp, scaledHp);
            }

            VirtualHealth = virtualHp;
        }

        public void RebindConfigReferences(BotProfile newProfile, PatrolPath newPath, BotSpawnZone newZone, PersistentBotData newPersistent)
        {
            if (newProfile != null)
            {
                Profile = newProfile;
                float maxHealth = Profile.MaxHealth;
                if (RoleDefinition != null && RoleDefinition.HealthMultiplier > 0f)
                {
                    maxHealth *= RoleDefinition.HealthMultiplier;
                }
                float newMax = Mathf.Max(1f, maxHealth > 0f ? maxHealth : 100f);
                float ratio = EffectiveMaxHealth > 0f ? Mathf.Clamp01(VirtualHealth / EffectiveMaxHealth) : 1f;
                EffectiveMaxHealth = newMax;
                VirtualHealth = newMax * ratio;
            }
            if (newPath != null) PatrolPath = newPath;
            if (newZone != null) SpawnZone = newZone;
            if (newPersistent != null) PersistentData = newPersistent;
        }

        public void ClearTargetIfPlayer(ulong steamId)
        {
            if (steamId == 0UL) return;
            m_HostilityTracker.ClearHostile(steamId);
            if (TargetPlayer != null && TargetPlayer.channel != null && TargetPlayer.channel.owner != null &&
                !(TargetPlayer.channel.owner.playerID is null) && TargetPlayer.channel.owner.playerID.steamID.m_SteamID == steamId)
            {
                TargetPlayer = null;
                if (State == EBotState.Chase || State == EBotState.Attack)
                {
                    m_FootState.HasFootMoveIntent = false;
                    m_IdleWaitTimer = Time.time + 1.0f;
                    State = EBotState.Idle;
                }
            }

            if (LastAttacker != null && LastAttacker.channel != null && LastAttacker.channel.owner != null &&
                !(LastAttacker.channel.owner.playerID is null) && LastAttacker.channel.owner.playerID.steamID.m_SteamID == steamId)
            {
                LastAttacker = null;
            }
        }

        public void SetPatrolPath(PatrolPath path)
        {
            PatrolPath = path;
            m_CurrentWaypointIndex = 0;
            if (path != null && path.Waypoints.Count > 0)
            {
                m_TargetDestination = path.Waypoints[0].ToVector3();
                State = EBotState.Patrol;
            }
        }

        private void InitializeLoadout()
        {
            if (Player == null || SelectedWeapon == null) return;

            if (SelectedWeapon.WeaponId > 0)
            {
                BotEquipmentHelper.EquipItem(Player, SelectedWeapon.WeaponId);
            }

            if (SelectedWeapon.AmmoId > 0 && SelectedWeapon.AmmoCount > 0)
            {
                for (int i = 0; i < SelectedWeapon.AmmoCount; i++)
                {
                    Player.inventory.tryAddItem(new Item(SelectedWeapon.AmmoId, true), true);
                }
            }
        }

        public void EnsureWeaponEquipped()
        {
            if (Player == null || SelectedWeapon == null || SelectedWeapon.WeaponId == 0) return;

            if (ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle) != null) return;

            if (Player.equipment != null && Player.equipment.itemID != SelectedWeapon.WeaponId)
            {
                BotEquipmentHelper.EquipItem(Player, SelectedWeapon.WeaponId);
            }
        }

        public void SetTargetPlayer(Player target)
        {
            TargetPlayer = target;
            TargetZombie = null;
            if (target != null)
            {
                State = EBotState.Chase;
                if (BotLogger.ShouldLog)
                {
                    BotLogger.LogDebug("Target", $"'{Player?.channel?.owner?.playerID?.characterName}' acquired player '{target.channel?.owner?.playerID?.characterName}' (Dist: {Vector3.Distance(transform.position, target.transform.position):F1}m)");
                }
                VortixBotsAPI.FireOnBotTargetPlayer(this, target);
            }
        }

        public void SetTargetZombie(Zombie target)
        {
            TargetZombie = target;
            TargetPlayer = null;
            if (target != null)
            {
                State = EBotState.Chase;
                if (BotLogger.ShouldLog)
                {
                    BotLogger.LogDebug("Target", $"'{Player?.channel?.owner?.playerID?.characterName}' acquired Zombie (Dist: {Vector3.Distance(transform.position, target.transform.position):F1}m)");
                }
                VortixBotsAPI.FireOnBotTargetZombie(this, target);
            }
        }

        public void ClearTarget()
        {
            if (TargetPlayer != null || TargetZombie != null)
            {
                if (BotLogger.ShouldLog)
                {
                    BotLogger.LogDebug("Target", $"'{Player?.channel?.owner?.playerID?.characterName}' cleared target, returning to Idle");
                }
            }
            TargetPlayer = null;
            TargetZombie = null;
            m_FootState.HasFootMoveIntent = false;
            m_IdleWaitTimer = Time.time + Random.Range(1.2f, 2.5f);
            State = EBotState.Idle;
        }

        private void FixedUpdate()
        {
            if (m_IsDead || IsFrozen || IsAnimalBot) return;
            if (Player == null || Player.life == null || Player.life.isDead) return;

            var vehicle = Player.movement != null ? Player.movement.getVehicle() : null;
            if (m_HasDriveCommand && vehicle != null && !vehicle.isDead && !vehicle.isExploded)
            {
                if (Player.stance != null && Player.stance.stance == EPlayerStance.DRIVING &&
                    vehicle.findPlayerSeat(Player, out byte seatIndex) && seatIndex == 0 &&
                    (m_InputQueue == null || m_InputQueue.Count == 0))
                {
                    Vector3 curPos = ReflectionHelper.GetVehicleRealPosition(vehicle);
                    BotVehicleKinematics.DriveVehicleStep(
                        Player,
                        m_InputQueue,
                        m_DriveState,
                        vehicle,
                        curPos,
                        m_DriveDest,
                        !m_DriveState.HasLookaheadNext,
                        m_DriveSpeed,
                        m_DriveThrottle,
                        PlayerInput.RATE,
                        ChassisGroundOffset,
                        out m_LastVehicleGroundY);
                }
                return;
            }

            if (vehicle == null && Type != BotType.Dummy && m_InputQueue != null && Player.input != null &&
                m_InputQueue.Count < 2 && !ReflectionHelper.IsPendingVehicleChange(Player))
            {
                BotFootLocomotion.EnqueueFixedFootPacket(Player, m_FootState, m_InputQueue, m_InputFlags);
            }
        }

        private void Update()
        {
            if (m_IsDead) return;
            if (IsAnimalBot)
            {
                if (Animal == null || Animal.isDead)
                {
                    m_IsDead = true;
                    State = EBotState.Dead;
                    HandleDeath();
                    return;
                }
            }
            else if (Player == null || Player.life.isDead)
            {
                return;
            }

            if (IsFrozen)
            {
                m_HasDriveCommand = false;
                return;
            }

            // Vitals maintenance (food, water, stamina, virus, legs, bleed)
            if (Time.time >= m_NextSurvivalTickTime)
            {
                m_NextSurvivalTickTime = Time.time + 2.0f;
                MaintainVitals();
            }

            if (Type == BotType.Dummy) return;

            InteractableVehicle effectiveVehicle = null;
            if (!IsAnimalBot)
            {
                effectiveVehicle = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);

                // Periodic weapon equip verification (only when dismounted)
                if (Time.time >= m_NextWeaponCheckTime)
                {
                    m_NextWeaponCheckTime = Time.time + 2.0f;
                    if (effectiveVehicle == null)
                    {
                        EnsureWeaponEquipped();
                    }
                }
            }

            // Periodic perception update
            if (Time.time >= m_NextPerceptionCheckTime)
            {
                m_NextPerceptionCheckTime = Time.time + 0.35f;
                UpdatePerception();
            }

            // Vehicle Check
            if (effectiveVehicle != null)
            {
                m_FootState.HasFootMoveIntent = false;
                HandleVehicleState(effectiveVehicle);
                return;
            }

            m_HasDriveCommand = false;

            // Combat Medic Squad Healing
            if (RoleDefinition != null && RoleDefinition.CanHealSquadMembers && Time.time >= m_NextHealTime)
            {
                CheckMedicHealing();
            }

            // Squad Member Follower Routine (when following squad leader)
            if (SquadLeader != null && HandleSquadMemberUpdate())
            {
                return;
            }

            // State Machine
            switch (State)
            {
                case EBotState.Idle:
                    HandleIdleState();
                    break;
                case EBotState.Patrol:
                    HandlePatrolState();
                    break;
                case EBotState.Chase:
                    HandleChaseState();
                    break;
                case EBotState.Attack:
                    HandleAttackState();
                    break;
                case EBotState.Flee:
                    HandleFleeState();
                    break;
            }
        }

        private void MaintainVitals()
        {
            var settings = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings;
            if (settings != null && !settings.MaintainBotVitals) return;

            if (IsAnimalBot)
            {
                if (TargetPlayer == null && TargetZombie == null && Type != BotType.Dummy &&
                    Time.time - LastDamageTime > 15f && VirtualHealth < EffectiveMaxHealth)
                {
                    HealBot(5);
                }
                return;
            }

            if (Player == null || Player.life == null) return;

            if (Player.life.food < 90) Player.life.serverModifyFood(20f);
            if (Player.life.water < 90) Player.life.serverModifyWater(20f);
            if (Player.life.virus < 90) Player.life.serverModifyVirus(20f);
            if (Player.life.stamina < 80) Player.life.serverModifyStamina(40f);
            if (Player.life.isBroken) Player.life.serverSetLegsBroken(false);

            if (TargetPlayer == null && TargetZombie == null)
            {
                if (Player.life.isBleeding) Player.life.serverSetBleeding(false);
                if (Type != BotType.Dummy && Time.time - LastDamageTime > 15f && Player.life.health < 100)
                {
                    HealBot(5);
                }
            }
        }

        private void SetStanceIfNeeded(EPlayerStance desired)
        {
            if (IsAnimalBot) return;
            if (Player != null && Player.stance != null && Player.stance.stance != desired)
            {
                Player.stance.checkStance(desired, true);
            }
        }

        #region Perception & Faction Aggro

        private void UpdatePerception()
        {
            // Dormant / Low-power optimization: if no human players exist on the server, skip expensive perception
            // unless the bot is configured to hunt zombies or engage in faction warfare
            int totalClients = Provider.clients.Count;
            int botCount = VortixBotsPlugin.Instance?.BotManager?.ActiveBots.Count ?? 0;
            if (totalClients <= botCount && !Profile.TargetZombies && (Profile.HostileFactions == null || Profile.HostileFactions.Count == 0))
            {
                return;
            }

            CheckTransitionZones();

            if (!IsAnimalBot && Profile != null && Profile.AutoEnterNearbyVehicles && Player.movement.getVehicle() == null && TargetPlayer == null && TargetZombie == null)
            {
                CheckProximityAutoBoarding();
            }

            if (Type == BotType.Passive || Type == BotType.Dummy) return;

            // 1. Check if current Player target is still valid
            if (TargetPlayer != null)
            {
                var targetDistSqr = (transform.position - TargetPlayer.transform.position).sqrMagnitude;
                var maxDetection = GetEffectiveDetectionRange();
                var settings = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings;
                bool targetInSafezone = (settings == null || settings.RespectSafezones) &&
                    ((TargetPlayer.movement != null && TargetPlayer.movement.isSafe) || BotManager.IsPositionInSafezone(TargetPlayer.transform.position));

                if (TargetPlayer.life.isDead || targetInSafezone || !HasLineOfSight(TargetPlayer.transform.position + Vector3.up * 1.5f) || targetDistSqr > (maxDetection * maxDetection * 2.25f))
                {
                    TargetPlayer = null;
                    State = EBotState.Idle;
                    m_IdleWaitTimer = Time.time + 1.5f;
                }
            }

            // 2. Check if current Zombie target is still valid
            if (TargetZombie != null)
            {
                var zombieDistSqr = (transform.position - TargetZombie.transform.position).sqrMagnitude;
                var maxDetection = GetEffectiveDetectionRange();

                if (TargetZombie.isDead || !HasLineOfSight(TargetZombie.transform.position + Vector3.up * 1.5f) || zombieDistSqr > (maxDetection * maxDetection * 1.5f))
                {
                    TargetZombie = null;
                    State = EBotState.Idle;
                    m_IdleWaitTimer = Time.time + 1.5f;
                }
            }

            // 3. Search for targets if currently unengaged
            if (TargetPlayer == null && TargetZombie == null)
            {
                // First Priority: Rival Players or Rival Faction Bots
                var bestPlayerTarget = FindBestPlayerOrBotTarget();
                if (bestPlayerTarget != null)
                {
                    SetTargetPlayer(bestPlayerTarget);

                    var callout = Profile.PickRandomCallout(Profile.CalloutSpot);
                    BroadcastCallout(callout, Color.yellow);
                    return;
                }

                // Second Priority: Nearby Zombies (if enabled)
                if (Profile.TargetZombies)
                {
                    var bestZombie = FindBestZombieTarget();
                    if (bestZombie != null)
                    {
                        SetTargetZombie(bestZombie);
                    }
                }
            }
        }

        private float GetEffectiveDetectionRange()
        {
            float range = Profile.DetectionRange;
            if (RoleDefinition != null && RoleDefinition.RangeMultiplier > 0f)
            {
                range *= RoleDefinition.RangeMultiplier;
            }

            var settings = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings;

            bool isNight = LightingManager.time > (LightingManager.cycle * LightingManager.day);
            if (isNight)
            {
                bool hasNvg = Player != null && Player.clothing != null && (Player.clothing.glasses == 334 || Player.clothing.glasses == 1044);
                if (!hasNvg)
                {
                    range *= (settings?.NightPerceptionMultiplier ?? 0.5f);
                }
            }

            return range;
        }

        private Player FindBestPlayerOrBotTarget()
        {
            Player bestTarget = null;
            var maxRange = GetEffectiveDetectionRange();
            var shortestDistSqr = maxRange * maxRange;
            var myPos = transform.position;

            var manager = VortixBotsPlugin.Instance?.BotManager;
            for (int i = 0; i < Provider.clients.Count; i++)
            {
                var client = Provider.clients[i];
                if (client == null || client.player == null) continue;

                var candidate = client.player;
                if (candidate == Player || candidate.life.isDead) continue;

                // 1. Distance check FIRST before expensive player lookups or raycasts
                var distSqr = (myPos - candidate.transform.position).sqrMagnitude;
                if (distSqr > shortestDistSqr) continue;

                BotAIController otherBot = null;
                if (manager != null)
                {
                    manager.TryGetBot(candidate, out otherBot);
                }
                else
                {
                    otherBot = candidate.GetComponent<BotAIController>();
                }

                // Bot-on-Bot Faction check
                if (otherBot != null)
                {
                    // Same faction = allies
                    if (otherBot.Profile != null && otherBot.Profile.Faction.Equals(Profile.Faction, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    // Hostile faction check
                    if (otherBot.Profile == null || !Profile.IsFactionHostile(otherBot.Profile.Faction))
                    {
                        continue;
                    }
                }
                else
                {
                    // Neutral Guard Reputation + Active Attacker Aggro check
                    if (Type == BotType.Neutral)
                    {
                        bool badReputation = Profile.CheckReputation && candidate.skills != null && candidate.skills.reputation < Profile.ReputationThreshold;
                        float aggroTimeout = manager?.ConfigManager?.Settings?.NeutralAggroDurationSeconds ?? 90f;
                        ulong candId = candidate.channel != null && candidate.channel.owner != null && !(candidate.channel.owner.playerID is null)
                            ? candidate.channel.owner.playerID.steamID.m_SteamID
                            : 0UL;
                        bool isActiveAttacker = (candId != 0UL && m_HostilityTracker.IsHostile(candId)) ||
                            (candidate == LastAttacker && (aggroTimeout <= 0f || Time.time - LastDamageTime <= aggroTimeout));
                        if (!badReputation && !isActiveAttacker)
                        {
                            continue;
                        }
                    }

                    var settings = manager?.ConfigManager?.Settings;
                    if ((settings == null || settings.RespectSafezones) &&
                        ((candidate.movement != null && candidate.movement.isSafe) || BotManager.IsPositionInSafezone(candidate.transform.position)))
                    {
                        continue;
                    }
                }

                if (!HasLineOfSight(candidate.transform.position + Vector3.up * 1.5f))
                {
                    continue;
                }

                if (otherBot == null)
                {
                    if (PlatformAdapter.IsPlayerVanishedOrGod(candidate)) continue;
                }

                shortestDistSqr = distSqr;
                bestTarget = candidate;
            }

            return bestTarget;
        }

        private Zombie FindBestZombieTarget()
        {
            var maxRange = GetEffectiveDetectionRange() * 0.75f;
            var shortestDistSqr = maxRange * maxRange;
            Zombie bestZombie = null;
            var myPos = transform.position;

            int count = Physics.OverlapSphereNonAlloc(myPos, maxRange, s_ZombieOverlapBuffer, RayMasks.AGENT | RayMasks.ENEMY);
            for (int i = 0; i < count; i++)
            {
                var col = s_ZombieOverlapBuffer[i];
                if (col == null) continue;

                var zombie = DamageTool.getZombie(col.transform);
                if (zombie == null || zombie.isDead) continue;

                var distSqr = (myPos - zombie.transform.position).sqrMagnitude;
                if (distSqr < shortestDistSqr)
                {
                    if (HasLineOfSight(zombie.transform.position + Vector3.up * 1.5f))
                    {
                        shortestDistSqr = distSqr;
                        bestZombie = zombie;
                    }
                }
            }

            return bestZombie;
        }

        private bool HasLineOfSight(Vector3 targetEyePos)
        {
            Vector3 myEye = transform.position + Vector3.up * 1.6f;
            Transform vehTransform = SpawnedVehicle != null ? SpawnedVehicle.transform : null;
            return BotCombatUtility.HasLineOfSight(myEye, targetEyePos, transform, vehTransform);
        }

        private bool CheckLeashExceeded()
        {
            if (Profile.LeashDistance <= 0f) return false;

            var center = SpawnZone != null ? SpawnZone.Center.ToVector3() : SpawnPosition;
            var distSqr = (transform.position - center).sqrMagnitude;

            if (distSqr > (Profile.LeashDistance * Profile.LeashDistance))
            {
                var callout = Profile.PickRandomCallout(Profile.CalloutLeash);
                BroadcastCallout(callout, Color.yellow);

                ClearTarget();
                m_TargetDestination = center;
                State = EBotState.Patrol;
                return true;
            }

            return false;
        }

        #endregion

        #region State Handlers

        private void HandleIdleState()
        {
            if (Time.time < m_IdleWaitTimer)
            {
                float idleYaw = Player != null && Player.look != null ? Player.look.yaw : m_AnimalMoveState.CurrentYaw;
                SetStationaryLookIntent(idleYaw, 90f, snapYaw: false);
                return;
            }

            SetStanceIfNeeded(EPlayerStance.STAND);

            if (PatrolPath != null && PatrolPath.Waypoints.Count > 0)
            {
                m_TargetDestination = PatrolPath.Waypoints[m_CurrentWaypointIndex].ToVector3();
                State = EBotState.Patrol;
            }
            else
            {
                var radius = SpawnZone != null ? SpawnZone.Radius : 15f;
                var center = SpawnZone != null ? SpawnZone.Center.ToVector3() : SpawnPosition;
                bool respectSafezones = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings?.RespectSafezones ?? true;
                Vector3 chosen = center;
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    var randomOffset = Random.insideUnitSphere * radius;
                    randomOffset.y = 0;
                    Vector3 cand = center + randomOffset;
                    cand.y = RoadNetworkService.SampleRoadGroundY(cand, center.y + 8f, 36f);
                    if (!RoadNetworkService.IsPointSubmerged(cand) && (!respectSafezones || !BotManager.IsPositionInSafezone(cand)))
                    {
                        chosen = cand;
                        break;
                    }
                }

                m_TargetDestination = chosen;
                State = EBotState.Patrol;
            }
        }

        private void HandlePatrolState()
        {
            SetStanceIfNeeded(EPlayerStance.STAND);

            var distSqr = (transform.position - m_TargetDestination).sqrMagnitude;
            if (distSqr <= 2.25f)
            {
                if (PatrolPath != null && PatrolPath.Waypoints.Count > 0)
                {
                    var arrivedWaypoint = PatrolPath.Waypoints[m_CurrentWaypointIndex];
                    bool switchedPath = ExecuteWaypointAction(arrivedWaypoint);
                    if (switchedPath)
                    {
                        return;
                    }

                    m_CurrentWaypointIndex++;
                    bool reachedEndOfNonLoop = false;
                    if (m_CurrentWaypointIndex >= PatrolPath.Waypoints.Count)
                    {
                        if (ActiveMission != null)
                        {
                            AdvanceMissionStage();
                            return;
                        }

                        if (PatrolPath.IsLoop)
                        {
                            m_CurrentWaypointIndex = 0;
                        }
                        else
                        {
                            m_CurrentWaypointIndex = PatrolPath.Waypoints.Count - 1;
                            reachedEndOfNonLoop = true;
                        }
                    }

                    m_TargetDestination = PatrolPath.Waypoints[m_CurrentWaypointIndex].ToVector3();

                    // If ExecuteWaypointAction put the bot into Idle (e.g., WaypointActionType.Wait), keep its custom timer
                    if (State == EBotState.Idle)
                    {
                        return;
                    }

                    // Only pause in Idle at the end of a non-looping path or single-waypoint path
                    if (reachedEndOfNonLoop || PatrolPath.Waypoints.Count == 1)
                    {
                        State = EBotState.Idle;
                        m_IdleWaitTimer = Time.time + Random.Range(2.5f, 6.0f);
                    }
                    return;
                }

                State = EBotState.Idle;
                m_IdleWaitTimer = Time.time + Random.Range(2.5f, 6.0f);
                return;
            }

            MoveTowards(m_TargetDestination, Profile.WalkSpeed, false);
        }

        private void HandleChaseState()
        {
            Vector3 targetPos;
            bool targetDead;
            if (TargetPlayer != null)
            {
                targetPos = TargetPlayer.transform.position;
                targetDead = TargetPlayer.life.isDead;
            }
            else if (TargetZombie != null)
            {
                targetPos = TargetZombie.transform.position;
                targetDead = TargetZombie.isDead;
            }
            else
            {
                State = EBotState.Idle;
                return;
            }

            if (targetDead)
            {
                ClearTarget();
                return;
            }

            if (CheckLeashExceeded()) return;

            var distSqr = (transform.position - targetPos).sqrMagnitude;
            if (distSqr <= (Profile.AttackRange * Profile.AttackRange))
            {
                State = EBotState.Attack;
                return;
            }

            SetStanceIfNeeded(EPlayerStance.SPRINT);
            MoveTowards(targetPos, Profile.RunSpeed, true);
        }

        private void HandleAttackState()
        {
            Vector3 targetPos;
            bool targetDead = false;

            if (TargetPlayer != null)
            {
                targetPos = TargetPlayer.transform.position;
                targetDead = TargetPlayer.life.isDead;
            }
            else if (TargetZombie != null)
            {
                targetPos = TargetZombie.transform.position;
                targetDead = TargetZombie.isDead;
            }
            else
            {
                State = EBotState.Idle;
                return;
            }

            if (targetDead)
            {
                if (TargetPlayer != null)
                {
                    var callout = Profile.PickRandomCallout(Profile.CalloutKill);
                    BroadcastCallout(callout, Color.green);
                }

                ClearTarget();
                return;
            }

            if (CheckLeashExceeded()) return;

            var distSqr = (transform.position - targetPos).sqrMagnitude;
            if (distSqr > (Profile.AttackRange * Profile.AttackRange * 1.5f))
            {
                State = EBotState.Chase;
                return;
            }

            // Tactical Stance: Crouch when firing from medium distance (> 8m)
            SetStanceIfNeeded(distSqr > 64f ? EPlayerStance.CROUCH : EPlayerStance.STAND);

            AimAt(targetPos + Vector3.up * 1.4f);

            // Replicate stationary look yaw/pitch via FixedUpdate ring buffer
            if (Player != null && Player.look != null)
            {
                SetStationaryLookIntent(Player.look.yaw, Player.look.pitch, snapYaw: true);
            }
            else if (IsAnimalBot)
            {
                SetStationaryLookIntent(m_AnimalMoveState.CurrentYaw, 90f, snapYaw: true);
            }

            if (Time.time >= m_NextAttackTime)
            {
                float cooldown = Profile.AttackCooldownSeconds;
                if (RoleDefinition != null && RoleDefinition.AttackCooldownMultiplier > 0f)
                {
                    cooldown *= RoleDefinition.AttackCooldownMultiplier;
                }
                m_NextAttackTime = Time.time + cooldown;
                PerformAttack();
            }
        }

        private void HandleFleeState()
        {
            SetStanceIfNeeded(EPlayerStance.SPRINT);

            if (Time.time >= m_FleeTimer)
            {
                State = EBotState.Idle;
                m_IdleWaitTimer = Time.time + 3f;
                return;
            }

            MoveTowards(m_TargetDestination, Profile.RunSpeed, true);
        }

        #endregion

        #region Combat & Audio

        private void ComputeCombatModifiers(out float accuracy, out float damage, out float cooldown)
        {
            accuracy = Profile.AimAccuracyPercent;
            damage = Profile.AttackDamage;
            cooldown = Profile.AttackCooldownSeconds;
            if (RoleDefinition != null)
            {
                accuracy = Mathf.Clamp(accuracy + RoleDefinition.AccuracyModifier, 0f, 100f);
                if (RoleDefinition.AttackDamageMultiplier > 0f)
                {
                    damage *= RoleDefinition.AttackDamageMultiplier;
                }
                if (RoleDefinition.AttackCooldownMultiplier > 0f)
                {
                    cooldown *= RoleDefinition.AttackCooldownMultiplier;
                }
            }
        }

        private Vector3 ResolveShotDirection(Vector3 lookOrigin, Vector3 aimDir, float accuracy, float missSpread, bool updateAim, out bool isHit, out float roll)
        {
            Vector3 dir = BotCombatUtility.ResolveShotDirection(aimDir, accuracy, missSpread, out isHit, out roll);
            if (!isHit && updateAim)
            {
                AimAt(lookOrigin + dir * 30f);
            }
            return dir;
        }

        private void PerformAttack()
        {
            ComputeCombatModifiers(out float accuracy, out float damage, out _);
            float missSpread = Mathf.Max(1.0f, Profile.MissSpreadDegrees);

            if (IsAnimalBot)
            {
                if (Animal == null || Animal.isDead) return;
                float effectiveRange = Profile.AttackRange;
                if (RoleDefinition != null && RoleDefinition.RangeMultiplier > 0f)
                {
                    effectiveRange *= RoleDefinition.RangeMultiplier;
                }
                bool isRanged = effectiveRange > 4.5f;
                ushort fxId = isRanged ? Profile.AnimalAttackEffectId : (ushort)0;
                Vector3 lookOrigin = transform.position + Vector3.up * 1.35f;

                if (TargetPlayer != null)
                {
                    Vector3 targetCenter = TargetPlayer.transform.position + Vector3.up * 1.2f;
                    if (!HasLineOfSight(targetCenter))
                    {
                        State = EBotState.Chase;
                        return;
                    }

                    Vector3 aimDir = (targetCenter - lookOrigin).normalized;
                    Vector3 fireDir = ResolveShotDirection(lookOrigin, aimDir, accuracy, missSpread, true, out bool isHit, out float roll);
                    BotAnimalEngine.PlayAnimalAttackAnimation(Animal, fxId, lookOrigin);

                    if (isHit)
                    {
                        EDeathCause cause = (isRanged && fxId != 0) ? EDeathCause.GUN : EDeathCause.ANIMAL;
                        BotDamageHelper.DamageTargetFromAnimal(Animal, TargetPlayer, damage, fireDir, Profile.HeadshotChancePercent, cause);
                    }

                    if (BotLogger.ShouldLog)
                    {
                        string botName = DisplayName ?? "AnimalBot";
                        string targetName = TargetPlayer.channel?.owner?.playerID?.characterName ?? "Player";
                        float dist = Vector3.Distance(transform.position, TargetPlayer.transform.position);
                        BotLogger.LogCombat(botName, targetName, dist, accuracy, roll, isHit, isHit ? damage : 0f, isHit ? 0f : missSpread);
                    }
                }
                else if (TargetZombie != null && !TargetZombie.isDead)
                {
                    Vector3 targetCenter = TargetZombie.transform.position + Vector3.up * 1.4f;
                    if (!HasLineOfSight(targetCenter))
                    {
                        State = EBotState.Chase;
                        return;
                    }

                    Vector3 aimDir = (targetCenter - lookOrigin).normalized;
                    Vector3 fireDir = ResolveShotDirection(lookOrigin, aimDir, accuracy, missSpread, true, out bool isHit, out float roll);
                    BotAnimalEngine.PlayAnimalAttackAnimation(Animal, fxId, lookOrigin);

                    if (isHit)
                    {
                        var param = new DamageZombieParameters(TargetZombie, fireDir, damage)
                        {
                            limb = ELimb.SKULL,
                            times = 1f,
                            respectArmor = true
                        };
                        DamageTool.damageZombie(param, out _, out _);
                    }

                    if (BotLogger.ShouldLog)
                    {
                        string botName = DisplayName ?? "AnimalBot";
                        float dist = Vector3.Distance(transform.position, TargetZombie.transform.position);
                        BotLogger.LogCombat(botName, "Zombie", dist, accuracy, roll, isHit, isHit ? damage : 0f, isHit ? 0f : missSpread);
                    }
                }
                return;
            }

            if (Player == null) return;

            EnsureWeaponEquipped();
            bool isGun = Player.equipment != null && Player.equipment.asset is ItemGunAsset;

            // 1. Attack Target Player or Rival Bot
            if (TargetPlayer != null)
            {
                var lookOrigin = transform.position + Vector3.up * 1.5f;
                var targetCenter = TargetPlayer.transform.position + Vector3.up * 1.2f;
                if (!HasLineOfSight(targetCenter))
                {
                    State = EBotState.Chase;
                    return;
                }

                var aimDir = (targetCenter - lookOrigin).normalized;
                var fireDir = ResolveShotDirection(lookOrigin, aimDir, accuracy, missSpread, true, out bool isHit, out float roll);

                PlayWeaponFireEffects();

                if (isHit)
                {
                    BotDamageHelper.DamageTarget(Player, TargetPlayer, damage, fireDir, Profile.HeadshotChancePercent);
                }

                if (!isGun)
                {
                    Player.animator.sendGesture(isHit ? EPlayerGesture.PUNCH_RIGHT : EPlayerGesture.PUNCH_LEFT, true);
                }

                if (BotLogger.ShouldLog)
                {
                    string botName = Player.channel?.owner?.playerID?.characterName ?? "Bot";
                    string targetName = TargetPlayer.channel?.owner?.playerID?.characterName ?? "Player";
                    float dist = Vector3.Distance(transform.position, TargetPlayer.transform.position);
                    BotLogger.LogCombat(botName, targetName, dist, accuracy, roll, isHit, isHit ? damage : 0f, isHit ? 0f : missSpread);
                }
            }
            // 2. Attack Target Zombie
            else if (TargetZombie != null && !TargetZombie.isDead)
            {
                var lookOrigin = transform.position + Vector3.up * 1.5f;
                var targetCenter = TargetZombie.transform.position + Vector3.up * 1.4f;
                if (!HasLineOfSight(targetCenter))
                {
                    State = EBotState.Chase;
                    return;
                }

                var aimDir = (targetCenter - lookOrigin).normalized;
                var fireDir = ResolveShotDirection(lookOrigin, aimDir, accuracy, missSpread, true, out bool isHit, out float roll);

                PlayWeaponFireEffects();

                if (isHit)
                {
                    var param = new DamageZombieParameters(TargetZombie, fireDir, damage)
                    {
                        limb = ELimb.SKULL,
                        times = 1f,
                        respectArmor = true
                    };

                    DamageTool.damageZombie(param, out _, out _);
                }

                if (!isGun)
                {
                    Player.animator.sendGesture(isHit ? EPlayerGesture.PUNCH_RIGHT : EPlayerGesture.PUNCH_LEFT, true);
                }

                if (BotLogger.ShouldLog)
                {
                    string botName = Player.channel?.owner?.playerID?.characterName ?? "Bot";
                    float dist = Vector3.Distance(transform.position, TargetZombie.transform.position);
                    BotLogger.LogCombat(botName, "Zombie", dist, accuracy, roll, isHit, isHit ? damage : 0f, isHit ? 0f : missSpread);
                }
            }
        }

        private void PlayWeaponFireEffects()
        {
            try
            {
                if (Player.equipment != null && Player.equipment.asset is ItemGunAsset gunAsset)
                {
                    // 1. Refill ammo and trigger gunshot RPC through UseableGun if equipped
                    if (Player.equipment.useable is UseableGun gun)
                    {
                        ReflectionHelper.TriggerGunFire(gun);
                    }
                    else
                    {
#pragma warning disable CS0612, CS0618
                        if (gunAsset.muzzle != 0)
                        {
                            EffectManager.sendEffect(gunAsset.muzzle, 64f, Player.look.aim.position);
                        }
#pragma warning restore CS0612, CS0618
                        // Alert nearby zombies to gunshot
                        AlertTool.alert(Player.transform.position, gunAsset.alertRadius);
                    }
                }
                else if (m_CachedWeaponGunAsset != null && ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle) != null)
                {
                    // Mounted bots dequip their firearm before boarding; synthesize muzzle + gunshot alert for drive-bys
#pragma warning disable CS0612, CS0618
                    if (m_CachedWeaponGunAsset.muzzle != 0)
                    {
                        EffectManager.sendEffect(m_CachedWeaponGunAsset.muzzle, 64f, transform.position + Vector3.up * 1.9f);
                    }
#pragma warning restore CS0612, CS0618
                    AlertTool.alert(transform.position, m_CachedWeaponGunAsset.alertRadius);
                }
                else if (Player.equipment != null && Player.equipment.asset is ItemMeleeAsset)
                {
                    Player.animator.sendGesture(EPlayerGesture.PUNCH_RIGHT, true);
                }
            }
            catch
            {
            }
        }

        public bool IsAlliedWith(BotAIController other)
        {
            if (other == null) return false;
            if (other == this) return true;

            if (SquadLeader != null && (other == SquadLeader || other.SquadLeader == SquadLeader))
            {
                return true;
            }

            if (IsSquadLeader && other.SquadLeader == this)
            {
                return true;
            }

            if (Profile != null && other.Profile != null &&
                !string.IsNullOrEmpty(Profile.Faction) &&
                Profile.Faction.Equals(other.Profile.Faction, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        internal void RecordIncomingDamage(Player instigator, EDeathCause cause, float rawDamage = -1f)
        {
            m_PendingDamageInstigator = instigator;
            m_PendingDamageTimestamp = Time.time;
            m_LastDeathCause = cause;
            m_PendingRawDamage = rawDamage;
        }

        private void OnDamaged(byte damage)
        {
            if (m_IsDead) return;

            bool hasRecordedInstigator = Time.time - m_PendingDamageTimestamp <= 0.1f;
            Player attacker = hasRecordedInstigator ? m_PendingDamageInstigator : FindClosestAttackingPlayer();
            float recordedRawDamage = hasRecordedInstigator ? m_PendingRawDamage : -1f;
            m_PendingDamageTimestamp = -999f;
            m_PendingDamageInstigator = null;
            m_PendingRawDamage = -1f;

            if (attacker != null)
            {
                LastAttacker = attacker;
                LastDamageTime = Time.time;
                ulong attackerId = attacker.channel != null && attacker.channel.owner != null && !(attacker.channel.owner.playerID is null)
                    ? attacker.channel.owner.playerID.steamID.m_SteamID
                    : 0UL;
                if (attackerId != 0UL)
                {
                    float aggroTimeout = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings?.NeutralAggroDurationSeconds ?? 90f;
                    m_HostilityTracker.FlagHostile(attackerId, aggroTimeout > 0f ? aggroTimeout : 90f);
                }
            }

            VortixBotsAPI.FireOnBotDamaged(this, attacker, damage);

            // Dummy Mode: Accurate pre-scaled Damage Reporting & Auto-Heal
            if (Type == BotType.Dummy)
            {
                float shownDamage = recordedRawDamage > 0f ? recordedRawDamage : damage;
                if (attacker != null)
                {
                    ChatHelper.SendToPlayer(attacker, $"<color=#FFD700>[Dummy]</color> Hit for <b><color=#FF4444>{shownDamage:F0}</color></b> DMG! (MaxHP: {EffectiveMaxHealth:F0})", Color.white);
                }

                HealBot(100);
                return;
            }

            if (Mathf.Abs(EffectiveMaxHealth - 100f) <= 0.5f && Player != null && Player.life != null)
            {
                VirtualHealth = Player.life.health;
            }

            var callout = Profile.PickRandomCallout(Profile.CalloutDamage);
            BroadcastCallout(callout, Color.red);

            // Squad Alert & Aggro Sharing
            if (attacker != null)
            {
                if (IsSquadLeader)
                {
                    for (int i = 0; i < SquadMembers.Count; i++)
                    {
                        var m = SquadMembers[i];
                        if (m != null && m.TargetPlayer == null && m.Type != BotType.Passive)
                        {
                            m.SetTargetPlayer(attacker);
                        }
                    }
                }
                else if (SquadLeader != null)
                {
                    if (SquadLeader.TargetPlayer == null && SquadLeader.Type != BotType.Passive)
                    {
                        SquadLeader.SetTargetPlayer(attacker);
                    }
                    for (int i = 0; i < SquadLeader.SquadMembers.Count; i++)
                    {
                        var m = SquadLeader.SquadMembers[i];
                        if (m != null && m != this && m.TargetPlayer == null && m.Type != BotType.Passive)
                        {
                            m.SetTargetPlayer(attacker);
                        }
                    }
                }
            }

            // Vehicle combat reaction when damaged
            var curVehicle = Player.movement.getVehicle();
            if (curVehicle != null)
            {
                if (Profile.VehicleBehavior == VehicleCombatBehavior.DismountAndEngage)
                {
                    BailAllBotsFromVehicle(curVehicle);
                }
            }

            // Retaliate if neutral
            if (Type == BotType.Neutral && TargetPlayer == null && attacker != null)
            {
                SetTargetPlayer(attacker);
                AlertNearbyAllies(attacker);
            }
            // Flee if passive
            else if (Type == BotType.Passive)
            {
                var fleeDir = attacker != null
                    ? (transform.position - attacker.transform.position).normalized
                    : -transform.forward;

                m_TargetDestination = transform.position + fleeDir * 30f;
                m_FleeTimer = Time.time + 6f;
                State = EBotState.Flee;
            }
        }

        internal void OnAnimalDamaged(Player attacker, EDeathCause cause, float rawDamage)
        {
            if (m_IsDead || !IsAnimalBot) return;
            m_LastDeathCause = cause;
            bool shouldCallout = Time.time - LastDamageTime >= 4.0f;

            if (attacker != null)
            {
                LastAttacker = attacker;
                LastDamageTime = Time.time;
                ulong attackerId = attacker.channel != null && attacker.channel.owner != null && !(attacker.channel.owner.playerID is null)
                    ? attacker.channel.owner.playerID.steamID.m_SteamID
                    : 0UL;
                if (attackerId != 0UL)
                {
                    float aggroTimeout = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings?.NeutralAggroDurationSeconds ?? 90f;
                    m_HostilityTracker.FlagHostile(attackerId, aggroTimeout > 0f ? aggroTimeout : 90f);
                }
            }

            byte dmgByte = (byte)Mathf.Clamp(Mathf.RoundToInt(rawDamage), 0, 255);
            VortixBotsAPI.FireOnBotDamaged(this, attacker, dmgByte);

            if (Type == BotType.Dummy)
            {
                if (attacker != null)
                {
                    ChatHelper.SendToPlayer(attacker, $"<color=#FFD700>[Dummy]</color> Hit for <b><color=#FF4444>{rawDamage:F0}</color></b> DMG! (MaxHP: {EffectiveMaxHealth:F0})", Color.white);
                }
                HealBot(100);
                return;
            }

            if (shouldCallout)
            {
                BroadcastCallout(Profile.PickRandomCallout(Profile.CalloutDamage), Color.red);
            }

            if (attacker != null)
            {
                if (IsSquadLeader)
                {
                    for (int i = 0; i < SquadMembers.Count; i++)
                    {
                        var m = SquadMembers[i];
                        if (m != null && !m.m_IsDead && m.TargetPlayer == null && m.Type != BotType.Passive)
                        {
                            m.SetTargetPlayer(attacker);
                        }
                    }
                }
                else if (SquadLeader != null)
                {
                    if (!SquadLeader.m_IsDead && SquadLeader.TargetPlayer == null && SquadLeader.Type != BotType.Passive)
                    {
                        SquadLeader.SetTargetPlayer(attacker);
                    }
                    for (int i = 0; i < SquadLeader.SquadMembers.Count; i++)
                    {
                        var m = SquadLeader.SquadMembers[i];
                        if (m != null && m != this && m.TargetPlayer == null && m.Type != BotType.Passive)
                        {
                            m.SetTargetPlayer(attacker);
                        }
                    }
                }
            }

            if (Type == BotType.Neutral && TargetPlayer == null && attacker != null)
            {
                SetTargetPlayer(attacker);
                AlertNearbyAllies(attacker);
            }
            else if (Type == BotType.Passive)
            {
                BotAnimalEngine.PlayAnimalStartleAnimation(Animal);
                var fleeDir = attacker != null
                    ? (transform.position - attacker.transform.position).normalized
                    : -transform.forward;

                m_TargetDestination = transform.position + fleeDir * 30f;
                m_FleeTimer = Time.time + 8f;
                State = EBotState.Flee;
            }
        }

        public void OnVehicleAttacked(Player attacker)
        {
            if (m_IsDead || attacker == null || Type == BotType.Dummy) return;

            LastAttacker = attacker;
            LastDamageTime = Time.time;
            ulong attackerId = attacker.channel != null && attacker.channel.owner != null && !(attacker.channel.owner.playerID is null)
                ? attacker.channel.owner.playerID.steamID.m_SteamID
                : 0UL;
            if (attackerId != 0UL)
            {
                float aggroTimeout = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings?.NeutralAggroDurationSeconds ?? 90f;
                m_HostilityTracker.FlagHostile(attackerId, aggroTimeout > 0f ? aggroTimeout : 90f);
            }

            if (Type == BotType.Hostile || Type == BotType.Neutral)
            {
                if (TargetPlayer == null)
                {
                    SetTargetPlayer(attacker);
                }
                if (Type == BotType.Neutral)
                {
                    AlertNearbyAllies(attacker);
                }
            }

            var curVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);
            if (curVeh != null && Profile.VehicleBehavior == VehicleCombatBehavior.DismountAndEngage)
            {
                BailAllBotsFromVehicle(curVeh);
            }
        }

        private Player FindClosestAttackingPlayer()
        {
            Player closest = null;
            float shortestDistSqr = 2500f; // 50m max
            var manager = VortixBotsPlugin.Instance?.BotManager;

            for (int i = 0; i < Provider.clients.Count; i++)
            {
                var c = Provider.clients[i];
                if (c?.player == null || c.player == Player) continue;

                BotAIController otherBot = null;
                if (manager != null)
                {
                    manager.TryGetBot(c.player, out otherBot);
                }
                else
                {
                    otherBot = c.player.GetComponent<BotAIController>();
                }
                if (otherBot != null && IsAlliedWith(otherBot)) continue;

                var distSqr = (transform.position - c.player.transform.position).sqrMagnitude;
                if (distSqr < shortestDistSqr && HasLineOfSight(c.player.transform.position + Vector3.up * 1.5f))
                {
                    shortestDistSqr = distSqr;
                    closest = c.player;
                }
            }
            return closest;
        }

        private void AlertNearbyAllies(Player threat)
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, 30f, s_AllyOverlapBuffer, RayMasks.PLAYER);
            for (int i = 0; i < count; i++)
            {
                var col = s_AllyOverlapBuffer[i];
                if (col == null) continue;

                var ally = col.GetComponent<BotAIController>();
                if (ally != null && ally != this && ally.Type == BotType.Neutral && ally.TargetPlayer == null)
                {
                    if (ally.Profile != null && ally.Profile.Faction.Equals(Profile.Faction, StringComparison.OrdinalIgnoreCase))
                    {
                        ally.SetTargetPlayer(threat);
                    }
                }
            }
        }

        private void BroadcastCallout(string message, Color color)
        {
            if (string.IsNullOrEmpty(message)) return;

            var manager = VortixBotsPlugin.Instance?.BotManager;
            var settings = manager?.ConfigManager?.Settings;
            if (settings != null && !settings.EnableProximityCallouts) return;

            float calloutDist = settings?.CalloutDistance ?? 25f;
            float maxDistSqr = calloutDist * calloutDist;
            string formatted = null;

            for (int i = 0; i < Provider.clients.Count; i++)
            {
                var c = Provider.clients[i];
                if (c?.player == null || c.player == Player) continue;

                if (manager != null && manager.IsBot(c.playerID.steamID.m_SteamID)) continue;

                var distSqr = (transform.position - c.player.transform.position).sqrMagnitude;
                if (distSqr <= maxDistSqr)
                {
                    if (formatted == null)
                    {
                        formatted = $"<b><color=#FF8800>[{Profile.Name}]:</color></b> {message}";
                    }
                    ChatHelper.SendToPlayer(c.player, formatted, color, Profile.CalloutIconUrl);
                }
            }
        }

        private void OnLifeUpdated(bool isDead)
        {
            if (isDead && !m_IsDead)
            {
                m_IsDead = true;
                State = EBotState.Dead;
                HandleDeath();
            }
        }

        private void HandleDeath()
        {
            // Eject from vehicle if driving or passenger
            BailFromVehicle();

            // Squad handling on death
            if (IsSquadLeader)
            {
                PromoteNextSquadLeader();
            }
            else if (SquadLeader != null)
            {
                SquadLeader.RemoveSquadMember(this);
            }

            // 1. Process Kill Rewards & Killfeed Announcements (human killers only)
            var manager = VortixBotsPlugin.Instance?.BotManager;
            bool killerIsHuman = LastAttacker != null && !LastAttacker.life.isDead &&
                (manager == null || !manager.IsBotPlayer(LastAttacker));

            if (killerIsHuman)
            {
                if (Profile.RewardExp > 0)
                {
                    LastAttacker.skills.ServerModifyExperience((int)Profile.RewardExp);
                }

                if (Profile.RewardReputation != 0)
                {
                    LastAttacker.skills.askRep(Profile.RewardReputation);
                }

                ChatHelper.SendToPlayer(LastAttacker, $"<color=#FFD700>★</color> Eliminated <b>{Profile.Name}</b>! (<color=#00FF88>+{Profile.RewardExp} XP</color>, <color=#33AAFF>{Profile.RewardReputation:+0;-0;0} Rep</color>)", Color.white);

                if (Profile.KillBroadcast && !string.IsNullOrEmpty(Profile.KillBroadcastMessage))
                {
                    string killerName = LastAttacker.channel?.owner?.playerID?.characterName ?? "Survivor";
                    string botName = !string.IsNullOrEmpty(DisplayName) ? DisplayName : (Player?.channel?.owner?.playerID?.characterName ?? Profile.Name);
                    var msg = Profile.KillBroadcastMessage
                        .Replace("{KillerName}", killerName)
                        .Replace("{BotName}", botName)
                        .Replace("{ProfileName}", Profile.Name);

                    ChatHelper.Broadcast(msg, Color.white, Profile.KillBroadcastIconUrl);
                }
            }

            // 2. Fire Public API Event
            VortixBotsAPI.FireOnBotDied(this, LastAttacker, m_LastDeathCause);

            // 3. Drop loot (if enabled globally and in profile)
            var settings = manager?.ConfigManager?.Settings;
            bool canDrop = (settings == null || settings.EnableBotLootDrops) && (Profile != null && Profile.DropLoot);

            if (canDrop)
            {
                if (Profile?.Drops != null && Profile.Drops.Count > 0)
                {
                    for (int i = 0; i < Profile.Drops.Count; i++)
                    {
                        var drop = Profile.Drops[i];
                        if (drop.ItemId == 0) continue;

                        var roll = Random.Range(0f, 100f);
                        if (roll <= drop.ChancePercent)
                        {
                            int minAmt = Mathf.Max(1, drop.MinAmount);
                            int maxAmt = Mathf.Max(minAmt, drop.MaxAmount);
                            var amount = (byte)Mathf.Clamp(Random.Range(minAmt, maxAmt + 1), 1, 255);
                            ItemManager.dropItem(new Item(drop.ItemId, amount, 100), transform.position + Vector3.up * 0.5f, true, true, true);
                        }
                    }
                }
            }
            else if (Player != null && Player.inventory != null)
            {
                // Clear inventory to ensure nothing drops on death
                try
                {
                    for (byte page = 0; page < PlayerInventory.PAGES - 2; page++)
                    {
                        var count = Player.inventory.getItemCount(page);
                        for (int i = count - 1; i >= 0; i--)
                        {
                            Player.inventory.removeItem(page, (byte)i);
                        }
                    }
                }
                catch
                {
                }
            }

            if (IsAnimalBot)
            {
                BotAnimalEngine.ReleaseManagedAnimal(Animal, killIfAlive: false, Vector3.zero);
            }

            manager?.OnBotDied(this);
        }

        #endregion

        #region Movement & Aiming

        public float GetRegulatedSpeed(float speed, bool isVehicle)
        {
            var settings = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings;
            float result = m_CurrentSpeedOverride > 0 ? m_CurrentSpeedOverride : speed;

            if (settings != null)
            {
                if (settings.GlobalSpeedMultiplier > 0f)
                {
                    result *= settings.GlobalSpeedMultiplier;
                }

                if (settings.EnableGlobalSpeedZone)
                {
                    var center = settings.GlobalSpeedZoneCenter.ToVector3();
                    var curVeh = Player != null && Player.movement != null ? Player.movement.getVehicle() : null;
                    var checkPos = curVeh != null ? curVeh.transform.position : transform.position;
                    float distSqr = (checkPos - center).sqrMagnitude;
                    float radiusSqr = settings.GlobalSpeedZoneRadius * settings.GlobalSpeedZoneRadius;

                    if (distSqr <= radiusSqr)
                    {
                        if (isVehicle)
                        {
                            result = Mathf.Min(result, settings.GlobalSpeedZoneVehicleSpeed);
                        }
                        else
                        {
                            result = Mathf.Min(result, settings.GlobalSpeedZoneFootSpeed);
                        }
                    }
                }
            }

            return result;
        }

        private void MoveTowards(Vector3 destination, float speed, bool sprint)
        {
            float effectiveSpeed = GetRegulatedSpeed(speed, false);
            if (IsAnimalBot)
            {
                BotAnimalEngine.StepAnimalMovement(Animal, m_AnimalMoveState, destination, effectiveSpeed, sprint, Time.deltaTime);
                return;
            }
            Transform ignoreVeh = SpawnedVehicle != null ? SpawnedVehicle.transform : null;
            BotFootLocomotion.UpdateMoveIntent(Player, m_FootState, destination, effectiveSpeed, sprint, ignoreVeh);
        }

        private void AimAt(Vector3 targetPoint)
        {
            if (IsAnimalBot)
            {
                BotAnimalEngine.AimAnimalAt(Animal, m_AnimalMoveState, targetPoint);
                return;
            }
            BotFootLocomotion.AimAt(Player, m_FootState, targetPoint);
        }

        private void SetStationaryLookIntent(float yaw, float pitch, bool snapYaw)
        {
            if (IsAnimalBot)
            {
                BotAnimalEngine.SyncAnimalIdle(Animal, m_AnimalMoveState, yaw, Time.deltaTime);
                return;
            }
            BotFootLocomotion.SetStationaryLookIntent(Player, m_FootState, yaw, pitch, snapYaw);
        }

        #endregion

        #region Vehicle Operation & Combat

        private void HandleVehicleState(InteractableVehicle vehicle)
        {
            if (vehicle == null) return;

            // Check if vehicle is destroyed, exploded, or dead
            if (vehicle.isExploded || (vehicle.usesHealth && vehicle.health == 0))
            {
                m_HasDriveCommand = false;
                BailFromVehicle();
                return;
            }

            // Check low health emergency bail (e.g. 25% health)
            if (vehicle.usesHealth && vehicle.health < (vehicle.asset.health * Profile.VehicleBailHealthPercentage))
            {
                m_HasDriveCommand = false;
                var callout = Profile.PickRandomCallout(Profile.CalloutDamage);
                BroadcastCallout(callout, Color.red);
                BailAllBotsFromVehicle(vehicle);
                return;
            }

            // Maintain fuel, battery & night headlights on active bot vehicles
            if (vehicle.usesFuel && vehicle.fuel < 500) vehicle.askFillFuel(1000);
            if (vehicle.batteryCharge < 5000) vehicle.tellBatteryCharge(10000);

            bool isNight = LevelLighting.time > 0.72f || LevelLighting.time < 0.22f;
            if (vehicle.headlightsOn != isNight)
            {
                VehicleManager.ReceiveVehicleHeadlights(vehicle.instanceID, isNight);
            }

            if (m_ChassisOffsetVehicleId != vehicle.instanceID)
            {
                m_ChassisOffsetVehicleId = vehicle.instanceID;
                ChassisGroundOffset = ReflectionHelper.ComputeChassisGroundOffset(vehicle);
            }

            if (!vehicle.findPlayerSeat(Player, out byte seatIndex))
            {
                m_HasDriveCommand = false;
                return;
            }

            if (seatIndex == 0)
            {
                // Driver: evaluate path/combat intent on Update; kinematics step runs at PlayerInput.RATE in FixedUpdate
                m_HasDriveCommand = false;
                UpdateVehicleDriver(vehicle);
                if (!m_HasDriveCommand)
                {
                    ParkVehicleStill(vehicle);
                }
            }
            else
            {
                m_HasDriveCommand = false;
                // Passenger / Gunner
                var passenger = vehicle.GetSeatByIndex(seatIndex);
                if (passenger?.turret != null && Profile.CanUseVehicleTurret)
                {
                    UpdateVehicleTurretGunner(vehicle, passenger);
                }
                else
                {
                    UpdateVehiclePassenger(vehicle);
                }
            }
        }

        private void UpdateVehicleDriver(InteractableVehicle vehicle)
        {
            // 1. Check Combat Target
            if (TargetPlayer != null || TargetZombie != null)
            {
                Vector3 targetPos = TargetPlayer != null ? TargetPlayer.transform.position : TargetZombie.transform.position;
                bool isDead = TargetPlayer != null ? TargetPlayer.life.isDead : TargetZombie.isDead;

                if (isDead)
                {
                    ClearTarget();
                    return;
                }

                if (CheckLeashExceeded()) return;

                switch (Profile.VehicleBehavior)
                {
                    case VehicleCombatBehavior.DismountAndEngage:
                    {
                        float distSqr = (vehicle.transform.position - targetPos).sqrMagnitude;
                        if (distSqr <= (Profile.AttackRange * Profile.AttackRange * 1.4f))
                        {
                            // Dismount entire bot crew and attack on foot
                            BailAllBotsFromVehicle(vehicle);
                            State = EBotState.Attack;
                            return;
                        }

                        // Drive closer before dismounting
                        m_DriveState.HasLookaheadNext = false;
                        DriveTowards(vehicle, targetPos, Profile.VehicleSpeed, 1.0f);
                        return;
                    }

                    case VehicleCombatBehavior.Ram:
                    {
                        float distSqr = (vehicle.transform.position - targetPos).sqrMagnitude;
                        if (distSqr <= 16f) // Within 4 meters
                        {
                            var impactDir = vehicle.transform.forward;
                            if (TargetPlayer != null)
                            {
                                BotDamageHelper.DamageTargetWithVehicle(Player, TargetPlayer, Profile.VehicleRamDamage, impactDir);
                            }
                            else if (TargetZombie != null)
                            {
                                BotDamageHelper.DamageZombieWithVehicle(TargetZombie, Profile.VehicleRamDamage, impactDir);
                            }
                        }

                        // Steer directly into target at high throttle
                        m_DriveState.HasLookaheadNext = false;
                        DriveTowards(vehicle, targetPos, Profile.VehicleSpeed * 1.25f, 1.0f);
                        return;
                    }

                    case VehicleCombatBehavior.DriveAway:
                    {
                        // Escape along patrol path or flee opposite direction
                        if (PatrolPath != null && PatrolPath.Waypoints.Count > 0)
                        {
                            AdvanceVehiclePatrolWaypoint(vehicle);
                            DriveTowards(vehicle, m_TargetDestination, Profile.VehicleSpeed * 1.35f, 1.0f);
                        }
                        else
                        {
                            m_DriveState.HasLookaheadNext = false;
                            var fleeDir = (vehicle.transform.position - targetPos).normalized;
                            DriveTowards(vehicle, vehicle.transform.position + fleeDir * 40f, Profile.VehicleSpeed * 1.35f, 1.0f);
                        }
                        return;
                    }

                    case VehicleCombatBehavior.StayAndTurret:
                    case VehicleCombatBehavior.DismountWhenDamaged:
                    {
                        // Maintain patrol or orbit around target at standoff distance
                        float distSqr = (vehicle.transform.position - targetPos).sqrMagnitude;
                        if (distSqr < 400f) // Within 20m, keep driving along path
                        {
                            if (PatrolPath != null && PatrolPath.Waypoints.Count > 0)
                            {
                                AdvanceVehiclePatrolWaypoint(vehicle);
                                DriveTowards(vehicle, m_TargetDestination, Profile.VehicleSpeed * 0.8f, 1.0f);
                            }
                            else
                            {
                                // Circle around target
                                m_DriveState.HasLookaheadNext = false;
                                var orbitPoint = targetPos + (vehicle.transform.position - targetPos).normalized * 22f + vehicle.transform.right * 10f;
                                DriveTowards(vehicle, orbitPoint, Profile.VehicleSpeed * 0.75f, 1.0f);
                            }
                        }
                        else
                        {
                            m_DriveState.HasLookaheadNext = false;
                            DriveTowards(vehicle, targetPos, Profile.VehicleSpeed, 1.0f);
                        }
                        return;
                    }
                }
            }

            // Respect WaypointActionType.Wait while seated as driver
            if (State == EBotState.Idle)
            {
                if (Time.time < m_IdleWaitTimer)
                {
                    m_LastDriveProgressTime = Time.time;
                    m_LastDriveProgressPos = vehicle.transform.position;
                    return;
                }
                State = EBotState.Patrol;
            }

            // 2. No Active Target - Cruise along Plotted Road / Patrol Path
            if (PatrolPath != null && PatrolPath.Waypoints.Count > 0)
            {
                AdvanceVehiclePatrolWaypoint(vehicle);
                if (State == EBotState.Idle || PatrolPath == null || PatrolPath.Waypoints.Count == 0)
                {
                    return;
                }

                CheckVehicleStuckRecovery(vehicle);
                DriveTowards(vehicle, m_TargetDestination, Profile.VehicleSpeed, 1.0f);
            }
            else
            {
                m_DriveState.HasLookaheadNext = false;
                // If in a zone, cruise around center
                var center = SpawnZone != null ? SpawnZone.Center.ToVector3() : SpawnPosition;
                var distToCenterSqr = (vehicle.transform.position - center).sqrMagnitude;
                if (distToCenterSqr > 400f)
                {
                    DriveTowards(vehicle, center, Profile.VehicleSpeed, 1.0f);
                }
            }
        }

        private void AdvanceVehiclePatrolWaypoint(InteractableVehicle vehicle)
        {
            if (PatrolPath == null || PatrolPath.Waypoints.Count == 0) return;

            Vector3 vehPos = ReflectionHelper.GetVehicleRealPosition(vehicle);
            float arrivalSqr = Profile.VehicleArrivalDistance * Profile.VehicleArrivalDistance;
            int visited = 0;
            int maxVisits = PatrolPath.Waypoints.Count;

            while (m_CurrentWaypointIndex < PatrolPath.Waypoints.Count && visited < maxVisits)
            {
                visited++;
                var wp = PatrolPath.Waypoints[m_CurrentWaypointIndex];
                Vector3 wpPos = wp.ToVector3();
                Vector3 toTarget = wpPos - vehPos;
                toTarget.y = 0f;

                bool hasNext = m_CurrentWaypointIndex < PatrolPath.Waypoints.Count - 1;
                bool arrived = toTarget.sqrMagnitude <= arrivalSqr;

                // Corner overshoot skip when no special action is attached on intermediate road nodes
                if (!arrived && hasNext && wp.Action == WaypointActionType.None && toTarget.sqrMagnitude <= 196f)
                {
                    Vector3 segDir = PatrolPath.Waypoints[m_CurrentWaypointIndex + 1].ToVector3() - wpPos;
                    segDir.y = 0f;
                    if (segDir.sqrMagnitude > 1f && Vector3.Dot(toTarget, segDir) < 0f)
                    {
                        m_CurrentWaypointIndex++;
                        continue;
                    }
                }

                if (!arrived)
                {
                    m_TargetDestination = wpPos;
                    if (hasNext)
                    {
                        m_DriveState.LookaheadNextPoint = PatrolPath.Waypoints[m_CurrentWaypointIndex + 1].ToVector3();
                        m_DriveState.HasLookaheadNext = true;
                    }
                    else
                    {
                        m_DriveState.HasLookaheadNext = false;
                    }
                    return;
                }

                bool switchedPath = ExecuteWaypointAction(wp);
                if (switchedPath)
                {
                    return;
                }

                m_CurrentWaypointIndex++;
                if (m_CurrentWaypointIndex >= PatrolPath.Waypoints.Count)
                {
                    if (ActiveMission != null)
                    {
                        AdvanceMissionStage();
                        return;
                    }

                    if (!PatrolPath.IsLoop && Profile.DismountAtEndOfPath)
                    {
                        BailAllBotsFromVehicle(vehicle);
                        State = EBotState.Idle;
                        return;
                    }

                    if (PatrolPath.IsLoop)
                    {
                        m_CurrentWaypointIndex = 0;
                    }
                    else
                    {
                        m_CurrentWaypointIndex = PatrolPath.Waypoints.Count - 1;
                        m_TargetDestination = PatrolPath.Waypoints[m_CurrentWaypointIndex].ToVector3();
                        State = EBotState.Idle;
                        m_IdleWaitTimer = Time.time + 3f;
                        return;
                    }
                }

                if (State == EBotState.Idle || PatrolPath.Waypoints.Count == 1)
                {
                    m_TargetDestination = PatrolPath.Waypoints[m_CurrentWaypointIndex].ToVector3();
                    return;
                }
            }
        }

        private void CheckVehicleStuckRecovery(InteractableVehicle vehicle)
        {
            if (vehicle == null || PatrolPath == null || PatrolPath.Waypoints.Count == 0) return;

            float now = Time.time;
            if (m_LastDriveProgressTime <= 0f)
            {
                m_LastDriveProgressPos = vehicle.transform.position;
                m_LastDriveProgressTime = now;
                return;
            }

            if (now - m_LastDriveProgressTime < 12f) return;

            Vector3 curPos = vehicle.transform.position;
            float moved = Vector3.Distance(m_LastDriveProgressPos, curPos);
            m_LastDriveProgressPos = curPos;
            m_LastDriveProgressTime = now;

            if (moved < 3.5f && m_CurrentWaypointIndex < PatrolPath.Waypoints.Count)
            {
                Vector3 hop = PatrolPath.Waypoints[m_CurrentWaypointIndex].ToVector3();
                hop.y = RoadNetworkService.SampleRoadGroundY(hop, hop.y + 8f, 36f, vehicle.transform) + ChassisGroundOffset;
                Vector3 lookTarget = m_CurrentWaypointIndex + 1 < PatrolPath.Waypoints.Count
                    ? PatrolPath.Waypoints[m_CurrentWaypointIndex + 1].ToVector3()
                    : hop;
                Vector3 lookDir = lookTarget - (m_CurrentWaypointIndex + 1 < PatrolPath.Waypoints.Count ? hop : curPos);
                lookDir.y = 0f;
                Quaternion rot = lookDir.sqrMagnitude > 0.1f
                    ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                    : vehicle.transform.rotation;

                ReflectionHelper.SyncServerVehicleTransformAndState(vehicle, hop, rot);
                m_InputQueue?.Clear();
                m_DriveState.NextInputTime = 0f;

                if (m_CurrentWaypointIndex + 1 < PatrolPath.Waypoints.Count)
                {
                    m_CurrentWaypointIndex++;
                    m_TargetDestination = PatrolPath.Waypoints[m_CurrentWaypointIndex].ToVector3();
                }
            }
        }

        private void DriveTowards(InteractableVehicle vehicle, Vector3 destination, float speed, float throttle)
        {
            m_DriveDest = destination;
            m_DriveSpeed = GetRegulatedSpeed(speed, true);
            m_DriveThrottle = throttle;
            m_HasDriveCommand = true;
        }

        private void ParkVehicleStill(InteractableVehicle vehicle)
        {
            if (vehicle == null || Player == null) return;
            if (Time.time >= m_NextParkedPacketTime)
            {
                m_NextParkedPacketTime = Time.time + 1.5f;
                Vector3 pos = ReflectionHelper.GetVehicleRealPosition(vehicle);
                BotVehicleKinematics.SendVehicleInputPacket(Player, m_InputQueue, m_DriveState, vehicle, pos, vehicle.transform.rotation, 0f, 0f, 0f, forceImmediate: true);
            }
        }

        private void StopDrivingImmediately(InteractableVehicle vehicle)
        {
            m_HasDriveCommand = false;
            if (vehicle == null || Player == null) return;
            BotVehicleKinematics.StopDrivingImmediately(Player, m_InputQueue, m_DriveState, vehicle);
        }

        private void UpdateVehicleTurretGunner(InteractableVehicle vehicle, Passenger passenger)
        {
            if (passenger == null || passenger.turret == null) return;

            // Target Player, Rival Bot, or Zombie
            Vector3 targetEyePos = Vector3.zero;
            bool hasValidTarget = false;

            if (TargetPlayer != null && !TargetPlayer.life.isDead)
            {
                targetEyePos = TargetPlayer.transform.position + Vector3.up * 1.4f;
                hasValidTarget = true;
            }
            else if (TargetZombie != null && !TargetZombie.isDead)
            {
                targetEyePos = TargetZombie.transform.position + Vector3.up * 1.4f;
                hasValidTarget = true;
            }

            if (!hasValidTarget)
            {
                return;
            }

            Vector3 origin = passenger.turretAim != null ? passenger.turretAim.position : passenger.seat.position;
            float turretRange = Profile.AttackRange * (RoleDefinition != null && RoleDefinition.RangeMultiplier > 0f ? RoleDefinition.RangeMultiplier : 1f) * 1.5f;
            if ((targetEyePos - origin).sqrMagnitude > turretRange * turretRange)
            {
                return;
            }

            // Aim Turret
            Vector3 aimDir = (targetEyePos - origin).normalized;
            Quaternion lookRot = Quaternion.LookRotation(aimDir, Vector3.up);
            if (passenger.turretAim != null)
            {
                passenger.turretAim.rotation = lookRot;
            }
            if (passenger.turretYaw != null)
            {
                passenger.turretYaw.rotation = Quaternion.Euler(0f, lookRot.eulerAngles.y, 0f);
            }

            // Fire Turret on cooldown
            if (Time.time >= m_NextAttackTime)
            {
                ComputeCombatModifiers(out float accuracy, out float damage, out float cooldown);
                m_NextAttackTime = Time.time + cooldown;

                if (!HasLineOfSight(targetEyePos))
                {
                    return;
                }

                if (m_CachedTurretItemId != passenger.turret.itemID)
                {
                    m_CachedTurretItemId = passenger.turret.itemID;
                    m_CachedTurretGunAsset = Assets.find(EAssetType.ITEM, m_CachedTurretItemId) as ItemGunAsset;
                }

                Vector3 fireDir = ResolveShotDirection(origin, aimDir, accuracy, Mathf.Max(1.0f, Profile.MissSpreadDegrees), false, out bool isHit, out _);

#pragma warning disable CS0612, CS0618
                if (m_CachedTurretGunAsset != null && m_CachedTurretGunAsset.muzzle != 0 && passenger.turretAim != null)
                {
                    EffectManager.sendEffect(m_CachedTurretGunAsset.muzzle, 64f, passenger.turretAim.position);
                }
#pragma warning restore CS0612, CS0618

                if (isHit)
                {
                    if (TargetPlayer != null)
                    {
                        BotDamageHelper.DamageTargetWithTurret(Player, TargetPlayer, damage, fireDir, Profile.HeadshotChancePercent);
                    }
                    else if (TargetZombie != null)
                    {
                        BotDamageHelper.DamageZombieWithTurret(TargetZombie, damage, fireDir);
                    }
                }
            }
        }

        private void UpdateVehiclePassenger(InteractableVehicle vehicle)
        {
            // If vehicle is destroyed or on fire, bail out
            if (vehicle.isExploded || (vehicle.usesHealth && vehicle.health < (vehicle.asset.health * Profile.VehicleBailHealthPercentage)))
            {
                BailFromVehicle();
                return;
            }

            if (Profile.CanShootFromVehicle && Type != BotType.Passive && Type != BotType.Dummy)
            {
                UpdateMountedShooter(vehicle);
            }
        }

        private void UpdateMountedShooter(InteractableVehicle vehicle)
        {
            Vector3 origin = vehicle.transform.position + Vector3.up * 2.1f;
            Vector3 targetPos;
            bool isPlayerTarget = false;

            if (TargetPlayer != null && !TargetPlayer.life.isDead)
            {
                targetPos = TargetPlayer.transform.position + Vector3.up * 1.35f;
                isPlayerTarget = true;
            }
            else if (TargetZombie != null && !TargetZombie.isDead)
            {
                targetPos = TargetZombie.transform.position + Vector3.up * 1.3f;
            }
            else
            {
                return;
            }

            float range = Profile.AttackRange;
            if (RoleDefinition != null && RoleDefinition.RangeMultiplier > 0f)
            {
                range *= RoleDefinition.RangeMultiplier;
            }

            float sqr = (targetPos - origin).sqrMagnitude;
            if (sqr > range * range) return;

            if (Time.time < m_NextAttackTime) return;

            ComputeCombatModifiers(out float accuracy, out float damage, out float cooldown);
            m_NextAttackTime = Time.time + cooldown;

            if (!HasLineOfSight(targetPos)) return;

            Vector3 aimDir = (targetPos - origin).normalized;
            Vector3 fireDir = ResolveShotDirection(origin, aimDir, accuracy, Mathf.Max(1.5f, Profile.MissSpreadDegrees), false, out bool isHit, out _);

            PlayWeaponFireEffects();
            if (isHit)
            {
                if (isPlayerTarget)
                {
                    BotDamageHelper.DamageTarget(Player, TargetPlayer, damage, fireDir, Profile.HeadshotChancePercent, EDeathCause.GUN);
                }
                else if (TargetZombie != null)
                {
                    var param = new DamageZombieParameters(TargetZombie, fireDir, damage)
                    {
                        limb = ELimb.SKULL,
                        times = 1f,
                        respectArmor = true
                    };
                    DamageTool.damageZombie(param, out _, out _);
                }
            }
        }

        public void BailFromVehicle()
        {
            m_NextAutoBoardTime = Time.time + 8.0f;
            m_HasDriveCommand = false;
            if (Player == null) return;

            var vehicle = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);
            int seatIndex = 0;
            if (vehicle != null && vehicle.findPlayerSeat(Player, out byte seat))
            {
                seatIndex = seat;
                if (seat == 0)
                {
                    StopDrivingImmediately(vehicle);
                }
                VehicleManager.forceRemovePlayer(vehicle, Player.channel.owner.playerID.steamID);
            }

            ResetFootStateForDismount(vehicle, seatIndex);
        }

        private void ResetFootStateForDismount(InteractableVehicle exitedVehicle = null, int seatIndex = 0)
        {
            m_InputQueue?.Clear();
            m_DriveState.NextInputTime = 0f;
            m_FootState.ResetForDismount(transform.position, Time.time);

            if (Player == null || m_IsDead) return;
            if (Player.movement != null) Player.movement.pluginSpeedMultiplier = 1f;

            if (exitedVehicle != null && Player.movement != null && Player.movement.getVehicle() == null &&
                BotVehicleKinematics.NeedsDismountRelocation(transform.position, exitedVehicle))
            {
                BotVehicleKinematics.GetPerimeterDismountPose(exitedVehicle, seatIndex, out Vector3 safePos, out float safeYaw);
                Player.teleportToLocationUnsafe(safePos, safeYaw);
            }

            m_FootState.LastFootProgressPos = transform.position;
            m_FootState.LastFootProgressCheckTime = Time.time;

            SetStanceIfNeeded(EPlayerStance.STAND);
            if (ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle) == null)
            {
                EnsureWeaponEquipped();
            }
        }

        public static void GetPerimeterDismountPose(InteractableVehicle vehicle, int slotIndex, out Vector3 worldPos, out float yaw)
        {
            BotVehicleKinematics.GetPerimeterDismountPose(vehicle, slotIndex, out worldPos, out yaw);
        }

        public static void BailAllBotsFromVehicle(InteractableVehicle vehicle)
        {
            if (vehicle == null || vehicle.passengers == null) return;

            var manager = VortixBotsPlugin.Instance?.BotManager;
            for (byte i = 0; i < vehicle.passengers.Length; i++)
            {
                var p = vehicle.passengers[i];
                if (p?.player?.player != null)
                {
                    BotAIController bot = null;
                    if (manager != null)
                    {
                        manager.TryGetBot(p.player.player, out bot);
                    }
                    else
                    {
                        bot = p.player.player.GetComponent<BotAIController>();
                    }

                    if (bot != null)
                    {
                        bot.BailFromVehicle();
                    }
                }
            }
        }

        #endregion

        #region Scripted Missions, Waypoint Actions & Transitions

        public void StartMission(BotMission mission)
        {
            if (mission == null || mission.Stages.Count == 0) return;
            ActiveMission = mission;
            CurrentMissionStageIndex = 0;
            InitializeMissionStage(mission.Stages[0]);
        }

        public void AdvanceMissionStage()
        {
            if (ActiveMission == null) return;

            CurrentMissionStageIndex++;
            if (CurrentMissionStageIndex >= ActiveMission.Stages.Count)
            {
                if (ActiveMission.LoopMission)
                {
                    CurrentMissionStageIndex = 0;
                }
                else
                {
                    ActiveMission = null;
                    return;
                }
            }

            var nextStage = ActiveMission.Stages[CurrentMissionStageIndex];
            InitializeMissionStage(nextStage);
        }

        private void InitializeMissionStage(MissionStage stage)
        {
            if (stage == null) return;

            var manager = VortixBotsPlugin.Instance?.BotManager;
            VortixBotsAPI.FireOnMissionStageChanged(this, stage);

            m_CurrentSpeedOverride = stage.Speed > 0 ? stage.Speed : 0f;

            switch (stage.StageType)
            {
                case MissionStageType.WalkPath:
                {
                    BailFromVehicle();
                    if (!string.IsNullOrEmpty(stage.PathName) && manager != null)
                    {
                        var path = manager.GetPatrolPath(stage.PathName);
                        if (path != null) SetPatrolPath(path);
                    }
                    State = EBotState.Patrol;
                    break;
                }

                case MissionStageType.BoardVehicle:
                {
                    var curVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);
                    if (curVeh == null)
                    {
                        InteractableVehicle targetVeh = null;
                        if (stage.VehicleId > 0)
                        {
                            targetVeh = SpawnAndSnapVehicle(stage.VehicleId, transform.position + Vector3.up * 0.8f, transform.rotation, $"Mission:{stage.Name}");
                        }
                        else
                        {
                            lock (s_NearbyVehiclesBuffer)
                            {
                                s_NearbyVehiclesBuffer.Clear();
                                VehicleManager.getVehiclesInRadius(transform.position, 25f * 25f, s_NearbyVehiclesBuffer);
                                targetVeh = FindClosestVehicle(transform.position, s_NearbyVehiclesBuffer);
                            }
                        }

                        if (targetVeh != null)
                        {
                            BotEquipmentHelper.TrySafeBoardVehicle(Player, targetVeh);
                        }
                    }

                    if (stage.WaitDurationSeconds > 0)
                    {
                        m_IdleWaitTimer = Time.time + stage.WaitDurationSeconds;
                        State = EBotState.Idle;
                    }
                    else
                    {
                        AdvanceMissionStage();
                    }
                    break;
                }

                case MissionStageType.DrivePath:
                {
                    if (!string.IsNullOrEmpty(stage.PathName) && manager != null)
                    {
                        var path = manager.GetPatrolPath(stage.PathName);
                        if (path != null) SetPatrolPath(path);
                    }
                    State = EBotState.Patrol;
                    break;
                }

                case MissionStageType.DismountVehicle:
                {
                    var curVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);
                    if (curVeh != null)
                    {
                        BailAllBotsFromVehicle(curVeh);
                    }

                    if (stage.WaitDurationSeconds > 0)
                    {
                        m_IdleWaitTimer = Time.time + stage.WaitDurationSeconds;
                        State = EBotState.Idle;
                    }
                    else
                    {
                        AdvanceMissionStage();
                    }
                    break;
                }

                case MissionStageType.DismountPassengersOnly:
                {
                    var curVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);
                    if (curVeh != null && manager != null)
                    {
                        manager.ExecuteSquadDismount(curVeh, false, stage.PathName);
                    }
                    AdvanceMissionStage();
                    break;
                }

                case MissionStageType.WaitAtCheckpoint:
                {
                    m_IdleWaitTimer = Time.time + (stage.WaitDurationSeconds > 0 ? stage.WaitDurationSeconds : 3f);
                    State = EBotState.Idle;
                    break;
                }

                case MissionStageType.Despawn:
                {
                    manager?.DespawnBot(BotId != 0UL ? BotId : (Player != null && Player.channel != null && Player.channel.owner != null && !(Player.channel.owner.playerID is null) ? Player.channel.owner.playerID.steamID.m_SteamID : 0UL));
                    break;
                }
            }
        }

        private bool ExecuteWaypointAction(PatrolWaypoint wp)
        {
            if (wp == null) return false;

            VortixBotsAPI.FireOnWaypointActionExecuted(this, wp);
            bool switchedPath = false;

            switch (wp.Action)
            {
                case WaypointActionType.EnterVehicle:
                {
                    var curVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);
                    if (curVeh == null)
                    {
                        var manager = VortixBotsPlugin.Instance?.BotManager;
                        float searchRadius = wp.ActionValue > 0 ? wp.ActionValue : 30f;
                        InteractableVehicle targetVeh = null;

                        lock (s_NearbyVehiclesBuffer)
                        {
                            s_NearbyVehiclesBuffer.Clear();
                            VehicleManager.getVehiclesInRadius(transform.position, searchRadius * searchRadius, s_NearbyVehiclesBuffer);
                            targetVeh = FindClosestVehicle(transform.position, s_NearbyVehiclesBuffer);
                        }

                        if (targetVeh == null && wp.VehicleId > 0)
                        {
                            targetVeh = SpawnAndSnapVehicle(wp.VehicleId, transform.position + Vector3.up * 0.8f, transform.rotation, $"WaypointEnter:{wp.VehicleId}");
                        }

                        if (targetVeh != null && BotEquipmentHelper.TrySafeBoardVehicle(Player, targetVeh))
                        {
                            if (!string.IsNullOrEmpty(wp.TargetParameter) && manager != null)
                            {
                                var nextPath = manager.GetPatrolPath(wp.TargetParameter);
                                if (nextPath != null)
                                {
                                    SetPatrolPath(nextPath);
                                    switchedPath = true;
                                }
                            }
                        }
                    }
                    break;
                }

                case WaypointActionType.ExitVehicle:
                {
                    var curVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);
                    if (curVeh != null)
                    {
                        BailAllBotsFromVehicle(curVeh);
                        if (!string.IsNullOrEmpty(wp.TargetParameter))
                        {
                            var manager = VortixBotsPlugin.Instance?.BotManager;
                            var nextPath = manager?.GetPatrolPath(wp.TargetParameter);
                            if (nextPath != null)
                            {
                                SetPatrolPath(nextPath);
                                switchedPath = true;
                            }
                        }
                    }
                    break;
                }

                case WaypointActionType.DismountPassengersOnly:
                {
                    var curVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);
                    if (curVeh != null)
                    {
                        var manager = VortixBotsPlugin.Instance?.BotManager;
                        manager?.ExecuteSquadDismount(curVeh, false, wp.TargetParameter);
                    }
                    break;
                }

                case WaypointActionType.Wait:
                {
                    float waitSec = wp.ActionValue > 0 ? wp.ActionValue : 4f;
                    m_IdleWaitTimer = Time.time + waitSec;
                    State = EBotState.Idle;
                    break;
                }

                case WaypointActionType.SwitchPath:
                {
                    if (!string.IsNullOrEmpty(wp.TargetParameter))
                    {
                        var manager = VortixBotsPlugin.Instance?.BotManager;
                        var nextPath = manager?.GetPatrolPath(wp.TargetParameter);
                        if (nextPath != null)
                        {
                            SetPatrolPath(nextPath);
                            switchedPath = true;
                        }
                    }
                    break;
                }

                case WaypointActionType.SetSpeed:
                {
                    if (wp.ActionValue > 0)
                    {
                        m_CurrentSpeedOverride = wp.ActionValue;
                    }
                    break;
                }
            }

            return switchedPath;
        }

        private void CheckTransitionZones()
        {
            var zones = VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.SpawnZones;
            if (zones == null || zones.Count == 0)
            {
                if (m_ActiveTransitionZone != null)
                {
                    if (m_ActiveTransitionZone.ZoneType == SpawnZoneType.SpeedZone)
                    {
                        m_CurrentSpeedOverride = 0f;
                    }
                    m_ActiveTransitionZone = null;
                }
                return;
            }

            var curVeh = Player != null && Player.movement != null ? Player.movement.getVehicle() : null;
            var myPos = curVeh != null ? curVeh.transform.position : transform.position;

            BotSpawnZone foundZone = null;
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                if (z.ZoneType == SpawnZoneType.Spawn) continue;

                float distSqr = (myPos - z.Center.ToVector3()).sqrMagnitude;
                if (distSqr <= (z.Radius * z.Radius))
                {
                    foundZone = z;
                    break;
                }
            }

            if (foundZone != m_ActiveTransitionZone)
            {
                if (m_ActiveTransitionZone != null && m_ActiveTransitionZone.ZoneType == SpawnZoneType.SpeedZone)
                {
                    m_CurrentSpeedOverride = 0f;
                }

                m_ActiveTransitionZone = foundZone;

                if (foundZone != null)
                {
                    HandleZoneTransition(foundZone);
                }
            }
        }

        private void HandleZoneTransition(BotSpawnZone zone)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            var curVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);

            switch (zone.ZoneType)
            {
                case SpawnZoneType.VehicleMount:
                {
                    if (curVeh == null)
                    {
                        InteractableVehicle targetVeh = null;
                        lock (s_NearbyVehiclesBuffer)
                        {
                            s_NearbyVehiclesBuffer.Clear();
                            VehicleManager.getVehiclesInRadius(zone.Center.ToVector3(), zone.Radius * zone.Radius, s_NearbyVehiclesBuffer);
                            targetVeh = FindClosestVehicle(zone.Center.ToVector3(), s_NearbyVehiclesBuffer);
                        }

                        if (targetVeh == null && zone.TargetVehicleId > 0)
                        {
                            Vector3 zPos = zone.Center.ToVector3();
                            targetVeh = SpawnAndSnapVehicle(zone.TargetVehicleId, zPos + Vector3.up * 0.8f, transform.rotation, $"ZoneMount:{zone.Name}");
                        }

                        if (targetVeh != null && BotEquipmentHelper.TrySafeBoardVehicle(Player, targetVeh))
                        {
                            if (!string.IsNullOrEmpty(zone.TargetPathName) && manager != null)
                            {
                                var nextPath = manager.GetPatrolPath(zone.TargetPathName);
                                if (nextPath != null)
                                {
                                    SetPatrolPath(nextPath);
                                }
                            }
                        }
                    }
                    break;
                }

                case SpawnZoneType.VehicleDismount:
                {
                    if (curVeh != null)
                    {
                        BailAllBotsFromVehicle(curVeh);
                        if (!string.IsNullOrEmpty(zone.TargetPathName) && manager != null)
                        {
                            var nextPath = manager.GetPatrolPath(zone.TargetPathName);
                            if (nextPath != null)
                            {
                                SetPatrolPath(nextPath);
                            }
                        }
                    }
                    break;
                }

                case SpawnZoneType.SpeedZone:
                {
                    if (zone.ZoneSpeed > 0)
                    {
                        m_CurrentSpeedOverride = zone.ZoneSpeed;
                    }
                    break;
                }
            }
        }

        private InteractableVehicle SpawnAndSnapVehicle(ushort vehicleId, Vector3 spawnPos, Quaternion rot, string trackingTag)
        {
            if (vehicleId == 0) return null;
            var vehicle = VehicleManager.spawnVehicleV2(vehicleId, spawnPos, rot);
            if (vehicle == null) return null;

            float offset = ReflectionHelper.ComputeChassisGroundOffset(vehicle);
            Vector3 groundPos = spawnPos;
            groundPos.y = RoadNetworkService.SampleRoadGroundY(spawnPos, spawnPos.y + 8f, 36f, vehicle.transform) + offset;
            ReflectionHelper.SyncServerVehicleTransformAndState(vehicle, groundPos, rot);
            ChassisGroundOffset = offset;
            m_ChassisOffsetVehicleId = vehicle.instanceID;
            SpawnedVehicle = vehicle;
            VortixBotsPlugin.Instance?.BotManager?.RegisterTransientVehicle(vehicle, trackingTag);
            return vehicle;
        }

        private void CheckProximityAutoBoarding()
        {
            if (Time.time < m_NextAutoBoardTime) return;
            m_NextAutoBoardTime = Time.time + 1.5f;

            float maxDist = Profile.AutoEnterVehicleDistance;
            lock (s_NearbyVehiclesBuffer)
            {
                s_NearbyVehiclesBuffer.Clear();
                VehicleManager.getVehiclesInRadius(transform.position, maxDist * maxDist, s_NearbyVehiclesBuffer);

                for (int i = 0; i < s_NearbyVehiclesBuffer.Count; i++)
                {
                    var v = s_NearbyVehiclesBuffer[i];
                    if (v != null && BotEquipmentHelper.TrySafeBoardVehicle(Player, v))
                    {
                        break;
                    }
                }
            }
        }

        #endregion

        #region Squad & Formations

        public void AddSquadMember(BotAIController member)
        {
            if (member == null || member == this || SquadMembers.Contains(member)) return;
            member.SquadLeader = this;
            SquadMembers.Add(member);
        }

        public void RemoveSquadMember(BotAIController member)
        {
            if (member == null) return;
            SquadMembers.Remove(member);
            if (member.SquadLeader == this)
            {
                member.SquadLeader = null;
            }
        }

        public void DisbandSquad()
        {
            for (int i = 0; i < SquadMembers.Count; i++)
            {
                if (SquadMembers[i] != null)
                {
                    SquadMembers[i].SquadLeader = null;
                }
            }
            SquadMembers.Clear();
            SquadLeader = null;
        }

        public void PromoteNextSquadLeader()
        {
            if (SquadLeader != null && SquadLeader != this)
            {
                SquadLeader.PromoteNextSquadLeader();
                return;
            }

            BotAIController newLeader = null;
            for (int i = 0; i < SquadMembers.Count; i++)
            {
                var candidate = SquadMembers[i];
                if (candidate != null && candidate.IsEntityAlive)
                {
                    newLeader = candidate;
                    break;
                }
            }

            if (newLeader != null)
            {
                newLeader.SquadLeader = null;
                newLeader.Formation = this.Formation;
                newLeader.FormationSpacing = this.FormationSpacing;
                if (this.PatrolPath != null)
                {
                    newLeader.SetPatrolPath(this.PatrolPath);
                }

                for (int i = 0; i < SquadMembers.Count; i++)
                {
                    var m = SquadMembers[i];
                    if (m != null && m != newLeader && !m.m_IsDead)
                    {
                        newLeader.AddSquadMember(m);
                    }
                }

                // Recover squad driver seat if the previous leader was driving and newLeader is riding as a passenger
                InteractableVehicle sharedVeh = ReflectionHelper.ResolveEffectiveVehicle(newLeader.Player, newLeader.SpawnedVehicle);
                if (sharedVeh != null && !sharedVeh.isDead && !sharedVeh.isExploded &&
                    sharedVeh.passengers != null && sharedVeh.passengers.Length > 0 &&
                    (sharedVeh.passengers[0] == null || sharedVeh.passengers[0].player == null) &&
                    newLeader.Player != null && newLeader.Player.channel != null && newLeader.Player.channel.owner != null &&
                    !(newLeader.Player.channel.owner.playerID is null))
                {
                    VehicleManager.forceRemovePlayer(sharedVeh, newLeader.Player.channel.owner.playerID.steamID);
                    BotEquipmentHelper.TrySafeBoardVehicle(newLeader.Player, sharedVeh);
                }
            }

            SquadMembers.Clear();
        }

        public static Vector2 CalculateFormationOffset(SquadFormation formation, int memberIndex, float spacing)
        {
            if (spacing <= 0f) spacing = 3.5f;

            switch (formation)
            {
                case SquadFormation.Line:
                {
                    int tier = (memberIndex / 2) + 1;
                    float side = (memberIndex % 2 == 0) ? -1f : 1f;
                    return new Vector2(side * tier * spacing, 0f);
                }

                case SquadFormation.Column:
                {
                    return new Vector2(0f, -(memberIndex + 1) * spacing);
                }

                case SquadFormation.Diamond:
                {
                    switch (memberIndex)
                    {
                        case 0: return new Vector2(-spacing, -spacing);
                        case 1: return new Vector2(spacing, -spacing);
                        case 2: return new Vector2(0f, -spacing * 2f);
                        case 3: return new Vector2(0f, -spacing);
                        default:
                            int extraTier = ((memberIndex - 4) / 2) + 1;
                            float extraSide = ((memberIndex - 4) % 2 == 0) ? -1f : 1f;
                            return new Vector2(extraSide * extraTier * spacing, -spacing * (2f + extraTier));
                    }
                }

                case SquadFormation.EchelonLeft:
                {
                    float dist = (memberIndex + 1) * spacing;
                    return new Vector2(-dist, -dist);
                }

                case SquadFormation.EchelonRight:
                {
                    float dist = (memberIndex + 1) * spacing;
                    return new Vector2(dist, -dist);
                }

                case SquadFormation.Wedge:
                default:
                {
                    int tier = (memberIndex / 2) + 1;
                    float side = (memberIndex % 2 == 0) ? -1f : 1f;
                    return new Vector2(side * tier * spacing, -tier * spacing);
                }
            }
        }

        public Vector3 GetSquadMemberFormationPosition(int memberIndex)
        {
            var forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            else forward.Normalize();

            var right = transform.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            else right.Normalize();

            var offset = CalculateFormationOffset(Formation, memberIndex, FormationSpacing);
            var pos = transform.position + (right * offset.x) + (forward * offset.y);

            // Road & terrain ground snap
            pos.y = RoadNetworkService.SampleRoadGroundY(pos, transform.position.y + 6f, 24f);

            return pos;
        }

        private bool HandleSquadMemberUpdate()
        {
            // 1. Check if Squad Leader is dead or missing
            if (SquadLeader == null || !SquadLeader.IsEntityAlive)
            {
                PromoteNextSquadLeader();
                return false;
            }

            // 2. Check if Leader is in a vehicle
            if (!IsAnimalBot && !SquadLeader.IsAnimalBot)
            {
                var leaderVeh = ReflectionHelper.ResolveEffectiveVehicle(SquadLeader.Player, SquadLeader.SpawnedVehicle);
                var myVeh = ReflectionHelper.ResolveEffectiveVehicle(Player, SpawnedVehicle);

                if (leaderVeh != null && myVeh == null)
                {
                    float distToVehSqr = (transform.position - leaderVeh.transform.position).sqrMagnitude;
                    if (distToVehSqr <= 36f)
                    {
                        if (BotEquipmentHelper.TrySafeBoardVehicle(Player, leaderVeh))
                        {
                            m_FootState.HasFootMoveIntent = false;
                            return true;
                        }

                        SetStationaryLookIntent(Player.look != null ? Player.look.yaw : m_FootState.CurrentFootYaw, 90f, snapYaw: false);

                        // Vehicle full or unavailable: allow combat if engaged, otherwise stand ready nearby.
                        if (TargetPlayer != null || TargetZombie != null)
                        {
                            return false;
                        }
                    }
                    else
                    {
                        SetStanceIfNeeded(EPlayerStance.SPRINT);
                        MoveTowards(leaderVeh.transform.position, Profile.RunSpeed * 1.3f, true);
                    }
                    return true;
                }
                else if (leaderVeh == null && myVeh != null)
                {
                    BailFromVehicle();
                }
            }

            // 3. Squad Target Sharing:
            if (TargetPlayer == null && TargetZombie == null)
            {
                if (SquadLeader.TargetPlayer != null && !SquadLeader.TargetPlayer.life.isDead)
                {
                    SetTargetPlayer(SquadLeader.TargetPlayer);
                    return false;
                }
                else if (SquadLeader.TargetZombie != null && !SquadLeader.TargetZombie.isDead)
                {
                    SetTargetZombie(SquadLeader.TargetZombie);
                    return false;
                }
            }

            // In combat: let state machine handle Chase/Attack
            if (TargetPlayer != null || TargetZombie != null)
            {
                return false;
            }

            // 4. Out of Combat: Move in Formation (slot raycast throttled to 10Hz)
            if (Time.time >= m_NextFormationSlotUpdateTime || m_CachedFormationSlot == Vector3.zero)
            {
                int memberIndex = SquadLeader.SquadMembers.IndexOf(this);
                if (memberIndex < 0)
                {
                    SquadLeader.AddSquadMember(this);
                    memberIndex = SquadLeader.SquadMembers.IndexOf(this);
                }

                m_CachedFormationSlot = SquadLeader.GetSquadMemberFormationPosition(memberIndex);
                m_NextFormationSlotUpdateTime = Time.time + 0.1f;
            }

            Vector3 formationSlot = m_CachedFormationSlot;
            var toSlot = formationSlot - transform.position;
            toSlot.y = 0;
            float distToSlotSqr = toSlot.sqrMagnitude;

            var leaderStance = SquadLeader.Player != null && SquadLeader.Player.stance != null
                ? SquadLeader.Player.stance.stance
                : EPlayerStance.STAND;

            if (distToSlotSqr > 2.25f)
            {
                if (distToSlotSqr > 64f)
                {
                    SetStanceIfNeeded(EPlayerStance.SPRINT);
                    MoveTowards(formationSlot, Profile.RunSpeed * 1.35f, true);
                }
                else if (distToSlotSqr > 16f)
                {
                    SetStanceIfNeeded(EPlayerStance.SPRINT);
                    MoveTowards(formationSlot, Profile.RunSpeed, true);
                }
                else
                {
                    SetStanceIfNeeded(leaderStance == EPlayerStance.CROUCH ? EPlayerStance.CROUCH : EPlayerStance.STAND);
                    MoveTowards(formationSlot, Profile.WalkSpeed, false);
                }
            }
            else
            {
                SetStanceIfNeeded(leaderStance);
                AimAt(transform.position + SquadLeader.transform.forward * 15f);
                float statYaw = Player != null && Player.look != null ? Player.look.yaw : m_AnimalMoveState.CurrentYaw;
                SetStationaryLookIntent(statYaw, 90f, snapYaw: false);
            }

            return true;
        }

        private void CheckMedicHealing()
        {
            if (RoleDefinition == null || !RoleDefinition.CanHealSquadMembers || Time.time < m_NextHealTime) return;

            // Find an injured squad member or leader within 12 meters
            BotAIController patient = null;
            float lowestHealth = 80f;

            if (SquadLeader != null && SquadLeader.IsEntityAlive && SquadLeader.HealthPercent < lowestHealth)
            {
                float distSqr = (SquadLeader.transform.position - transform.position).sqrMagnitude;
                if (distSqr <= 144f) // 12m
                {
                    patient = SquadLeader;
                    lowestHealth = SquadLeader.HealthPercent;
                }
            }

            var squadList = SquadLeader != null ? SquadLeader.SquadMembers : SquadMembers;
            for (int i = 0; i < squadList.Count; i++)
            {
                var m = squadList[i];
                if (m != null && m != this && m.IsEntityAlive && m.HealthPercent < lowestHealth)
                {
                    float distSqr = (m.transform.position - transform.position).sqrMagnitude;
                    if (distSqr <= 144f)
                    {
                        patient = m;
                        lowestHealth = m.HealthPercent;
                    }
                }
            }

            if (patient != null && patient.IsEntityAlive)
            {
                m_NextHealTime = Time.time + RoleDefinition.HealCooldownSeconds;
                patient.HealBot(RoleDefinition.HealAmount);
                if (Player != null && Player.animator != null)
                {
                    Player.animator.sendGesture(EPlayerGesture.POINT, true);
                }
#pragma warning disable CS0612, CS0618
                EffectManager.sendEffect(11, 24f, patient.transform.position);
#pragma warning restore CS0612, CS0618
                BroadcastCallout($"Medic applying field dressing to {patient.Profile.Name} (+{RoleDefinition.HealAmount} HP)!", Color.green);
            }
        }

        #endregion
    }
}
