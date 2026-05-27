using UnityEngine;

namespace GazeTracking
{
    [SelectionBase]
    public class GazeTarget : MonoBehaviour
    {
        [Tooltip("The name of the machine matching the Google Sheet columns (e.g., 'CNC', 'Robot Arm', 'Watt Engine').")]
        public string machineName = "CNC";

        [Tooltip("Optional custom collider. If left null, it will search for a collider on this GameObject or its children.")]
        public Collider targetCollider;

        private void Awake()
        {
            // If no collider is specified, search for one on this object or its children
            if (targetCollider == null)
            {
                targetCollider = GetComponentInChildren<Collider>();
            }

            // If still no collider is found, let's automatically add a BoxCollider to make it interactable
            if (targetCollider == null)
            {
                Debug.LogWarning($"[GazeTarget] No collider found on '{gameObject.name}'. Automatically adding a BoxCollider so it can be detected by raycasting.", this);
                targetCollider = gameObject.AddComponent<BoxCollider>();
            }
        }
    }
}
