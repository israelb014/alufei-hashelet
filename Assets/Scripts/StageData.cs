using System.Collections.Generic;
using UnityEngine;

namespace Alufei
{
    /// Everything the gameplay needs from a hand-composed stage scene: the markers for targets, the path and route,
    /// obstacles and limits. Written by the world composer in the editor, read at runtime.
    public class StageData : MonoBehaviour
    {
        public int track, index;
        public Vector3 start;
        public float bound;
        public List<Vector3> path = new List<Vector3>(), route = new List<Vector3>(), corners = new List<Vector3>();
        public List<Vector3> stars = new List<Vector3>(), butterflies = new List<Vector3>();
        public List<Vector4> sway = new List<Vector4>();        // x, y, z, yaw
        public List<string> swayModels = new List<string>();
        public List<Vector4> circles = new List<Vector4>();     // x, y, z, radius
        public List<Bounds> boxes = new List<Bounds>();
        public List<bool> mazeEast = new List<bool>(), mazeNorth = new List<bool>();
        public bool hasChest;
        public Vector3 chest;
        public List<Vector3> trackPts = new List<Vector3>();
        public float width;
        public List<Vector4> cheers = new List<Vector4>();      // x, y, z, yaw
        public List<string> cheerModels = new List<string>();
        public List<Vector3> stands = new List<Vector3>(), stalls = new List<Vector3>();
        public List<Vector4> glows = new List<Vector4>();   // x, y, z, size
        public List<Color> glowColors = new List<Color>();
    }
}
