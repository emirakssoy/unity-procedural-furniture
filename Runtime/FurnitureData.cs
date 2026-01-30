using UnityEngine;

namespace ProceduralFurniture
{
    [CreateAssetMenu(fileName = "New Furniture", menuName = "Procedural Furniture/Furniture Data")]
    public class FurnitureData : ScriptableObject
    {
        [Header("Basic Settings")]
        public GameObject prefab;
        public Vector2Int gridSize = Vector2Int.one;
        public float rotationStep = 90f;
        public bool allowRotation = true;
        public Vector3 groundPlacementOffset;

        [Range(0f, 1f)]
        public float spawnProbability = 1f;

        [Header("Spawn Count Settings")]
        [Tooltip("Minimum number of this furniture to spawn (-1 = no minimum)")]
        public int minSpawnCount = -1;

        [Tooltip("Maximum number of this furniture to spawn (-1 = no maximum)")]
        public int maxSpawnCount = -1;

        [Tooltip("Minimum distance from walls (in grid units)")]
        public int minDistanceFromWalls = 0;

        [Header("Placement Rules")]
        [Tooltip("Furniture must be placed against a wall")]
        public bool requiresWall = false;

        [Tooltip("Furniture cannot be placed against a wall")]
        public bool avoidWalls = false;

        [Tooltip("Minimum distance from other furniture (in grid units)")]
        public int minDistanceFromOtherFurniture = 0;

        [Header("Wall Rotation Settings")]
        [Tooltip("Automatically rotate furniture based on which wall it's against")]
        public bool autoRotateToWall = true;

        [Tooltip("How the furniture should orient relative to the wall")]
        public WallRotationMode rotationMode = WallRotationMode.FaceAway;

        [Header("Furniture Orientation")]
        [Tooltip("Which local direction of the prefab is considered the FRONT")]
        public FurnitureFacing facingMode = FurnitureFacing.ForwardIsFront;

        [Tooltip("Custom front direction (only used if facingMode = Custom)")]
        public Vector3 customFrontDirection = Vector3.forward;

        public Vector3 GetFrontDirection()
        {
            switch (facingMode)
            {
                case FurnitureFacing.ForwardIsFront:
                    return Vector3.forward;
                case FurnitureFacing.BackwardIsFront:
                    return Vector3.back;
                case FurnitureFacing.RightIsFront:
                    return Vector3.right;
                case FurnitureFacing.LeftIsFront:
                    return Vector3.left;
                case FurnitureFacing.Custom:
                    return customFrontDirection.normalized;
                default:
                    return Vector3.forward;
            }
        }

        public float GetFrontDirectionAngleOffset()
        {
            Vector3 frontDir = GetFrontDirection();
            return Vector3.SignedAngle(Vector3.forward, frontDir, Vector3.up);
        }
    }

    public enum WallRotationMode
    {
        FaceAway,
        FaceToward,
        Perpendicular,
        Custom
    }

    public enum FurnitureFacing
    {
        ForwardIsFront,
        BackwardIsFront,
        RightIsFront,
        LeftIsFront,
        Custom
    }
}
