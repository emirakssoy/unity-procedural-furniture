using System.Collections.Generic;
using UnityEngine;
#if UNITY_NETCODE
using Unity.Netcode;
#endif

namespace ProceduralFurniture
{
#if UNITY_NETCODE
    public class RoomGenerator : NetworkBehaviour
#else
    public class RoomGenerator : MonoBehaviour
#endif
    {
        [Header("Grid Settings")]
        [SerializeField] private Vector3 gridOrigin = Vector3.zero;
        [SerializeField] private Vector2Int gridSize = new Vector2Int(10, 10);
        [SerializeField] private float cellSize = 1f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private LayerMask obstructionLayer;

        [Header("Furniture Settings")]
        [SerializeField] private List<FurnitureData> furnitureList = new List<FurnitureData>();
        [SerializeField] private int maxPlacementAttempts = 100;
        [SerializeField] private int furnitureCount = 10;

#if UNITY_NETCODE
        [Header("Network Settings")]
        [SerializeField] private bool autoGenerateOnSpawn = true;
        [SerializeField] private bool serverOnlyGeneration = true;

        private readonly NetworkVariable<bool> isGenerated =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone,
                NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> furniturePlacedCount =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone,
                NetworkVariableWritePermission.Server);
#else
        [Header("Generation Settings")]
        [SerializeField] private bool autoGenerateOnStart = false;
        private bool isGenerated = false;
        private int furniturePlacedCount = 0;
#endif

        [Header("Debug")]
        [SerializeField] private bool showGridGizmos = true;
        [SerializeField] private Color validCellColor = new Color(0, 1, 0, 0.3f);
        [SerializeField] private Color invalidCellColor = new Color(1, 0, 0, 0.3f);
        [SerializeField] private Color occupiedCellColor = new Color(1, 1, 0, 0.3f);
        [SerializeField] private bool debugWallAlignment = false;

        private GridCell[,] grid;
        private List<GameObject> placedFurniture = new List<GameObject>();

#if UNITY_NETCODE
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            isGenerated.OnValueChanged += OnGenerationStateChanged;
            furniturePlacedCount.OnValueChanged += OnFurnitureCountChanged;

            if (IsServer && autoGenerateOnSpawn)
            {
                GenerateRoom();
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            isGenerated.OnValueChanged -= OnGenerationStateChanged;
            furniturePlacedCount.OnValueChanged -= OnFurnitureCountChanged;
        }

        [ServerRpc(RequireOwnership = false)]
        public void GenerateRoomServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsServer) return;
            if (serverOnlyGeneration && rpc.Receive.SenderClientId != NetworkManager.ServerClientId)
            {
                Debug.LogWarning($"Client {rpc.Receive.SenderClientId} attempted to generate room but serverOnlyGeneration is enabled");
                return;
            }
            GenerateRoom();
        }

        [ServerRpc(RequireOwnership = false)]
        public void ClearRoomServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsServer) return;
            if (serverOnlyGeneration && rpc.Receive.SenderClientId != NetworkManager.ServerClientId)
            {
                Debug.LogWarning($"Client {rpc.Receive.SenderClientId} attempted to clear room but serverOnlyGeneration is enabled");
                return;
            }
            ClearPreviousFurniture();
        }
#else
        private void Start()
        {
            if (autoGenerateOnStart)
            {
                GenerateRoom();
            }
        }
#endif

        [ContextMenu("Generate Room")]
        public void GenerateRoom()
        {
#if UNITY_NETCODE
            if (!IsServer)
            {
                Debug.LogWarning("GenerateRoom can only be called on server. Use GenerateRoomServerRpc() from clients.");
                return;
            }
#endif

            ClearPreviousFurniture();
            InitializeGrid();
            PlaceFurniture();

#if UNITY_NETCODE
            isGenerated.Value = true;
            Debug.Log($"Room generated with {furniturePlacedCount.Value} furniture pieces.");
#else
            isGenerated = true;
            Debug.Log($"Room generated with {furniturePlacedCount} furniture pieces.");
#endif
        }

        [ContextMenu("Clear Furniture")]
        public void ClearPreviousFurniture()
        {
#if UNITY_NETCODE
            if (!IsServer)
            {
                Debug.LogWarning("ClearPreviousFurniture can only be called on server.");
                return;
            }
#endif

            foreach (GameObject furniture in placedFurniture)
            {
                if (furniture != null)
                {
#if UNITY_NETCODE
                    NetworkObject netObj = furniture.GetComponent<NetworkObject>();
                    if (netObj != null && netObj.IsSpawned)
                    {
                        netObj.Despawn(true);
                    }
                    else
                    {
                        Destroy(furniture);
                    }
#else
                    Destroy(furniture);
#endif
                }
            }

            placedFurniture.Clear();
#if UNITY_NETCODE
            furniturePlacedCount.Value = 0;
            isGenerated.Value = false;
#else
            furniturePlacedCount = 0;
            isGenerated = false;
#endif
        }

        private void InitializeGrid()
        {
            grid = new GridCell[gridSize.x, gridSize.y];

            for (int x = 0; x < gridSize.x; x++)
            {
                for (int z = 0; z < gridSize.y; z++)
                {
                    Vector3 worldPosition = GridToWorldPosition(x, z);
                    grid[x, z] = new GridCell
                    {
                        gridPosition = new Vector2Int(x, z),
                        worldPosition = worldPosition,
                        isValid = CheckCellValidity(worldPosition),
                        isOccupied = false,
                        isPathZone = false,
                        isBufferZone = false
                    };
                }
            }

            InitializePathZones();
        }

        private void InitializePathZones()
        {
            PathBlocker[] blockers = FindObjectsOfType<PathBlocker>();
            foreach (var blocker in blockers)
            {
                CreatePathFromBlocker(blocker);
            }
        }

        private void CreatePathFromBlocker(PathBlocker blocker)
        {
            if (!blocker.IsAtYLevel(gridOrigin.y)) return;

            Vector3 blockerPos = blocker.GetAnchorPosition();
            Vector3 forwardDir = blocker.GetPathDirection();

            RaycastHit hit;
            float actualDistance = blocker.maxRaycastDistance;

            if (Physics.Raycast(blockerPos, forwardDir, out hit, blocker.maxRaycastDistance, blocker.wallLayer))
            {
                actualDistance = hit.distance;
            }
            else
            {
                return;
            }

            float pathDistance = blocker.pathLength > 0
                ? Mathf.Min(blocker.pathLength * cellSize, actualDistance)
                : actualDistance;

            Vector3 endPos = blockerPos + forwardDir * pathDistance;
            Vector2Int startGrid = WorldToGrid(blockerPos);
            Vector2Int endGrid = WorldToGrid(endPos);

            MarkPathLine(startGrid, endGrid, blocker.sideBuffer, blocker);
        }

        private void MarkPathLine(Vector2Int start, Vector2Int end, int sideBuffer, PathBlocker source)
        {
            int dx = Mathf.Abs(end.x - start.x);
            int dy = Mathf.Abs(end.y - start.y);
            int sx = start.x < end.x ? 1 : -1;
            int sy = start.y < end.y ? 1 : -1;
            int err = dx - dy;
            int x = start.x;
            int y = start.y;

            while (true)
            {
                MarkCellAsPath(new Vector2Int(x, y), source);

                if (sideBuffer > 0)
                {
                    Vector2Int pathDir = new Vector2Int(sx, sy);
                    MarkSideBuffers(new Vector2Int(x, y), pathDir, sideBuffer, source);
                }

                if (x == end.x && y == end.y) break;

                int e2 = 2 * err;
                if (e2 > -dy) { err -= dy; x += sx; }
                if (e2 < dx) { err += dx; y += sy; }
                if (!IsInGrid(new Vector2Int(x, y))) break;
            }
        }

        private void MarkSideBuffers(Vector2Int center, Vector2Int pathDir, int bufferSize, PathBlocker source)
        {
            Vector2Int perpendicular1 = new Vector2Int(-pathDir.y, pathDir.x);
            Vector2Int perpendicular2 = new Vector2Int(pathDir.y, -pathDir.x);

            for (int i = 1; i <= bufferSize; i++)
            {
                Vector2Int side1 = center + perpendicular1 * i;
                Vector2Int side2 = center + perpendicular2 * i;
                if (IsInGrid(side1)) MarkCellAsPath(side1, source);
                if (IsInGrid(side2)) MarkCellAsPath(side2, source);
            }
        }

        private void MarkCellAsPath(Vector2Int gridPos, PathBlocker source)
        {
            if (IsInGrid(gridPos))
            {
                grid[gridPos.x, gridPos.y].isPathZone = true;
#if UNITY_EDITOR
                grid[gridPos.x, gridPos.y].sourceBlocker = source;
#endif
            }
        }

        private bool IsInGrid(Vector2Int pos)
        {
            return pos.x >= 0 && pos.x < gridSize.x && pos.y >= 0 && pos.y < gridSize.y;
        }

        private Vector2Int WorldToGrid(Vector3 worldPos)
        {
            Vector3 localPos = worldPos - gridOrigin;
            int x = Mathf.RoundToInt(localPos.x / cellSize);
            int z = Mathf.RoundToInt(localPos.z / cellSize);
            return new Vector2Int(x, z);
        }

        private bool CheckCellValidity(Vector3 worldPosition)
        {
            Vector3 rayStart = worldPosition + Vector3.up * 5f;
            bool hasGround = false;

            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit groundHit, 10f, groundLayer))
            {
                if (groundHit.collider.CompareTag("Ground"))
                {
                    hasGround = true;
                }
            }

            if (!hasGround) return false;

            Vector3 checkPosition = worldPosition + Vector3.up * 0.5f;
            Collider[] obstructions = Physics.OverlapBox(
                checkPosition,
                new Vector3(cellSize * 0.4f, 0.5f, cellSize * 0.4f),
                Quaternion.identity,
                obstructionLayer
            );

            return obstructions.Length == 0;
        }

        private void PlaceFurniture()
        {
            if (furnitureList.Count == 0)
            {
                Debug.LogWarning("No furniture in the list!");
                return;
            }

            Dictionary<FurnitureData, int> furnitureSpawnCounts = new Dictionary<FurnitureData, int>();
            foreach (var furniture in furnitureList)
            {
                furnitureSpawnCounts[furniture] = 0;
            }

            int totalPlacedCount = 0;
            int attempts = 0;

            // Phase 1: Place minimum required furniture
            foreach (var furnitureData in furnitureList)
            {
                if (furnitureData.minSpawnCount > 0)
                {
                    int minAttempts = 0;
                    while (furnitureSpawnCounts[furnitureData] < furnitureData.minSpawnCount &&
                           minAttempts < maxPlacementAttempts)
                    {
                        minAttempts++;
                        attempts++;

                        if (TryPlaceFurniture(furnitureData))
                        {
                            furnitureSpawnCounts[furnitureData]++;
                            totalPlacedCount++;
                            UpdateFurnitureCount(totalPlacedCount);
                        }
                    }
                }
            }

            // Phase 2: Fill remaining slots
            while (totalPlacedCount < furnitureCount && attempts < maxPlacementAttempts * 2)
            {
                attempts++;

                List<FurnitureData> availableFurniture = new List<FurnitureData>();
                foreach (var furniture in furnitureList)
                {
                    if (furniture.maxSpawnCount >= 0 &&
                        furnitureSpawnCounts[furniture] >= furniture.maxSpawnCount)
                        continue;
                    availableFurniture.Add(furniture);
                }

                if (availableFurniture.Count == 0) break;

                FurnitureData furnitureData = availableFurniture[Random.Range(0, availableFurniture.Count)];
                if (Random.value > furnitureData.spawnProbability) continue;

                if (TryPlaceFurniture(furnitureData))
                {
                    furnitureSpawnCounts[furnitureData]++;
                    totalPlacedCount++;
                    UpdateFurnitureCount(totalPlacedCount);
                }
            }

            Debug.Log($"Furniture placement complete: {totalPlacedCount} items in {attempts} attempts");
        }

        private void UpdateFurnitureCount(int count)
        {
#if UNITY_NETCODE
            furniturePlacedCount.Value = count;
#else
            furniturePlacedCount = count;
#endif
        }

        private bool TryPlaceFurniture(FurnitureData furnitureData)
        {
            int startX = Random.Range(0, gridSize.x);
            int startZ = Random.Range(0, gridSize.y);

            for (int offsetX = 0; offsetX < gridSize.x; offsetX++)
            {
                for (int offsetZ = 0; offsetZ < gridSize.y; offsetZ++)
                {
                    int x = (startX + offsetX) % gridSize.x;
                    int z = (startZ + offsetZ) % gridSize.y;

                    List<int> rotationsToTry = GetRotationsForPosition(x, z, furnitureData);

                    foreach (int rotation in rotationsToTry)
                    {
                        Vector2Int size = GetRotatedSize(furnitureData.gridSize, rotation);

                        bool canPlace = HasAdvancedFeatures(furnitureData)
                            ? CanPlaceFurnitureAdvanced(x, z, size, furnitureData)
                            : CanPlaceFurniture(x, z, size, furnitureData.minDistanceFromWalls);

                        if (canPlace && furnitureData.requiresWall)
                        {
                            if (!IsLongEdgeAgainstWall(x, z, size, furnitureData.gridSize, rotation, furnitureData.rotationMode))
                            {
                                canPlace = false;
                            }
                        }

                        if (canPlace)
                        {
                            PlaceFurnitureAt(x, z, size, furnitureData, rotation);
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool IsLongEdgeAgainstWall(int x, int z, Vector2Int rotatedSize, Vector2Int originalSize, int rotation, WallRotationMode mode)
        {
            bool isSquare = originalSize.x == originalSize.y;
            if (isSquare) return true;

            bool touchesNorth = (z + rotatedSize.y >= gridSize.y);
            bool touchesSouth = (z == 0);
            bool touchesEast = (x + rotatedSize.x >= gridSize.x);
            bool touchesWest = (x == 0);

            if (!touchesNorth && !touchesSouth && !touchesEast && !touchesWest)
                return false;

            if (touchesNorth || touchesSouth)
            {
                if (rotatedSize.x < rotatedSize.y) return false;
                WallSide wall = touchesNorth ? WallSide.North : WallSide.South;
                return rotation == GetRequiredRotationForWall(wall, mode);
            }

            if (touchesEast || touchesWest)
            {
                if (rotatedSize.y < rotatedSize.x) return false;
                WallSide wall = touchesEast ? WallSide.East : WallSide.West;
                return rotation == GetRequiredRotationForWall(wall, mode);
            }

            return false;
        }

        private List<int> GetRotationsForPosition(int x, int z, FurnitureData furnitureData)
        {
            List<int> rotations = new List<int>();

            if (!furnitureData.autoRotateToWall || !furnitureData.allowRotation)
            {
                int preferredRotation = NormalizeRotation(Mathf.RoundToInt(furnitureData.rotationStep));
                if (furnitureData.allowRotation)
                {
                    rotations.Add(preferredRotation);
                    for (int angle = 0; angle < 360; angle += 90)
                    {
                        if (angle != preferredRotation) rotations.Add(angle);
                    }
                }
                else
                {
                    rotations.Add(preferredRotation);
                }
                return rotations;
            }

            if (furnitureData.requiresWall)
            {
                bool isSquare = furnitureData.gridSize.x == furnitureData.gridSize.y;

                for (int testRotation = 0; testRotation < 360; testRotation += 90)
                {
                    Vector2Int rotatedSize = GetRotatedSize(furnitureData.gridSize, testRotation);
                    if (x + rotatedSize.x > gridSize.x || z + rotatedSize.y > gridSize.y) continue;

                    List<WallSide> touchedWalls = GetAllTouchedWalls(x, z, rotatedSize);
                    if (touchedWalls.Count == 0) continue;

                    foreach (WallSide wall in touchedWalls)
                    {
                        bool isValidPlacement = IsValidWallPlacement(wall, testRotation, rotatedSize,
                            furnitureData.gridSize, furnitureData.rotationMode, isSquare);

                        if (isValidPlacement && !rotations.Contains(testRotation))
                        {
                            rotations.Add(testRotation);
                        }
                    }
                }
                return rotations;
            }

            for (int angle = 0; angle < 360; angle += 90)
            {
                rotations.Add(angle);
            }
            return rotations;
        }

        private List<WallSide> GetAllTouchedWalls(int x, int z, Vector2Int size)
        {
            List<WallSide> walls = new List<WallSide>();
            if (z + size.y >= gridSize.y) walls.Add(WallSide.North);
            if (z == 0) walls.Add(WallSide.South);
            if (x + size.x >= gridSize.x) walls.Add(WallSide.East);
            if (x == 0) walls.Add(WallSide.West);
            return walls;
        }

        private bool IsValidWallPlacement(WallSide wall, int rotation, Vector2Int rotatedSize,
            Vector2Int originalSize, WallRotationMode mode, bool isSquare)
        {
            if (isSquare)
                return rotation == GetRequiredRotationForWall(wall, mode);

            bool isLongEdgeAlignedCorrectly = false;
            switch (wall)
            {
                case WallSide.North:
                case WallSide.South:
                    isLongEdgeAlignedCorrectly = rotatedSize.x >= rotatedSize.y;
                    break;
                case WallSide.East:
                case WallSide.West:
                    isLongEdgeAlignedCorrectly = rotatedSize.y >= rotatedSize.x;
                    break;
            }

            if (!isLongEdgeAlignedCorrectly) return false;
            return rotation == GetRequiredRotationForWall(wall, mode);
        }

        private int GetRequiredRotationForWall(WallSide wall, WallRotationMode mode)
        {
            return mode switch
            {
                WallRotationMode.FaceAway => GetFaceAwayRotation(wall),
                WallRotationMode.FaceToward => GetFaceTowardRotation(wall),
                WallRotationMode.Perpendicular => GetPerpendicularRotation(wall),
                _ => 0
            };
        }

        private int GetFaceAwayRotation(WallSide wall) => wall switch
        {
            WallSide.North => 0,
            WallSide.South => 180,
            WallSide.East => 90,
            WallSide.West => 270,
            _ => 0
        };

        private int GetFaceTowardRotation(WallSide wall) => wall switch
        {
            WallSide.North => 180,
            WallSide.South => 0,
            WallSide.East => 270,
            WallSide.West => 90,
            _ => 0
        };

        private int GetPerpendicularRotation(WallSide wall) => wall switch
        {
            WallSide.North => 90,
            WallSide.South => 90,
            WallSide.East => 0,
            WallSide.West => 0,
            _ => 0
        };

        private int NormalizeRotation(int rotation)
        {
            rotation = rotation % 360;
            if (rotation < 0) rotation += 360;
            return (rotation / 90) * 90;
        }

        private enum WallSide { North, South, East, West }

        private bool HasAdvancedFeatures(FurnitureData furnitureData)
        {
            return furnitureData.requiresWall ||
                   furnitureData.avoidWalls ||
                   furnitureData.minDistanceFromOtherFurniture > 0;
        }

        private bool CanPlaceFurniture(int startX, int startZ, Vector2Int size, int minDistanceFromWalls)
        {
            if (startX + size.x > gridSize.x || startZ + size.y > gridSize.y) return false;
            if (startX < minDistanceFromWalls || startZ < minDistanceFromWalls) return false;
            if (startX + size.x + minDistanceFromWalls > gridSize.x ||
                startZ + size.y + minDistanceFromWalls > gridSize.y) return false;

            for (int x = startX; x < startX + size.x; x++)
            {
                for (int z = startZ; z < startZ + size.y; z++)
                {
                    if (!grid[x, z].isValid || grid[x, z].isOccupied ||
                        grid[x, z].isPathZone || grid[x, z].isBufferZone)
                        return false;
                }
            }
            return true;
        }

        private bool CanPlaceFurnitureAdvanced(int startX, int startZ, Vector2Int size, FurnitureData furnitureData)
        {
            if (!CanPlaceFurniture(startX, startZ, size, furnitureData.minDistanceFromWalls)) return false;
            if (furnitureData.requiresWall && !IsAgainstWall(startX, startZ, size)) return false;
            if (furnitureData.avoidWalls && IsAgainstWall(startX, startZ, size)) return false;
            if (furnitureData.minDistanceFromOtherFurniture > 0)
            {
                if (!HasMinDistanceFromOtherFurniture(startX, startZ, size, furnitureData.minDistanceFromOtherFurniture))
                    return false;
            }
            return true;
        }

        private bool IsAgainstWall(int startX, int startZ, Vector2Int size)
        {
            return startX == 0 || startZ == 0 ||
                   startX + size.x >= gridSize.x ||
                   startZ + size.y >= gridSize.y;
        }

        private bool HasMinDistanceFromOtherFurniture(int startX, int startZ, Vector2Int size, int minDistance)
        {
            for (int x = startX - minDistance; x < startX + size.x + minDistance; x++)
            {
                for (int z = startZ - minDistance; z < startZ + size.y + minDistance; z++)
                {
                    if (x >= 0 && x < gridSize.x && z >= 0 && z < gridSize.y)
                    {
                        if (x >= startX && x < startX + size.x && z >= startZ && z < startZ + size.y)
                            continue;
                        if (grid[x, z].isOccupied) return false;
                    }
                }
            }
            return true;
        }

        private void PlaceFurnitureAt(int startX, int startZ, Vector2Int size, FurnitureData furnitureData, int rotation)
        {
            for (int x = startX; x < startX + size.x; x++)
            {
                for (int z = startZ; z < startZ + size.y; z++)
                {
                    grid[x, z].isOccupied = true;
                }
            }

            if (furnitureData.minDistanceFromOtherFurniture > 0)
            {
                int buffer = furnitureData.minDistanceFromOtherFurniture;
                for (int x = startX - buffer; x < startX + size.x + buffer; x++)
                {
                    for (int z = startZ - buffer; z < startZ + size.y + buffer; z++)
                    {
                        if (x < 0 || x >= gridSize.x || z < 0 || z >= gridSize.y) continue;
                        if (grid[x, z].isOccupied) continue;

                        int distX = 0, distZ = 0;
                        if (x < startX) distX = startX - x;
                        else if (x >= startX + size.x) distX = x - (startX + size.x - 1);
                        if (z < startZ) distZ = startZ - z;
                        else if (z >= startZ + size.y) distZ = z - (startZ + size.y - 1);

                        if (distX > 0 && distZ > 0) continue;
                        grid[x, z].isBufferZone = true;
                    }
                }
            }

            Vector3 centerOffset = new Vector3(
                (size.x - 1) * cellSize * 0.5f,
                furnitureData.groundPlacementOffset.y,
                (size.y - 1) * cellSize * 0.5f
            );

            Vector3 spawnPosition = grid[startX, startZ].worldPosition + centerOffset;

            float facingOffset = furnitureData.GetFrontDirectionAngleOffset();
            float finalRotation = rotation - facingOffset;
            while (finalRotation < 0) finalRotation += 360;
            while (finalRotation >= 360) finalRotation -= 360;

            Vector3 localOffset = new Vector3(furnitureData.groundPlacementOffset.x, 0, furnitureData.groundPlacementOffset.z);
            Vector3 rotatedOffset = Quaternion.Euler(0, finalRotation, 0) * localOffset;
            spawnPosition += rotatedOffset;

            GameObject furniture = Instantiate(furnitureData.prefab, spawnPosition, Quaternion.identity, transform);
            furniture.transform.rotation = Quaternion.Euler(0, finalRotation, 0);
            furniture.name = $"{furnitureData.prefab.name}_R{(int)finalRotation}_P({startX},{startZ})";

#if UNITY_NETCODE
            NetworkObject netObj = furniture.GetComponent<NetworkObject>();
            if (netObj != null)
            {
                netObj.Spawn(true);
            }
#endif

            placedFurniture.Add(furniture);
        }

        private Vector2Int GetRotatedSize(Vector2Int originalSize, int rotation)
        {
            if (rotation == 90 || rotation == 270)
                return new Vector2Int(originalSize.y, originalSize.x);
            return originalSize;
        }

        private Vector3 GridToWorldPosition(int x, int z)
        {
            return gridOrigin + new Vector3(x * cellSize, 0, z * cellSize);
        }

#if UNITY_NETCODE
        private void OnGenerationStateChanged(bool previous, bool current)
        {
            Debug.Log($"Room generation state: {current}");
        }

        private void OnFurnitureCountChanged(int previous, int current)
        {
            Debug.Log($"Furniture count: {current}");
        }

        public bool IsRoomGenerated => isGenerated.Value;
        public int GetFurniturePlacedCount => furniturePlacedCount.Value;
#else
        public bool IsRoomGenerated => isGenerated;
        public int GetFurniturePlacedCount => furniturePlacedCount;
#endif

        private void OnDrawGizmos()
        {
            if (!showGridGizmos || grid == null) return;

            for (int x = 0; x < gridSize.x; x++)
            {
                for (int z = 0; z < gridSize.y; z++)
                {
                    if (x >= grid.GetLength(0) || z >= grid.GetLength(1)) continue;

                    GridCell cell = grid[x, z];

                    if (cell.isPathZone)
                        Gizmos.color = new Color(1, 0.5f, 0, 0.5f);
                    else if (cell.isOccupied)
                        Gizmos.color = occupiedCellColor;
                    else if (cell.isBufferZone)
                        Gizmos.color = new Color(0.5f, 0, 0.5f, 0.5f);
                    else if (cell.isValid)
                        Gizmos.color = validCellColor;
                    else
                        Gizmos.color = invalidCellColor;

                    Gizmos.DrawCube(cell.worldPosition + Vector3.up * 0.01f,
                        new Vector3(cellSize * 0.9f, 0.02f, cellSize * 0.9f));
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.white;
            Vector3 center = gridOrigin + new Vector3(
                (gridSize.x - 1) * cellSize * 0.5f,
                0,
                (gridSize.y - 1) * cellSize * 0.5f
            );
            Vector3 size = new Vector3(gridSize.x * cellSize, 0.1f, gridSize.y * cellSize);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
