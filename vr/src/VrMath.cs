using UnityEngine;

namespace PlanetbaseVR
{
    public static class VrMath
    {
        public static Vector2 Deadzone(Vector2 value, float deadzone)
        {
            float length = value.magnitude;
            if (length <= deadzone) return Vector2.zero;
            return value / length * Mathf.Clamp01((length - deadzone) / (1f - deadzone));
        }

        // The panel's front faces the player; local +z points away from the player.
        public static bool PanelHit(Ray ray, Matrix4x4 worldToPanel, float width,
            float height, out Vector2 uv, out float distance)
        {
            uv = Vector2.zero;
            distance = 0f;
            Vector3 start = worldToPanel.MultiplyPoint3x4(ray.origin);
            Vector3 direction = worldToPanel.MultiplyVector(ray.direction);
            if (direction.z <= 0.00001f || start.z >= 0f) return false;
            float t = -start.z / direction.z;
            Vector3 hit = start + direction * t;
            uv = new Vector2(hit.x / width + 0.5f, hit.y / height + 0.5f);
            distance = t;
            return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
        }

        public static Vector3 Flight(Vector2 stick, Quaternion heading, float speed, float seconds)
        {
            return heading * new Vector3(stick.x, 0f, stick.y) * speed * Mathf.Clamp(seconds, 0f, 0.25f);
        }

        public static Quaternion FlightHeading(bool controllerRelative, Quaternion head, Quaternion hand)
        {
            return controllerRelative ? hand : head;
        }

        public static bool RaisedWrist(Vector3 head, Quaternion look, Vector3 hand, bool wasVisible)
        {
            Vector3 relative = Quaternion.Inverse(look) * (hand - head);
            float distance = relative.magnitude;
            // Different entry/exit thresholds prevent flicker near chest height.
            return distance > 0.08f && distance < (wasVisible ? 1.6f : 1.35f)
                && hand.y - head.y > (wasVisible ? -0.52f : -0.38f)
                && relative.z / distance > (wasVisible ? 0.10f : 0.25f);
        }

        public static float FlightSpeed(float baseSpeed, float altitude, float doublingHeight, float maximum)
        {
            return Mathf.Min(Mathf.Max(baseSpeed, maximum),
                baseSpeed * (1f + Mathf.Max(0f, altitude) / Mathf.Max(1f, doublingHeight)));
        }

        // Source is in native IMGUI pixels (origin at top left); returned UV
        // uses the bottom-left origin of the captured texture and mouse bridge.
        public static Vector2 SourceUv(Rect source, Vector2 tileUv, float screenWidth, float screenHeight)
        {
            return new Vector2((source.x + source.width * tileUv.x) / screenWidth,
                1f - (source.y + source.height * (1f - tileUv.y)) / screenHeight);
        }
    }
}
