using UnityEngine;

namespace ProceduralFurniture
{
    [System.Serializable]
    public class GridCell
    {
        public Vector2Int gridPosition;
        public Vector3 worldPosition;
        public bool isValid;
        public bool isOccupied;
        public bool isPathZone;
        public bool isBufferZone;

        #if UNITY_EDITOR
        public PathBlocker sourceBlocker;
        #endif
    }
}
