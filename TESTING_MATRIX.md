# VortixBots — Comprehensive End-to-End Testing Matrix

> [!IMPORTANT]
> This testing matrix validates all core systems, AI behaviors, squad formations, vehicle driving logic, performance optimizations, and administrative commands within the **VortixBots** Unturned OpenMod/RocketMod plugin.

---

## 1. Testing Framework Overview

```mermaid
flowchart TD
    A["VortixBots Test Execution"] --> B["Suite 1-3: Lifecycle & Configuration"]
    A --> C["Suite 4-5: Spawning & Steam Identity"]
    A --> D["Suite 6-7: AI State Machine & Combat"]
    A --> E["Suite 8-9: Squad Formations & Roles"]
    A --> F["Suite 10-11: Vehicles & Multi-Stage Missions"]
    A --> G["Suite 12-13: Performance, Persistence & Edge Cases"]
    
    B --> H{"Pass / Fail"}
    C --> H
    D --> H
    E --> H
    F --> H
    G --> H
```

### Test Severity & Priority Levels
- **P0 (Critical / Blocker):** Server crash, memory leak, infinite loop, player disconnect exploit, or corrupted save data.
- **P1 (High):** Bot AI freeze, incorrect damage calculation, pathfinding failure, broken commands, or desynchronization.
- **P2 (Medium):** Minor visual glitch, weapon attachment misalignment, sub-optimal formation spacing, or config formatting issue.
- **P3 (Low):** Minor log output typo, command feedback phrasing, or cosmetic UI nuance.

---

## Suite 1: Plugin Lifecycle & Configuration Loading

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-1.1** | Clean Plugin Startup | Start Unturned dedicated server with fresh `VortixBots.dll` in plugins folder. | Plugin loads without exceptions; default config files and `CONFIG_GUIDE.txt` are generated. | P0 | [ ] |
| **TC-1.2** | Hot Plugin Reload | Execute `/rocket reload VortixBots` while bots are active. | Existing bots are gracefully despawned; configs reload; no duplicate game objects or leaked Steam connections. | P0 | [ ] |
| **TC-1.3** | Graceful Server Shutdown | Execute `shutdown` while bots are alive in world. | All bots cleanly despawned; persistent bots written to `bots.json`; no null reference exceptions on server exit. | P1 | [ ] |
| **TC-1.4** | Malformed JSON Recovery | Introduce deliberate syntax error in `Profiles.json` and reload plugin. | Plugin logs clear warning in console, loads safe fallback profiles, and prevents server crash. | P1 | [ ] |
| **TC-1.5** | Config Guide Generation | Delete `CONFIG_GUIDE.txt` and reload plugin. | `CONFIG_GUIDE.txt` is automatically recreated with human-readable documentation. | P2 | [ ] |

---

## Suite 2: Steam Identity & Bot Spawning Pipeline

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-2.1** | Single Bot Spawn | Execute `/bot spawn Bandit` in-game. | Simulated bot character spawns at designated target location with correct clothes, weapon, and identity. | P0 | [ ] |
| **TC-2.2** | SteamID Collision Avoidance | Rapidly spawn 50 bots via console script. | Each bot receives a unique 64-bit Steam ID; `IsSteamIdTaken` zero-alloc verification prevents any duplicate IDs. | P0 | [ ] |
| **TC-2.3** | Global Max Bot Cap | Set `MaxGlobalBots: 10` in config and attempt to spawn 15 bots. | Spawner halts at exactly 10 bots; caller receives user-friendly warning message; server performance unaffected. | P1 | [ ] |
| **TC-2.4** | Natural Spawn Zone Populating | Define zone in `Zones.json` with `MinBots: 3`, `MaxBots: 5`, `Radius: 50`. | Zone automatically spawns 3 bots; if one is killed, respawn timer counts down and respawns replacement. | P1 | [ ] |
| **TC-2.5** | Player Proximity Spawn Suppression | Stand inside spawn zone with `SpawnNearPlayers: false`. | Bots do NOT spawn directly in player line of sight; spawn waits until player vacates zone radius. | P2 | [ ] |

---

## Suite 3: Squad Dynamics & Formations

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-3.1** | Fire Team Spawning (5 Bots) | Execute `/bot fireteam Bandit Wedge`. | Exactly 5 bots spawn grouped as a tactical squad: 1 Leader, 1 Rifleman, 1 Support, 1 Marksman, 1 Medic. | P0 | [ ] |
| **TC-3.2** | Wedge Formation March | Order squad leader to move along straight path in `Wedge` formation. | Wingmen maintain inverted V-shape relative to leader facing direction without overlapping. | P1 | [ ] |
| **TC-3.3** | Line Formation March | Switch squad formation to `Line`. | Squad members transition smoothly to flank positions abreast of leader with uniform spacing. | P1 | [ ] |
| **TC-3.4** | Column Formation March | Switch squad formation to `Column`. | Squad members form single file line behind leader, ideal for narrow roads or bridges. | P1 | [ ] |
| **TC-3.5** | Diamond Formation Defense | Switch squad formation to `Diamond`. | Leader takes center/point, 4 wingmen secure 360-degree perimeter (North, South, East, West). | P1 | [ ] |
| **TC-3.6** | Echelon Left / Right | Switch squad formation to `EchelonLeft` and `EchelonRight`. | Squad creates diagonal stepped formation echeloned to the specified flank. | P2 | [ ] |
| **TC-3.7** | Squad Leader Re-Election | Kill the squad leader bot during a patrol or combat engagement. | Highest-ranking surviving bot (e.g., Rifleman/Support) is instantly elected leader; remaining bots re-anchor. | P1 | [ ] |
| **TC-3.8** | Player Squad Follow | Target a bot squad and execute `/bot follow me`. | Squad tags the player as acting squad leader, maintains formation offsets around player while player walks/sprints. | P1 | [ ] |

---

## Suite 4: Squad Roles & Combat Medic Abilities

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-4.1** | Role Weapon Assignment | Inspect loadouts of spawned fireteam across all 5 roles. | Leader spawns with AR/DMR, Support with LMG, Marksman with sniper/scope, Medic with medkit, Breacher with shotgun. | P1 | [ ] |
| **TC-4.2** | Medic Autonomous Healing | Damage a friendly squad bot down to 30% HP near a Combat Medic bot. | Medic detects injured squadmate, approaches to interaction distance, plays heal effect/animation, restores squadmate HP. | P0 | [ ] |
| **TC-4.3** | Medic Cooldown & Range Check | Damage 2 squadmates simultaneously; observe Medic. | Medic heals first target, enters cooldown period, then heals second target once cooldown expires. | P1 | [ ] |
| **TC-4.4** | Support Suppression Fire | Engage squad at long range against heavy cover. | Support role fires sustained high-volume bursts to suppress target position while wingmen maneuver. | P2 | [ ] |
| **TC-4.5** | Marksman Stance & Range Preference | Engage squad from 150m away. | Marksman holds position at longer engagement distance, uses high accuracy, and does not reckless-charge target. | P1 | [ ] |

---

## Suite 5: AI Combat State Machine & Targeting

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-5.1** | Target Detection & FOV | Walk into bot's forward 90° FOV vs sneaking behind bot at 180°. | Bot detects front-facing player within range; does not detect rear-facing player until sound/damage alert triggers. | P1 | [ ] |
| **TC-5.2** | Line-of-Sight (LOS) Raycast | Hide behind solid wall, vehicle, or concrete barrier. | Bot halts weapon discharge when direct LOS is obscured; does not wall-hack or shoot through solid structures. | P0 | [ ] |
| **TC-5.3** | Ballistic Aiming & Accuracy | Configure bot `Accuracy: 0.85` and engage in shootout. | Bot aims at player hitbox with natural spread; hit probability matches accuracy profile without robotic snap. | P1 | [ ] |
| **TC-5.4** | Reload & Ammo Depletion | Allow bot to fire full magazine (e.g. 30 rounds). | Bot pauses fire, plays reload sound/animation, pauses for reload duration, then resumes engagement. | P1 | [ ] |
| **TC-5.5** | Melee vs Ranged Switching | Approach bot within 2m while bot holds ranged rifle. | Bot switches to melee weapon or engages in close-quarters hipfire / bayonet / knife strike if configured. | P2 | [ ] |
| **TC-5.6** | Neutral / Hostile / Friendly Rules | Spawn Bandit bot (Hostile) and Guard bot (Neutral/Defensive) near player. | Bandit attacks player on sight; Guard ignores player until player attacks Guard or protected faction assets. | P1 | [ ] |
| **TC-5.7** | Zombie vs Bot Combat | Lure zombie horde into bot patrol zone. | Bots prioritize highest threat; engage zombies with headshots; defend squad perimeter. | P1 | [ ] |

---

## Suite 6: Vehicle Driving & Road Node Navigation

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-6.1** | Vehicle Search & Embarkation | Command bot to enter closest vehicle via mission or command. | Bot locates closest driveable vehicle within radius, walks to driver door, and mounts vehicle as driver. | P0 | [ ] |
| **TC-6.2** | Squad Multi-Seat Mounting | Command 5-bot fireteam to enter a 5-seat vehicle (e.g. APC or Ural). | Leader enters driver seat, one bot enters mounted turret seat, remaining 3 bots mount passenger seats. | P0 | [ ] |
| **TC-6.3** | Road Node Following | Bot driver instructed to follow road path across map. | Vehicle steers smoothly between road navigation nodes, adjusts throttle, and stays on road surface. | P1 | [ ] |
| **TC-6.4** | Obstacle & Stuck Recovery | Place barricade or obstacle in road while bot is driving. | Bot detects lack of forward progress, engages reverse throttle, turns steering wheel, and attempts path re-acquisition. | P1 | [ ] |
| **TC-6.5** | Vehicle Stop & Dismount | Bot vehicle reaches final road waypoint. | Bot brings vehicle to complete stop, applies parking brake, dismounts cleanly, and transitions to foot patrol. | P1 | [ ] |

---

## Suite 7: Vehicle Combat Behaviors

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-7.1** | `UseMountedGun` Behavior | Set `VehicleCombatBehavior: UseMountedGun` and attack vehicle with mounted turret. | Gunner bot swivels turret to aim at attacker, fires mounted machine gun while vehicle driver continues course or holds. | P0 | [ ] |
| **TC-7.2** | `DriveAwayFollowingRoad` | Set `VehicleCombatBehavior: DriveAwayFollowingRoad` and shoot driver. | Driver increases throttle to maximum, follows road nodes away from shooter location to escape danger zone. | P1 | [ ] |
| **TC-7.3** | `HopOutAndEngage` Behavior | Set `VehicleCombatBehavior: HopOutAndEngage` and attack squad in transport vehicle. | Driver stops vehicle; entire squad dismounts immediately, takes tactical cover around vehicle chassis, and engages attacker. | P0 | [ ] |
| **TC-7.4** | `HopOutAndFlee` Behavior | Set `VehicleCombatBehavior: HopOutAndFlee` and heavily damage vehicle. | Bots exit vehicle in panic, disperse radially away from vehicle and attacker, and flee to cover. | P1 | [ ] |
| **TC-7.5** | Vehicle Health Critical Egress | Vehicle health drops below 15% (on fire). | All bot occupants immediately bail out before vehicle explodes, avoiding vehicle blast damage. | P0 | [ ] |

---

## Suite 8: Multi-Stage Missions

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-8.1** | Full Multi-Stage Pipeline | Execute composite mission: Walk Waypoint 1-3 -> Mount Vehicle -> Drive Road -> Stop & Dismount -> Walk Waypoint 4-6 -> Hold. | Bot executes every mission stage in exact chronological sequence without skipping stages or stalling. | P0 | [ ] |
| **TC-8.2** | Mission Combat Interruption | Attack bot while bot is walking mission stage with `InterruptOnCombat: true`. | Bot pauses mission execution, engages in defensive combat until threat is eliminated, then resumes mission route. | P1 | [ ] |
| **TC-8.3** | Mission Combat Non-Interruption | Attack bot with `InterruptOnCombat: false`. | Bot prioritizes mission completion, continues advancing along mission trajectory while returning defensive fire. | P2 | [ ] |
| **TC-8.4** | Vehicle Missing Fallback | Mission requires vehicle at waypoint, but vehicle has been destroyed or stolen. | Bot detects missing vehicle, logs warning, skips vehicle driving stage, and proceeds on foot to next waypoint. | P1 | [ ] |

---

## Suite 9: Damage, Armor & Item Drops

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-9.1** | Armor Damage Reduction | Shoot bot wearing Military Helmet/Vest vs unarmored Bandit bot with identical weapon. | Armored bot takes reduced damage proportional to armor defense values defined in Unturned item assets. | P1 | [ ] |
| **TC-9.2** | Headshot Multiplier | Deliver headshot to bot using sniper rifle. | Correct limb damage multiplier applied; bot dies instantly or receives massive critical damage. | P1 | [ ] |
| **TC-9.3** | Item Drop Calculation | Kill 20 bots with `DropTable` configured with 50% ammo, 10% rare weapon. | Items drop around ragdoll with probabilities conforming to configured drop percentages; no ghost or phantom items. | P1 | [ ] |
| **TC-9.4** | Death Cleanup & Ragdoll | Kill bot in world; observe corpse and game object. | Ragdoll falls naturally; after configured despawn duration, game object, audio sources, and colliders are completely destroyed. | P0 | [ ] |

---

## Suite 10: Speed Zones & Movement Control

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-10.1** | Global Speed Multiplier | Set `GlobalSpeedMultiplier: 1.5` in config. | All active bots walk and sprint at 1.5× normal movement rate. | P1 | [ ] |
| **TC-10.2** | Global Speed Zone Activation | Enable speed zone with `Radius: 50`, `Multiplier: 0.5` around Military Base. | Bots outside zone move at 1.0× speed; bots entering zone smoothly decelerate to 0.5× speed; bots exiting return to 1.0×. | P1 | [ ] |
| **TC-10.3** | Dynamic Speed Zone Command | Execute `/bot speedzone set 75 0.75` while standing at desired location. | Speed zone center updates to player position with 75m radius and 0.75 multiplier without requiring server restart. | P2 | [ ] |

---

## Suite 11: Admin Commands & Permissions

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-11.1** | Permission Node Enforcement | Execute `/bot spawn` as player without `vortixbots.admin` permission. | Command denied with standard permission rejection notice; no bot spawns. | P0 | [ ] |
| **TC-11.2** | Kill Single Bot Command | Execute `/bot kill [id]`. | Targeted bot is cleanly removed from world; squad roster adjusts if applicable. | P1 | [ ] |
| **TC-11.3** | Kill All Bots Command | Execute `/bot kill all` with 30 active bots. | All 30 bots are simultaneously despawned; list returns to 0; no hanging game objects. | P0 | [ ] |
| **TC-11.4** | List Active Bots Command | Execute `/bot list`. | Chat displays paginated, cleanly formatted table of all active bots, IDs, profiles, roles, and current states. | P2 | [ ] |
| **TC-11.5** | Waypoint Editor Commands | Execute `/bot path create test`, walk and add points with `/bot path add`, then `/bot path save`. | Waypoint sequence is persisted to JSON with correct vector coordinates. | P1 | [ ] |

---

## Suite 12: Zero-Allocation Performance & High Load

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-12.1** | Target Scanning Allocation Check | Run Unity Profiler with 20 bots in active combat for 60 seconds. | 0 bytes GC alloc per frame in `ScanForTargets` and `FindClosestEnemy` (using pre-allocated collider buffers). | P0 | [ ] |
| **TC-12.2** | Vehicle Search Allocation Check | Run 10 bots searching for vehicles simultaneously. | `FindClosestVehicle` executes using zero-allocation linear scan without LINQ `OrderBy` or closure generation. | P0 | [ ] |
| **TC-12.3** | High Bot Density Stress Test | Spawn 40 bots in close proximity (2 fireteams + 30 roaming bandits). | Server tick rate (TPS) remains stable above 45 TPS; raycast throttling prevents CPU spiking. | P1 | [ ] |
| **TC-12.4** | Long-Duration Soak Test | Run server with 25 bots active for 24 hours continuously. | Memory consumption remains flat; no uncollected SteamPlayer or GameObject references in heap. | P0 | [ ] |

---

## Suite 13: Edge Cases, Disconnects & Recovery

| ID | Test Case | Description & Steps | Expected Result | Severity | Status |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **TC-13.1** | Followed Player Disconnection | Player leading a 5-bot squad disconnects from server. | Squad detaches cleanly, cancels follow state, transitions to autonomous defensive guard / patrol mode; no null refs. | P0 | [ ] |
| **TC-13.2** | Target Player Disconnection | Player being actively targeted and fired upon by bots disconnects. | Bots immediately lose target, clear threat reference, return to idle/patrol search state. | P1 | [ ] |
| **TC-13.3** | Navmesh Boundary Escape | Bot pushed off navmesh by vehicle collision or explosion. | Bot detects loss of navmesh contact, raycasts to nearest valid navmesh polygon, and teleports/steps back safely. | P1 | [ ] |
| **TC-13.4** | Vehicle Despawn Underneath Bot | Vehicle in which bot is passenger is deleted via external admin command. | Bot gracefully falls to ground, clears vehicle reference, transitions to standing on-foot state. | P1 | [ ] |
| **TC-13.5** | Map Level Reload | Server initiates level reload / map change. | All bots and controllers destroy cleanly during level teardown before new level loads. | P0 | [ ] |

---

## Summary Sign-Off Matrix

```mermaid
pie title Test Suite Distribution
    "Core Lifecycle & Identity" : 10
    "Squads & Roles" : 13
    "AI Combat & Targeting" : 7
    "Vehicles & Missions" : 14
    "Damage & Equipment" : 4
    "Speed Zones & Commands" : 8
    "Performance & Edge Cases" : 9
```

| Suite | Focus Area | Total Cases | Target Pass Rate | Status |
| :--- | :--- | :---: | :---: | :---: |
| **1-2** | Lifecycle, Config & Identity | 10 | 100% | Ready for QA |
| **3-4** | Squad Dynamics, Roles & Formations | 13 | 100% | Ready for QA |
| **5** | AI Combat & Targeting | 7 | 100% | Ready for QA |
| **6-7** | Vehicle Driving & Combat Behaviors | 10 | 100% | Ready for QA |
| **8** | Multi-Stage Missions | 4 | 100% | Ready for QA |
| **9-10**| Damage, Drops & Speed Zones | 7 | 100% | Ready for QA |
| **11** | Admin Commands & Permissions | 5 | 100% | Ready for QA |
| **12-13**| Performance, Stress & Edge Cases | 9 | 100% | Ready for QA |
| **TOTAL**| **Entire Plugin Matrix** | **65** | **100%** | **Ready for QA** |
