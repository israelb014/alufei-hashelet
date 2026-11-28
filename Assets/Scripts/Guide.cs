using System.Collections.Generic;
using UnityEngine;

namespace Alufei
{
    /// Shows the way to the next target: a trail of light dots on the ground that flow towards it, a tall beam of
    /// light above it, and a big bouncing 3D arrow above the character (or car) that always points at it.
    /// The arrow at the screen edge for targets out of view is drawn by the play screen.
    public class Guide : MonoBehaviour
    {
        readonly List<Transform> dots = new List<Transform>();
        Transform beam, arrow, arrowModel;
        float flow;

        /// beamColour: the track colour (a tall beam of light in it over the target).
        public static Guide Make(Transform world, Color beamColour)
        {
            var g = new GameObject("guide").AddComponent<Guide>();
            g.transform.SetParent(world, false);
            g.beam = Toy.Beam(g.transform, 2.2f, 26, beamColour.A(.6f));
            for (int i = 0; i < 24; i++) g.dots.Add(Toy.FlatGlow(g.transform, Vector3.zero, .6f, Ui.Hex("#FFC23A").A(1f)));
            g.arrow = new GameObject("arrow3d").transform;
            g.arrow.SetParent(g.transform, false);
            // a big glossy white arrow with a soft glow of the track colour inside
            g.arrowModel = Toy.Part(g.arrow, Toy.ArrowMesh(), Ui.Hex("#F2F6FF"), Vector3.zero, Vector3.one * 1.3f, default, .95f, 0, false).transform;
            var core = Toy.Part(g.arrowModel, Toy.ArrowMesh(), beamColour, Vector3.zero, new Vector3(.8f, 1.1f, .8f), default, .5f, 1.6f, false);
            core.transform.localPosition = new Vector3(0, .02f, .02f);
            return g;
        }

        /// path: from the character to the target, along the ground; anchor: where the arrow floats.
        public void Show(IList<Vector3> path, Vector3? goal, Vector3 anchor, float spacing = 1.2f, float arrowSize = 1)
        {
            bool on = goal.HasValue && path != null && path.Count > 1;
            beam.gameObject.SetActive(on);
            arrow.gameObject.SetActive(on);
            if (!on) { foreach (var d in dots) d.gameObject.SetActive(false); return; }
            beam.position = new Vector3(goal.Value.x, goal.Value.y < 3 ? 0 : goal.Value.y - 3, goal.Value.z);

            // the dots flow from the character towards the target
            flow = (flow + Time.deltaTime * 1.6f) % spacing;
            float along = 1.2f + flow;
            int k = 0;
            for (int seg = 0; seg + 1 < path.Count && k < dots.Count; seg++)
            {
                var a = path[seg]; var b = path[seg + 1];
                float len = Vector3.Distance(a, b);
                for (; along < len && k < dots.Count; along += spacing, k++)
                {
                    var t = dots[k];
                    t.gameObject.SetActive(true);
                    t.position = Vector3.Lerp(a, b, along / len) + Vector3.up * .06f;
                    float fadeIn = Mathf.Clamp01((k + 1 - flow / spacing) / 2f);
                    t.localScale = Vector3.one * (.75f + .25f * Mathf.Sin(Time.time * 6 - k * .7f)) * fadeIn;
                }
                along -= len;
            }
            for (; k < dots.Count; k++) dots[k].gameObject.SetActive(false);

            // the 3D arrow above the character points at the target and bounces
            var to = goal.Value - anchor; to.y = 0;
            if (to.sqrMagnitude > .01f) arrow.rotation = Quaternion.Slerp(arrow.rotation, Quaternion.LookRotation(to.normalized) * Quaternion.Euler(-28, 0, 0), 1 - Mathf.Exp(-Time.deltaTime * 10));
            float bounce = Mathf.Abs(Mathf.Sin(Time.time * 3.2f));
            arrow.position = anchor + Vector3.up * (bounce * .45f);
            arrow.localScale = Vector3.one * arrowSize * (1 + .08f * bounce);
        }
    }
}
