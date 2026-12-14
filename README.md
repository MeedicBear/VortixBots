# VortixBots - Dynamic AI Bots for Unturned (RocketMod)

**VortixBots** is an advanced, high-performance RocketMod plugin that introduces intelligent, fully dynamic NPC and enemy bots to Unturned. Spanning everything from single patrol guards to coordinated 5-man fire teams and vehicle convoys, VortixBots provides server owners with full control over PvE gameplay, tactical combat encounters, and world ambiance.

---

## Overview & Key Capabilities

- **Intelligent Archetypes**: Hostile raiders, neutral law enforcement/guards, passive civilians, and target practice dummies.
- **Autonomous Vehicle Operations**: Bots can board, pilot, navigate roads, fire mounted vehicle turrets, ram targets, or deploy troops via APC dropship drops.
- **5-Man Tactical Fire Teams**: Spawn full combat squads with designated roles (Pointman/Leader, Rifleman, Support Gunner, Marksman, Combat Medic) moving in synchronized military formations (`Wedge`, `Line`, `Column`, `Diamond`, `EchelonLeft`, `EchelonRight`).
- **Dynamic Appearance & Loadouts**: Every bot randomizes faces, hair, beards, and skin tones alongside weighted weapon and clothing pools to avoid "clone" squads.
- **Faction Warfare & Zombie Aggro**: Assign bots to factions (`Bandits`, `Military`, `Civilians`) to trigger turf wars, skirmishes, and perimeter defense against zombie hordes.
- **Combat Medic Field Care**: Medics actively detect wounded squadmates and administer medical aid with bandage particle effects and callouts.
- **Battlefield Succession**: If a squad leader falls in combat, the next senior member takes point and seamlessly resumes command.
- **Global Speed Regulation**: Establish central speed zones with customizable foot and vehicle speed limits.
- **Multi-Stage Scripted Missions**: Program complex missions that chain walking, vehicle mounting, highway driving, dismounting, and tactical perimeter holds.
- **Restart & Crash Persistence**: Keep bots, positions, vehicle assignments, and custom respawn timers alive across server restarts with OneLife or auto-respawning modes.
- **Shared `VortixBotCore` AI Architecture**: Shares road-graph pathfinding, foot locomotion, vehicle kinematics, virtual HP, combat LOS/accuracy, and lifecycle coordination with the **Convoys+** plugin suite.
- **Optional Animal-Backed Bots (`BotEntityType.Animal`)**: Zero player-slot footprint (`Provider.clients` untouched, pooled via Unturned's `AnimalManager`), supporting smart hybrid combat (melee lunge when `AttackRange <= 4.5m`, ranged hitscan + optional `AnimalAttackEffectId` when `AttackRange > 4.5m`), patrol paths, leashing, faction warfare, zombie aggro, and automatic fallback to `Player` bots whenever vehicles are used.
- **Modular JSON Configuration**: Live hot-reloading with `/bot reload`—zero server restarts required.

---

## Commands & Permissions

All commands use the base command `/bot` (aliases: `/bots`, `/vbot`) and require the RocketMod permission:
```xml
<Permission Cooldown="0">vortixbots.admin</Permission>
```

### Command Reference Table

| Command | Syntax / Usage | Description |
|---|---|---|
| `/bot spawn` | `/bot spawn <profile> [type] [player\|animal\|animal:<id>] [path] [veh:<id>] [onelife\|respawn] [45s\|respawn:45] [role:<role>] [temp\|persist]` | Spawns a `Player` or zero-slot `Animal` bot with archetype, patrol path, vehicle ID, respawn timer, role, and persistence options. |
| `/bot fireteam` | `/bot fireteam <profile> [formation] [path] [temp\|persist] [spacing:<meters>]` | Spawns a coordinated 5-bot fire team (Leader, Rifleman, Support, Marksman, Medic) in formation. |
| `/bot formation` | `/bot formation <leaderBotId> <wedge\|line\|column\|diamond\|echelonleft\|echelonright> [spacing]` | Adjusts the active tactical formation and spacing of an existing squad in real time. |
| `/bot squad` | `/bot squad <link\|disband\|status\|roles\|mount> [parameters]` | Links bots into squads, disbands units, inspects roster telemetry, or spawns APC troop dropships. |
| `/bot speedzone` | `/bot speedzone <status \| set <radius> <vehSpeed> [footSpeed] \| clear>` | Configures, inspects, or disables the central Global Speed Zone. |
| `/bot drive` | `/bot drive <botId> <vehicleId>` | Spawns a vehicle at the bot's location and places them directly into the driver's seat. |
| `/bot bail` | `/bot bail <botId>` | Forces a bot (and its vehicle crew) to immediately dismount from their vehicle. |
| `/bot enter` | `/bot enter <botId> [radius]` | Orders a bot on foot to search for and enter the nearest vehicle within range (default 25m). |
| `/bot path add` | `/bot path <name> add [enter\|exit\|dropship\|wait:<sec>\|switch:<path>\|speed:<val>\|veh:<id>]` | Adds a waypoint at your position with an optional action tag (e.g., board car, dismount, wait). |
| `/bot path clear` | `/bot path <name> clear` | Clears all waypoints from the specified patrol path. |
| `/bot zone add` | `/bot zone add <name> <profile> <radius> <max> [type]` | Creates an automated respawning zone at your location. |
| `/bot zone transition` | `/bot zone transition <name> <mount\|dismount\|speed> <radius> [targetPath] [vehicleId\|speed]` | Creates a spatial trigger volume that boards, dismounts, or regulates passing bots. |
| `/bot mission` | `/bot mission start <botId> <missionName>` / `/bot mission list` | Starts or reviews multi-stage scripted campaigns from `Missions.json`. |
| `/bot respawn` | `/bot respawn <persistId> <seconds>` | Dynamically adjusts the respawn cooldown for an existing persistent bot. |
| `/bot tp` | `/bot tp <botId\|name>` | Teleports you directly to a bot's position (alias: `/bot goto`). |
| `/bot bring` | `/bot bring <botId\|name>` | Teleports a bot directly in front of you. |
| `/bot freeze` | `/bot freeze [botId\|name\|all]` | Pauses bot AI updates to lock bots in place for hitbox testing and screenshots. |
| `/bot unfreeze` | `/bot unfreeze [botId\|name\|all]` | Resumes frozen bot AI updates. |
| `/bot heal` | `/bot heal [botId\|name\|all] [amount]` | Restores bot health to full or by a specified HP amount. |
| `/bot inspect` | `/bot inspect [botId\|name]` | Displays live telemetry (state, HP, weapon, ammo, miss%, squad, target) by aiming at a bot or providing an ID. |
| `/bot debug` | `/bot debug [on\|off\|global\|chat\|status]` | Toggles live in-game debug chat streaming or global server console diagnostic tracking. |
| `/bot kill` | `/bot kill [steamId \| persistId \| name \| all]` | Despawns targeted bot, bot by ID/name, or all active bots. |
| `/bot clear` | `/bot clear` | Immediately despawns all active bots from the server. |
| `/bot list` | `/bot list [page]` | Displays paged active bots (6 per page), health percentages, roles, positions, and squad structures. |
| `/bot reload` | `/bot reload` | Hot-reloads all JSON configuration files without restarting the server. |

---

## Configuration Details

Configuration files are stored in clean, human-readable JSON format inside the directory:
```
Rocket/Plugins/VortixBots/
```

### 1. `Settings.json` (Global Server Settings)

Controls plugin-wide behaviors, persistence defaults, loot rules, and the Global Speed Zone:

```json
{
  "_ConfigNote": "VortixBots Global Configuration. Edit settings below, then run '/bot reload' in-game.",
  "EnableAutomaticZones": true,
  "EnableDummyDamageTracker": true,
  "EnableProximityCallouts": true,
  "CalloutDistance": 25.0,
  "NightPerceptionMultiplier": 0.5,
  "KeepaliveIntervalSeconds": 10.0,
  "BotSteamIdStart": 76561199000000000,
  "DefaultEntityType": "Player",
  "DefaultAnimalId": 3,
  "DefaultBotsPersistent": true,
  "DefaultBotsOneLife": false,
  "DefaultBotRespawnSeconds": 60.0,
  "EnableBotLootDrops": true,
  "DropEquippedGearOnDeath": false,
  "AllowBotCombatInPvE": true,
  "RespectSafezones": true,
  "MaintainBotVitals": true,
  "SuppressBotJoinMessages": true,
  "AutoCleanupBotVehicles": true,
  "AutoExpandMaxPlayersForBots": true,
  "EnablePvEExplosiveDamage": true,
  "NeutralAggroDurationSeconds": 90.0,
  "ProtectBotVehiclesFromHijack": false,
  "EnableHarmonyIsolation": true,
  "RoadSampleStepMeters": 22.0,
  "InterRoadSnapMeters": 28.0,
  "EnableGlobalSpeedZone": false,
  "GlobalSpeedZoneCenter": {
    "X": 0.0,
    "Y": 0.0,
    "Z": 0.0
  },
  "GlobalSpeedZoneRadius": 100.0,
  "GlobalSpeedZoneVehicleSpeed": 8.0,
  "GlobalSpeedZoneFootSpeed": 3.2,
  "GlobalSpeedMultiplier": 1.0,
  "EnableDebugLogging": false,
  "EnableInGameDebugChat": false
}
```

#### Settings Field Explanations:
- `EnableAutomaticZones`: When `true`, automatically populates bots in zones defined in `SpawnZones.json`.
- `EnableDummyDamageTracker`: When `true`, target dummies report exact damage dealt and auto-heal.
- `EnableProximityCallouts`: Toggles contextual chat callouts (spotting enemies, taking damage, kills).
- `CalloutDistance`: Maximum distance (in meters) for players to hear bot proximity callouts.
- `NightPerceptionMultiplier`: Multiplier for bot detection range during in-game night (e.g., `0.5` reduces sight by 50% unless wearing night vision).
- `DefaultEntityType`: Global default backing entity (`"Player"` or `"Animal"`, default `"Player"`). Can be overridden per profile or with `player` / `animal[:<id>]` in `/bot spawn`.
- `DefaultAnimalId`: Default Unturned Animal asset ID when spawning `Animal` bots without an override (default `3` = Wolf).
- `DefaultBotsPersistent`: When `true`, bots spawned via `/bot spawn` survive server restarts.
- `DefaultBotsOneLife`: When `true`, persistent bots are permanently deleted once eliminated.
- `DefaultBotRespawnSeconds`: Cooldown time before dead persistent bots respawn.
- `EnableBotLootDrops`: If `false`, clears bot inventories on death to prevent item and clothing drops.
- `DropEquippedGearOnDeath`: When `false` (default), strips equipped clothing/weapons on death to prevent gear farming even when loot drops are enabled.
- `AllowBotCombatInPvE`: Allows bots to deal damage and take retaliation on PvE servers when `true`.
- `RespectSafezones`: Prevents bots from attacking players or taking hostile aggro inside safezones when `true`.
- `MaintainBotVitals`: Continuously restores `Player` bot food, water, stamina, and oxygen so bots never starve or suffocate.
- `SuppressBotJoinMessages`: Suppresses connect/disconnect and join log noise for managed bots.
- `AutoCleanupBotVehicles`: Automatically cleans up vehicles spawned for bots when the bot is despawned or killed.
- `AutoExpandMaxPlayersForBots`: Dynamically expands slot headroom when spawning `Player` bots near `maxPlayers`.
- `EnablePvEExplosiveDamage`: Enables bot/player explosive damage parity on PvE servers.
- `NeutralAggroDurationSeconds`: Duration in seconds that `Neutral` bots stay hostile toward an attacker (default `90.0`).
- `ProtectBotVehiclesFromHijack`: Prevents players from stealing seats or entering bot-owned vehicles when `true`.
- `EnableHarmonyIsolation`: Applies Harmony isolation patches so bots don't pollute external player lists, chat join logs, or economy hooks.
- `RoadSampleStepMeters`: Waypoint spacing in meters along A* road-graph routes (default `22.0`).
- `InterRoadSnapMeters`: Maximum snap distance in meters between disconnected road segments (default `28.0`).
- `EnableGlobalSpeedZone`: Enables a speed enforcement perimeter around `GlobalSpeedZoneCenter`.
- `GlobalSpeedZoneVehicleSpeed`: Maximum vehicle driving speed within the speed zone.
- `GlobalSpeedZoneFootSpeed`: Maximum infantry walking/sprinting speed within the speed zone.
- `GlobalSpeedMultiplier`: Global scaling factor applied server-wide to all bot travel speeds.
- `EnableDebugLogging`: When `true`, prints real-time structured combat, state transition, and squad logs to the server console.
- `EnableInGameDebugChat`: When `true`, broadcasts live debug events to all online admins in server chat. Individual admins can also toggle their private chat feed with `/bot debug`.

---

### 2. `Profiles.json` (Archetypes, Loadouts & Squad Roles)

Defines bot archetypes (e.g., Bandit, Guard, Civilian, Dummy), weapon options, clothing pools, combat behaviors, and specialized squad roles.

```json
[
  {
    "Name": "Guard",
    "DefaultType": "Neutral",
    "EntityType": null,
    "AnimalId": 0,
    "AnimalAttackEffectId": 0,
    "MaxHealth": 150.0,
    "WalkSpeed": 3.5,
    "RunSpeed": 6.5,
    "DetectionRange": 40.0,
    "AttackRange": 30.0,
    "AttackDamage": 22.0,
    "AttackCooldownSeconds": 0.6,
    "AimAccuracyPercent": 85.0,
    "MissChancePercent": 15.0,
    "MissSpreadDegrees": 3.5,
    "HeadshotChancePercent": 15.0,
    "LeashDistance": 60.0,
    "OneLife": false,
    "RespawnIntervalSeconds": 90.0,
    "DropLoot": true,
    "VehicleId": 0,
    "VehicleSpeed": 14.0,
    "VehicleBehavior": "DismountAndEngage",
    "CanUseVehicleTurret": true,
    "CanShootFromVehicle": true,
    "VehicleBailHealthPercentage": 0.25,
    "VehicleRamDamage": 60.0,
    "VehicleArrivalDistance": 7.0,
    "AutoEnterNearbyVehicles": false,
    "AutoEnterVehicleDistance": 4.5,
    "DismountAtEndOfPath": true,
    "DefaultMissionName": null,
    "DefaultFormation": "Wedge",
    "DefaultFormationSpacing": 3.5,
    "Faction": "Military",
    "HostileFactions": [ "Bandits" ],
    "TargetZombies": true,
    "CheckReputation": true,
    "ReputationThreshold": 0,
    "RewardExp": 50,
    "RewardReputation": -15,
    "KillBroadcast": false,
    "KillBroadcastMessage": "<color=#FF4444>[VortixBots]</color> <b><color=#00FF88>{KillerName}</color></b> eliminated <b><color=#FF8800>{BotName}</color></b>!",
    "CalloutsEnabled": true,
    "ClothingPool": {
      "Hats": [ 309, 433 ],
      "Shirts": [ 303, 1156 ],
      "Pants": [ 304, 1157 ],
      "Vests": [ 310, 1169 ],
      "Backpacks": [ 253, 0 ],
      "Masks": [ 0 ],
      "Glasses": [ 334, 0 ]
    },
    "Weapons": [
      {
        "WeaponId": 1037,
        "AmmoId": 17,
        "AmmoCount": 4,
        "Weight": 3.0
      }
    ],
    "SquadRoles": [
      {
        "Role": "Leader",
        "RoleName": "Squad Leader",
        "Weapons": [
          { "WeaponId": 363, "AmmoId": 17, "AmmoCount": 4, "Weight": 1.0 }
        ],
        "ClothingPool": {
          "Hats": [ 433 ],
          "Shirts": [ 303 ],
          "Pants": [ 304 ],
          "Vests": [ 310 ],
          "Backpacks": [ 253 ],
          "Glasses": [ 334 ]
        }
      },
      {
        "Role": "Rifleman",
        "RoleName": "Point Rifleman",
        "Weapons": [
          { "WeaponId": 1037, "AmmoId": 17, "AmmoCount": 4, "Weight": 1.0 }
        ],
        "ClothingPool": {
          "Hats": [ 309 ],
          "Shirts": [ 303 ],
          "Pants": [ 304 ],
          "Vests": [ 310 ]
        }
      },
      {
        "Role": "Support",
        "RoleName": "Heavy Gunner",
        "Weapons": [
          { "WeaponId": 126, "AmmoId": 127, "AmmoCount": 3, "Weight": 1.0 }
        ],
        "HealthMultiplier": 1.3,
        "AttackCooldownMultiplier": 0.7,
        "ClothingPool": {
          "Hats": [ 309 ],
          "Shirts": [ 1156 ],
          "Pants": [ 1157 ],
          "Vests": [ 1169 ],
          "Backpacks": [ 253 ]
        }
      },
      {
        "Role": "Marksman",
        "RoleName": "DMR Sniper",
        "Weapons": [
          { "WeaponId": 18, "AmmoId": 20, "AmmoCount": 4, "Weight": 1.0 }
        ],
        "AccuracyModifier": 15.0,
        "RangeMultiplier": 1.45,
        "AttackDamageMultiplier": 1.6,
        "ClothingPool": {
          "Hats": [ 309 ],
          "Shirts": [ 303 ],
          "Pants": [ 304 ],
          "Vests": [ 310 ],
          "Glasses": [ 334 ]
        }
      },
      {
        "Role": "Medic",
        "RoleName": "Combat Medic",
        "Weapons": [
          { "WeaponId": 1024, "AmmoId": 1026, "AmmoCount": 4, "Weight": 1.0 }
        ],
        "CanHealSquadMembers": true,
        "HealAmount": 35,
        "HealCooldownSeconds": 6.0,
        "ClothingPool": {
          "Hats": [ 309 ],
          "Shirts": [ 311 ],
          "Pants": [ 312 ],
          "Vests": [ 310 ],
          "Backpacks": [ 253 ]
        }
      }
    ]
  }
]
```

#### Profile Field Explanations:
- `DefaultType`: Behavior type (`Hostile`, `Neutral`, `Passive`, `Dummy`).
- `EntityType`: Optional per-profile backing entity (`null` inherits `Settings.json`'s `DefaultEntityType`, or set `"Player"` / `"Animal"`).
- `AnimalId`: Unturned Animal asset ID used when `EntityType` resolves to `"Animal"` (`0` inherits `DefaultAnimalId`).
- `AnimalAttackEffectId`: Optional Unturned Effect asset ID triggered when an `Animal` bot fires a ranged attack (`0` = no extra effect).
- `AimAccuracyPercent`: Base percentage chance (0.0% to 100.0%) for gunshots and attacks to hit the target.
- `MissChancePercent`: Convenience inverse property (`100 - AimAccuracyPercent`). Setting either property automatically adjusts the other.
- `MissSpreadDegrees`: Cone of angular deviation in degrees applied when a shot misses (default: `5.0` degrees). Missed shots physically deviate away from the target, making bullets visibly and audibly fly past players.
- `HeadshotChancePercent`: Percentage chance (`0.0%`–`100.0%`, default `15.0`) for an accurate hit to strike `ELimb.SKULL`.
- `VehicleBehavior`: How bots respond to combat when driving:
  - `DismountAndEngage`: Closes to combat range, halts the car, and the squad dismounts to engage on foot.
  - `DriveAway`: Accelerates along patrol routes to escape when attacked.
  - `StayAndTurret`: Maintains mobility while turret gunners return fire (`CanShootFromVehicle: true` enables passenger/turret firing from seats).
  - `Ram`: Steers directly into targets at full throttle, dealing roadkill damage.
  - `DismountWhenDamaged`: Fights from the vehicle until HP falls below `VehicleBailHealthPercentage` (default 25%), then crew bails out.

#### Entity Mode (`Player` vs `Animal`):
- **`Animal` mode (`BotEntityType.Animal`)**: Uses Unturned's `AnimalManager` pool with **zero `Provider.clients` player slots** and supports patrol paths, leashing, factions, zombie aggro, target dummies, and **smart hybrid combat** (melee lunge/bite when `AttackRange <= 4.5m`, ranged hitscan + optional `AnimalAttackEffectId` when `AttackRange > 4.5m`).
- **Engine Boundaries**: Unturned only allows `Player` entities to enter vehicle seats, wear visible clothing items, or hold item/weapon models. Any bot spawned into a vehicle (`veh:<id>`, `VehicleId > 0`, `/bot drive`, or dropship) automatically uses `Player` mode regardless of `DefaultEntityType`.
- `SquadRoles`: Defines specialized role loadouts (`Leader`, `Rifleman`, `Support`, `Marksman`, `Medic`, `Breacher`).
  - `CanHealSquadMembers`: When `true`, the bot scans for injured squadmates ($<80$ HP) within 12m and administers field dressings.
  - `RangeMultiplier`: Multiplies perception and weapon engagement range (ideal for Snipers).
  - `HealthMultiplier`: Multiplies maximum health (e.g., `1.3` gives Support Gunners 195 HP).
  - `AttackCooldownMultiplier`: Scales attack delay (e.g., `0.7` increases fire rate by 30%).

---

### 3. `PatrolPaths.json` (Waypoint Routes & Actions)

Stores plotted patrol paths. Waypoints support action tags that command bots to board vehicles, dismount squads, wait, switch paths, or adjust speeds:

```json
[
  {
    "Name": "HighwayConvoy",
    "IsLoop": true,
    "Waypoints": [
      {
        "X": 150.2, "Y": 25.0, "Z": 300.5,
        "Action": "Walk", "ActionValue": 0.0, "TargetParameter": null, "VehicleId": 0
      },
      {
        "X": 180.0, "Y": 25.0, "Z": 320.0,
        "Action": "EnterVehicle", "ActionValue": 25.0, "TargetParameter": "HighwayDrive", "VehicleId": 51
      },
      {
        "X": 450.0, "Y": 30.0, "Z": 800.0,
        "Action": "DismountPassengersOnly", "ActionValue": 0.0, "TargetParameter": "OutpostPatrol", "VehicleId": 0
      },
      {
        "X": 600.0, "Y": 30.0, "Z": 950.0,
        "Action": "ExitVehicle", "ActionValue": 0.0, "TargetParameter": "BaseWalk", "VehicleId": 0
      }
    ]
  }
]
```

#### Waypoint Action Types:
- `None` / `Walk`: Standard movement to the coordinate.
- `EnterVehicle`: Boards the nearest vehicle within radius (`ActionValue`), or spawns `VehicleId` if none are found.
- `ExitVehicle`: Stops the vehicle and all occupants dismount on foot.
- `DismountPassengersOnly`: Ejects squad passengers to secure the perimeter on foot while the driver remains in the vehicle.
- `Wait`: Pauses at the waypoint for `ActionValue` seconds before proceeding.
- `SwitchPath`: Transitions the bot to another path named in `TargetParameter`.
- `SetSpeed`: Overrides the bot's travel speed to `ActionValue` for that path segment.

---

### 4. `SpawnZones.json` (Spawn & Spatial Trigger Zones)

Defines automated respawning zones or spatial trigger volumes (mounting, dismounting, and localized speed zones):

```json
[
  {
    "Name": "MilitaryBase",
    "ProfileName": "Guard",
    "BotType": "Neutral",
    "Center": { "X": 250.0, "Y": 35.0, "Z": -400.0 },
    "Radius": 50.0,
    "MaxBots": 6,
    "RespawnIntervalSeconds": 60.0,
    "PatrolPathName": "BasePerimeter",
    "ZoneType": "Spawn"
  },
  {
    "Name": "ConvoyStaging",
    "ProfileName": "Guard",
    "Center": { "X": 300.0, "Y": 35.0, "Z": -350.0 },
    "Radius": 25.0,
    "ZoneType": "VehicleMount",
    "TargetVehicleId": 51,
    "TargetPathName": "HighwayPatrol"
  }
]
```

#### Zone Types:
- `Spawn`: Automatically maintains up to `MaxBots` using `ProfileName`.
- `VehicleMount`: Boards entering bots into a nearby vehicle (or spawns `TargetVehicleId`) and assigns `TargetPathName`.
- `VehicleDismount`: Forces passing vehicle bots to dismount and transfer to `TargetPathName`.
- `SpeedZone`: Clamps passing bot travel speeds to `ZoneSpeed`.

---

### 5. `Missions.json` (Multi-Stage Scripted Campaigns)

Chains together multi-step operations consisting of ordered stages:

```json
[
  {
    "Name": "TownToHighway",
    "LoopMission": true,
    "Stages": [
      { "StageName": "PatrolTown", "StageType": "WalkPath", "PathName": "TownPatrol", "Speed": 3.8 },
      { "StageName": "MountUral", "StageType": "BoardVehicle", "VehicleId": 51, "WaitDurationSeconds": 2.0 },
      { "StageName": "HighwayCruise", "StageType": "DrivePath", "PathName": "HighwayRoute", "Speed": 15.0 },
      { "StageName": "DeployInfantry", "StageType": "DismountPassengersOnly", "PathName": "PerimeterDefense" },
      { "StageName": "DismountAll", "StageType": "DismountVehicle", "WaitDurationSeconds": 3.0 },
      { "StageName": "HoldBase", "StageType": "WalkPath", "PathName": "BaseWalk", "Speed": 3.8 }
    ]
  }
]
```

---

## Tactical Squad Formations

When issuing `/bot fireteam` or `/bot formation`, squads arrange themselves into 6 tactical military formations:

```
    Wedge (Default)              Line                       Column
          [0] (Leader)     [3] [1] [0] [2] [4]               [0] (Leader)
         /   \                                                |
      [1]     [2]                                            [1]
      /         \                                             |
    [3]         [4]                                          [2]
                                                              |
                                                             [3]
                                                              |
                                                             [4]

        Diamond                 Echelon Left               Echelon Right
          [0] (Leader)              [0] (Leader)             [0] (Leader)
         /   \                     /                           \
      [1]     [2]               [1]                             [1]
         \   /                 /                                   \
          [3]               [2]                                     [2]
           |               /                                           \
          [4]           [3]                                             [3]
```

- **Battlefield Succession**: If the leader is killed, the first living member takes over command as Squad Leader, inherits the formation and patrol path, and leads the surviving members without breaking formation.
- **Vehicle Integration**: When the squad leader climbs into a vehicle, all members sprint to the vehicle and mount as passengers. When the leader bails out, all members dismount into formation.
- **Target Sharing**: Damage taken or hostiles spotted by any member are instantly communicated to the entire squad for coordinated suppression fire.

---

## Developer API (`VortixBotsAPI`)

Other RocketMod plugins can reference `VortixBots.dll` to integrate with bot lifecycle and squad systems:

```csharp
using VortixStudios.VortixBots.API;
using VortixStudios.VortixBots.Models;

public class CustomPvEPlugin : RocketPlugin
{
    protected override void Load()
    {
        // Subscribe to events
        VortixBotsAPI.OnBotSpawned += bot => { ... };
        VortixBotsAPI.OnBotDied += (bot, killer, cause) => { ... };
        VortixBotsAPI.OnWaypointActionExecuted += (bot, wp) => { ... };
        VortixBotsAPI.OnMissionStageChanged += (bot, stage) => { ... };
        VortixBotsAPI.OnSquadFormationChanged += (leader, formation) => { ... };

        // Spawn a 5-man fire team with specialized roles
        // var fireteam = VortixBotsAPI.SpawnFireTeam("Guard", spawnPos, SquadFormation.Wedge, "HighwayConvoy");

        // Dynamically change formation
        // VortixBotsAPI.SetSquadFormation(leaderBot, SquadFormation.Diamond, spacing: 4.0f);

        // Command vehicle squad dismount
        // VortixBotsAPI.ExecuteSquadDismount(vehicle, dismountDriver: false, passengerPath: "OutpostDefense");

        // Spawn a specific role loadout
        // var medic = VortixBotsAPI.SpawnBotWithRole("Guard", spawnPos, SquadRole.Medic);
    }
}
```
