using UnityEngine;

namespace ProceduralFurniture
{
    public class PathBlocker : MonoBehaviour
    {
        [Header("Path Settings")]
        [Tooltip("How many grid cells the path should extend (0 = extend to wall)")]
        public int pathLength = 5;

        [Tooltip("How many grid cells to block on each side (0 = no side blocking)")]
        public int sideBuffer = 0;

        [Tooltip("Offset from the transform position for the path anchor point")]
        public Vector3 anchorOffset = Vector3.zero;

        [Tooltip("Use custom direction instead of transform.forward")]
        public bool useCustomDirection = false;

        [Tooltip("Custom path direction (only used if useCustomDirection is true)")]
        public PathDirection customDirection = PathDirection.Forward;

        [Header("Y-Level Filtering")]
        [Tooltip("Only affect grids at this Y level (±tolerance). If 0, uses transform.position.y")]
        public float targetYLevel = 0f;

        [Tooltip("Y-axis tolerance for grid matching")]
        public float yTolerance = 0.5f;

        [Tooltip("Auto-set Y level from transform position")]
        public bool autoSetYLevel = true;

        [Header("Detection")]
        public LayerMask wallLayer;
        public float maxRaycastDistance = 100f;

        [Header("Debug Visualization")]
        public bool debugDraw = true;
        public Color pathColor = new Color(1, 0.5f, 0, 0.5f);

        public enum PathDirection
        {
            Forward,
            Back,
            Right,
            Left
        }

        private void Start()
        {
            if (autoSetYLevel)
            {
                targetYLevel = transform.position.y;
            }
        }

        public Vector3 GetPathDirection()
        {
            if (useCustomDirection)
            {
                switch (customDirection)
                {
                    case PathDirection.Forward: return Vector3.forward;
                    case PathDirection.Back: return Vector3.back;
                    case PathDirection.Right: return Vector3.right;
                    case PathDirection.Left: return Vector3.left;
                }
            }
            return transform.forward;
        }

        public Vector3 GetAnchorPosition()
        {
            return transform.position + anchorOffset;
        }

        public bool IsAtYLevel(float gridYLevel)
        {
            float yLevel = autoSetYLevel ? GetAnchorPosition().y : targetYLevel;
            return Mathf.Abs(gridYLevel - yLevel) <= yTolerance;
        }

        private void OnDrawGizmos()
        {
            if (!debugDraw) return;

            Vector3 direction = GetPathDirection();
            Vector3 anchorPos = GetAnchorPosition();

            Gizmos.color = new Color(1, 1, 0, 0.1f);
            Gizmos.DrawCube(anchorPos, new Vector3(1f, 0.1f, 1f));

            if (anchorOffset != Vector3.zero)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(transform.position, anchorPos);
                Gizmos.DrawWireSphere(transform.position, 0.15f);
            }

            Gizmos.color = Color.blue;
            Gizmos.DrawRay(anchorPos, direction * 2f);

            Vector3 arrowTip = anchorPos + direction * 2f;
            Vector3 right = Vector3.Cross(direction, Vector3.up).normalized * 0.3f;
            Vector3 back = -direction * 0.5f;
            Gizmos.DrawLine(arrowTip, arrowTip + back + right);
            Gizmos.DrawLine(arrowTip, arrowTip + back - right);

            RaycastHit hit;
            if (Physics.Raycast(anchorPos, direction, out hit, maxRaycastDistance, wallLayer))
            {
                Gizmos.color = pathColor;
                float distance = Vector3.Distance(anchorPos, hit.point);
                float actualLength = pathLength > 0 ? Mathf.Min(pathLength, distance) : distance;
                Vector3 endPoint = anchorPos + direction * actualLength;
                Gizmos.DrawLine(anchorPos, endPoint);
                Gizmos.DrawWireSphere(endPoint, 0.3f);

                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(hit.point, 0.2f);
            }
            else
            {
                Gizmos.color = Color.red;
                Vector3 endPoint = anchorPos + direction * 5f;
                Gizmos.DrawLine(anchorPos, endPoint);
                Gizmos.DrawWireCube(endPoint, Vector3.one * 0.5f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!debugDraw) return;

            Vector3 anchorPos = GetAnchorPosition();
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(anchorPos, 0.5f);

            float yLevel = autoSetYLevel ? anchorPos.y : targetYLevel;
            Vector3 pos = anchorPos;
            pos.y = yLevel;

            Gizmos.color = new Color(1, 1, 0, 0.3f);
            Gizmos.DrawCube(pos, new Vector3(2f, yTolerance * 2f, 2f));

            #if UNITY_EDITOR
            Vector3 direction = GetPathDirection();
            string dirLabel = useCustomDirection ? customDirection.ToString() : "Transform Forward";
            string yLevelLabel = $"Y: {yLevel:F1} (±{yTolerance:F1})";
            UnityEditor.Handles.Label(anchorPos + Vector3.up, $"{dirLabel}\n{yLevelLabel}");
            #endif
        }

        [ContextMenu("Set Y Level from Position")]
        private void SetYLevelFromPosition()
        {
            targetYLevel = transform.position.y;
            autoSetYLevel = false;
        }

        [ContextMenu("Rotate Path 90° Clockwise")]
        private void RotateClockwise()
        {
            if (useCustomDirection)
            {
                customDirection = customDirection switch
                {
                    PathDirection.Forward => PathDirection.Right,
                    PathDirection.Right => PathDirection.Back,
                    PathDirection.Back => PathDirection.Left,
                    PathDirection.Left => PathDirection.Forward,
                    _ => customDirection
                };
            }
            else
            {
                transform.Rotate(0, 90, 0);
            }
        }

        [ContextMenu("Rotate Path 90° Counter-Clockwise")]
        private void RotateCounterClockwise()
        {
            if (useCustomDirection)
            {
                customDirection = customDirection switch
                {
                    PathDirection.Forward => PathDirection.Left,
                    PathDirection.Left => PathDirection.Back,
                    PathDirection.Back => PathDirection.Right,
                    PathDirection.Right => PathDirection.Forward,
                    _ => customDirection
                };
            }
            else
            {
                transform.Rotate(0, -90, 0);
            }
        }
    }
}
