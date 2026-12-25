using System.Collections.Generic;
using UnityEngine;

internal sealed class LaserPatrol
{
    const float Radius = .13f;
    const float Tau = Mathf.PI * 2f;
    readonly List<Emitter> emitters = new List<Emitter>(35);
    readonly Material beamMaterial;
    readonly float floor, midHeight;
    float time;
    float altitude = 6.8f;

    enum Pattern { Strafe, Scan, Pincer, Cross, Lift }

    sealed class Drone
    {
        readonly Transform root, airframe;
        public readonly Transform muzzle;

        public Drone(GameObject prefab, Transform parent, float angle, float scale = 1f)
        {
            root = Object.Instantiate(prefab, parent).transform;
            root.name = "Sentinel";
            root.localScale = Vector3.one * scale;
            airframe = root.Find("Airframe");
            Transform gun = root.Find("Gimbal");
            gun.localRotation = Quaternion.Euler(0f, 0f, angle);
            muzzle = gun.Find("Muzzle");
        }

        public void Fly(Vector3 position, float bank, float pitch)
        {
            root.position = position;
            airframe.localRotation = Quaternion.Euler(pitch, 0f, bank);
        }
    }

    sealed class Emitter
    {
        readonly Drone source, receiver;
        readonly LineRenderer beam;
        readonly Pattern pattern;
        readonly float lane, z, phase, sign;
        Vector3 previous, a, b;

        public Emitter(GameObject prefab, Transform group, Material material, Pattern pattern,
                       int index, float spacing, float depth, float width)
        {
            this.pattern = pattern;
            bool across = pattern == Pattern.Scan || pattern == Pattern.Lift || width < 1.1f;
            lane = (index - 3) * (across ? 10f : spacing);
            z = depth;
            phase = index * 1.17f;
            sign = index % 2 == 0 ? 1f : -1f;
            float size = across ? 1f : Mathf.Min(1f, width / 1.8f);
            source = new Drone(prefab, group, across ? 90f : 0f, size);
            if (across) receiver = new Drone(prefab, group, -90f);

            beam = new GameObject("Laser").AddComponent<LineRenderer>();
            beam.transform.SetParent(group, false);
            beam.sharedMaterial = material;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.useWorldSpace = true;
            beam.widthMultiplier = 1.04f;
            beam.positionCount = 2;
        }

        float Offset(float t)
        {
            switch (pattern)
            {
                case Pattern.Strafe: return 4.5f * Mathf.Sin(Tau * t / 3.65f);
                case Pattern.Scan:   return 5.5f * Mathf.Sin(Tau * t / 4.15f + .8f);
                case Pattern.Pincer: return 3.35f * Mathf.Sin(Tau * t / 3.55f)
                                           + sign * 1.3f * Mathf.Sin(Tau * t / 2.55f);
                case Pattern.Cross:  return 4.15f * Mathf.Sin(Tau * t / 3.55f + 1.5f)
                                           + sign * .95f * Mathf.Sin(Tau * t / 2.9f);
                default:             return 5.2f * Mathf.Sin(Tau * t / 4.6f - .45f);
            }
        }

        public void Place(float time, float altitude, float floor, float midHeight)
        {
            float shift = Offset(time);
            float drift = Mathf.Sin(time * 3.6f + phase);
            float pitch = 4f * Mathf.Sin(time * 2.7f + phase);
            if (receiver == null)
            {
                float bank = Mathf.Clamp((shift - Offset(time + .05f)) * 27f, -14f, 14f);
                source.Fly(new Vector3(lane + shift, altitude + drift * .28f, z), bank, pitch);
            }
            else
            {
                float y = midHeight + lane + shift;
                float edge = (pattern == Pattern.Lift ? 33f : 28f) + drift * .36f;
                source.Fly(new Vector3(-edge, y, z), -6 + drift * 3f, pitch);
                receiver.Fly(new Vector3(edge, y, z), 6 - drift * 3f, -pitch);
            }

            previous = a;
            a = source.muzzle.position;
            b = receiver == null ? new Vector3(a.x, floor, z) : receiver.muzzle.position;
            beam.SetPosition(0, a);
            beam.SetPosition(1, b);
        }

        public bool Crossed(Vector3 origin, Vector3 travel, float radius, float height)
        {
            if (Mathf.Abs(z - origin.z) > Mathf.Abs(travel.z) + radius + Radius) return false;
            bool vertical = receiver == null;
            Vector3 move = vertical ? Vector3.right * (a.x - previous.x)
                                    : Vector3.up * (a.y - previous.y);
            Vector3 span = b - a;
            if (vertical) span = -span;
            var target = new Bounds((a + b) * .5f - move,
                span + Vector3.up * Mathf.Max(0, height - 2f * radius));
            float reach = radius + Radius;
            Vector3 relative = travel - move;
            if (target.SqrDistance(origin) <= reach * reach ||
                target.SqrDistance(origin + relative) <= reach * reach) return true;

            var broad = target;
            broad.Expand(2f * reach);
            if (!broad.Contains(origin) && (!broad.IntersectRay(new Ray(origin, relative), out float entry)
                || entry > relative.magnitude)) return false;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 12; i++)
            {
                float t = (lo + hi) * .5f;
                Vector3 q = origin + relative * t;
                Vector3 delta = q - target.ClosestPoint(q);
                if (delta.sqrMagnitude <= reach * reach) return true;
                if (Vector3.Dot(delta, relative) < 0f) lo = t;
                else hi = t;
            }
            return false;
        }
    }

    public LaserPatrol(float floor, float height, (float depth, float width)[] lanes)
    {
        this.floor = floor;
        midHeight = floor + height * .5f;
        beamMaterial = new Material(Resources.Load<Shader>("LaserBeam"));
        var prefab = Resources.Load<GameObject>("LaserDrone/Sentinel");
        void Formation((float depth, float width) lane, Pattern pattern, float spacing, float stagger = 0f)
        {
            var group = new GameObject("Patrol - " + pattern).transform;
            float depth = lane.depth + stagger;
            group.position = Vector3.forward * depth;
            for (int i = 0; i < 7; i++)
            {
                var e = new Emitter(prefab, group, beamMaterial, pattern, i, spacing, depth, lane.width);
                e.Place(0f, altitude, floor, midHeight);
                emitters.Add(e);
            }
        }
        Formation(lanes[0], Pattern.Strafe, 8.4f);
        Formation(lanes[1], Pattern.Scan, 10f);
        Formation(lanes[2], Pattern.Pincer, 7.5f);
        Formation(lanes[3], Pattern.Cross, 7.7f);
        Formation(lanes[3], Pattern.Lift, 10f, Mathf.Min(lanes[3].width * .5f - .2f, 1.4f));
    }

    public bool Advance(CharacterController player, Vector3 before)
    {
        float dt = Time.deltaTime;
        time += dt;
        Vector3 origin = before + player.center;
        Vector3 travel = player.transform.position - before;
        float y = origin.y + travel.y;
        altitude = Mathf.Max(y + 3.8f, Mathf.Lerp(altitude, y + 5.8f, 1f - Mathf.Exp(-2f * dt)));
        float radius = player.radius, height = player.height;
        bool hit = false;
        foreach (var e in emitters)
        {
            e.Place(time, altitude, floor, midHeight);
            if (!hit) hit = e.Crossed(origin, travel, radius, height);
        }
        return hit;
    }

    public void Release() => Object.Destroy(beamMaterial);
}
