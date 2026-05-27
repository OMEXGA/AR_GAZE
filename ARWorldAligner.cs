using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace GazeTracking
{
    public class ARWorldAligner : MonoBehaviour
    {
        [Header("AR References")]
        [Tooltip("The AR Plane Manager in your scene (usually on the XR Origin). If left null, it will search for it automatically.")]
        public ARPlaneManager planeManager;

        [Header("Virtual World Setup")]
        [Tooltip("Add your virtual Floor and the three machine GameObjects here (e.g. Floor, CNC machine tool 2, maya2sketchfab, maszyna_parowa_animacja).")]
        public List<GameObject> virtualObjects = new List<GameObject>();

        [Header("Settings")]
        [Tooltip("If true, turns off floor plane visuals and stops tracking new planes after your virtual world is placed.")]
        public bool disablePlanesAfterAlignment = true;

        private bool isAligned = false;

        private void Awake()
        {
            // Auto-detect ARPlaneManager if not assigned
            if (planeManager == null)
            {
                planeManager = GetComponent<ARPlaneManager>();
            }

            if (planeManager == null)
            {
                planeManager = FindFirstObjectByType<ARPlaneManager>();
            }

            // If the user hasn't assigned objects, let's automatically find them in the scene by their names!
            if (virtualObjects.Count == 0)
            {
                string[] targetNames = { "Floor", "CNC machine tool 2", "maya2sketchfab", "maszyna_parowa_animacja" };
                foreach (string tName in targetNames)
                {
                    GameObject foundObj = GameObject.Find(tName);
                    if (foundObj != null)
                    {
                        virtualObjects.Add(foundObj);
                        Debug.Log($"[ARWorldAligner] Automatically found and registered scene object: '{tName}'");
                    }
                }
            }

            // Immediately deactivate all virtual objects at start so they don't float in mid-air
            foreach (GameObject obj in virtualObjects)
            {
                if (obj != null)
                {
                    obj.SetActive(false);
                }
            }

            if (planeManager == null)
            {
                Debug.LogError("[ARWorldAligner] ARPlaneManager not found! Make sure you have an ARPlaneManager in your scene (usually attached to the XR Origin).");
            }
        }

        private void Update()
        {
            // If already aligned, do nothing
            if (isAligned) return;

            // Check if any horizontal plane has been detected by AR Foundation
            if (planeManager != null && planeManager.enabled && planeManager.trackables.count > 0)
            {
                foreach (var plane in planeManager.trackables)
                {
                    // Check if plane is a horizontal upward plane (floor)
                    if (plane.alignment == PlaneAlignment.HorizontalUp)
                    {
                        AlignWorldToFloorPlane(plane);
                        break;
                    }
                }
            }
        }

        private void AlignWorldToFloorPlane(ARPlane floorPlane)
        {
            isAligned = true;
            Debug.Log($"[ARWorldAligner] Physical floor detected! Aligning virtual environment to real plane center: {floorPlane.center}");

            // Create a dynamic root anchor placed at the real floor plane center
            GameObject worldRoot = new GameObject("AR_AlignedVirtualWorld_Anchor");
            worldRoot.transform.position = floorPlane.center;
            worldRoot.transform.rotation = floorPlane.transform.rotation;

            // Parent each virtual object (Floor, CNC, Robot Arm, Watt Engine) to this new anchor
            // keeping their relative local offsets exactly as configured in the Unity Editor!
            foreach (GameObject obj in virtualObjects)
            {
                if (obj != null)
                {
                    obj.transform.SetParent(worldRoot.transform, false);
                    obj.SetActive(true);
                }
            }

            // Clean up the AR visualizers once placed
            if (disablePlanesAfterAlignment)
            {
                planeManager.enabled = false;
                
                // Hide existing tracked plane renderers
                foreach (var plane in planeManager.trackables)
                {
                    plane.gameObject.SetActive(false);
                }
            }

            // Trigger a gorgeous success chime or feedback through the GazeTracker if available
            GazeTracker tracker = FindFirstObjectByType<GazeTracker>();
            if (tracker != null)
            {
                // Play a synthesized confirmation chime
                AudioSource audio = tracker.GetComponent<AudioSource>();
                if (audio == null)
                {
                    audio = tracker.gameObject.AddComponent<AudioSource>();
                }
                audio.PlayOneShot(CreateActivationPing());
            }
        }

        // Programmatic synth sound for holographic world activation
        private AudioClip CreateActivationPing()
        {
            int frequency = 44100;
            float duration = 0.4f;
            int sampleLength = (int)(frequency * duration);
            float[] samples = new float[sampleLength];

            for (int i = 0; i < sampleLength; i++)
            {
                float t = (float)i / frequency;
                float envelope = Mathf.Exp(-t * 6.0f);
                
                // Futuristic upward synth sweep
                float sweepFreq = 600.0f + (t * 1200.0f); 
                samples[i] = Mathf.Sin(2 * Mathf.PI * sweepFreq * t) * 0.4f * envelope;
            }

            AudioClip clip = AudioClip.Create("WorldActivationPing", sampleLength, 1, frequency, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
