# Procedural Furniture Placement for Unity

Grid-based procedural furniture placement system with smart wall alignment, path blocking, and optional multiplayer support.

![Unity](https://img.shields.io/badge/Unity-2021.3%2B-black)
![License](https://img.shields.io/badge/License-MIT-green)

## Features

- Grid-based placement with configurable cell size
- Automatic wall detection and furniture alignment
- Path blocking system to keep walkways clear
- Min/max spawn counts per furniture type
- Spawn probability control
- Buffer zones between furniture
- Optional Unity Netcode multiplayer support
- Editor tools for quick testing

## Installation

### Unity Package Manager (Git URL)

1. Open Window > Package Manager
2. Click + > Add package from git URL
3. Enter: `https://github.com/emirakssoy/unity-procedural-furniture.git`

### Manual Installation

1. Download/clone this repository
2. Copy the folder to your `Assets` directory

## Quick Start

### 1. Scene Setup

```
1. Create a floor with a Collider
2. Tag the floor as "Ground"
3. Set the floor's Layer to "Ground" (create if needed)
4. Create walls with Colliders on "Obstruction" layer
```

### 2. Create Furniture Data

Right-click in Project > Create > Procedural Furniture > Furniture Data

Configure your furniture:
- **Prefab**: The furniture GameObject
- **Grid Size**: Width (X) and Depth (Z) in grid units
- **Spawn Probability**: 0-1 chance to spawn
- **Min/Max Spawn Count**: Control quantity (-1 = unlimited)

### 3. Add Room Generator

1. Create empty GameObject
2. Add `RoomGenerator` component
3. Configure grid settings:
   - **Grid Origin**: Bottom-left corner of the room
   - **Grid Size**: Room dimensions in cells
   - **Cell Size**: Size of each grid cell (usually 1)
4. Assign layers:
   - **Ground Layer**: Your floor layer
   - **Obstruction Layer**: Walls and obstacles
5. Add FurnitureData assets to the list
6. Click "Generate Room" in inspector

## Furniture Placement Rules

### Wall Alignment

```csharp
// In FurnitureData
requiresWall = true;        // Must be against a wall
avoidWalls = true;          // Cannot be against a wall
minDistanceFromWalls = 2;   // Keep 2 cells from walls
```

### Wall Rotation Modes

| Mode | Description | Use Case |
|------|-------------|----------|
| `FaceAway` | Back to wall | Bookshelves, wardrobes |
| `FaceToward` | Front to wall | TVs, paintings |
| `Perpendicular` | Side to wall | Sofas along walls |

### Furniture Facing

If your prefab's front isn't +Z, configure `facingMode`:
- `ForwardIsFront` - Default (+Z is front)
- `BackwardIsFront` - Model is backwards
- `RightIsFront` / `LeftIsFront` - Model rotated 90°
- `Custom` - Specify custom direction

## Path Blocking

Keep pathways clear using `PathBlocker`:

1. Add `PathBlocker` component to doorways
2. Configure:
   - **Path Length**: Cells to block (0 = to wall)
   - **Side Buffer**: Extra cells on sides
   - **Wall Layer**: For raycast detection
3. Furniture won't spawn in marked path zones

## Multiplayer Support

The system automatically detects Unity Netcode. When installed:

- Furniture spawns as NetworkObjects
- Generation is server-authoritative
- Use `GenerateRoomServerRpc()` from clients

To enable, install `com.unity.netcode.gameobjects` package.

## API Reference

### RoomGenerator

```csharp
// Generate furniture
roomGenerator.GenerateRoom();

// Clear all furniture
roomGenerator.ClearPreviousFurniture();

// Check state
bool generated = roomGenerator.IsRoomGenerated;
int count = roomGenerator.GetFurniturePlacedCount;

// Multiplayer (with Netcode)
roomGenerator.GenerateRoomServerRpc();
roomGenerator.ClearRoomServerRpc();
```

### FurnitureData Properties

| Property | Type | Description |
|----------|------|-------------|
| `prefab` | GameObject | Furniture prefab |
| `gridSize` | Vector2Int | Size in grid cells |
| `spawnProbability` | float | 0-1 spawn chance |
| `minSpawnCount` | int | Minimum to spawn (-1 = none) |
| `maxSpawnCount` | int | Maximum to spawn (-1 = unlimited) |
| `requiresWall` | bool | Must touch a wall |
| `avoidWalls` | bool | Cannot touch walls |
| `minDistanceFromWalls` | int | Buffer from walls |
| `minDistanceFromOtherFurniture` | int | Buffer from other furniture |
| `autoRotateToWall` | bool | Auto-align to walls |
| `rotationMode` | WallRotationMode | How to face relative to wall |

## Grid Visualization

Enable `showGridGizmos` to see:
- 🟢 Green: Valid empty cells
- 🔴 Red: Invalid/obstructed cells
- 🟡 Yellow: Occupied by furniture
- 🟠 Orange: Path zones (blocked)
- 🟣 Purple: Buffer zones

## Tips

1. **Performance**: Use larger cell sizes for big rooms
2. **Variety**: Set different spawn probabilities
3. **Realism**: Use `minDistanceFromOtherFurniture` for spacing
4. **Debugging**: Enable `debugWallAlignment` to troubleshoot rotation

## License

MIT License - see [LICENSE](LICENSE)
