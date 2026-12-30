using UnityEngine;

namespace UnityARPG.Enemy
{
    // 当前练习场为平地。使用敌人原有胶囊扫掠，不替换生命、受击和锁定绑定的碰撞体。
    internal sealed class BossMotor
    {
        private const float Margin = 0.02f;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly CapsuleCollider body;
        private readonly Transform root;
        private readonly LayerMask terrain;
        private readonly Vector3 spawn;
        private readonly Quaternion rotation;
        private float lift;

        internal BossMotor(CapsuleCollider body, LayerMask terrain)
        {
            this.body = body;
            root = body.transform;
            this.terrain = terrain;
            spawn = root.position;
            rotation = root.rotation;
        }

        internal void Reset()
        {
            lift = 0;
            root.SetPositionAndRotation(spawn, rotation);
            Physics.SyncTransforms();
        }

        internal bool Turn(Vector3 direction, float degrees)
        {
            var target = Quaternion.LookRotation(direction, Vector3.up);
            root.rotation = Quaternion.RotateTowards(root.rotation, target, degrees);
            return Quaternion.Angle(root.rotation, target) < 0.1f;
        }

        internal void SetLift(float height)
        {
            if (height == lift) return;
            var rise = height - lift;
            if (rise > 0)
            {
                var scale = root.lossyScale;
                var radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                var top = root.TransformPoint(body.center) + Vector3.up *
                    Mathf.Max(0, 0.5f * body.height * Mathf.Abs(scale.y) - radius);
                if (Physics.SphereCast(top, radius, Vector3.up, out var hit, rise + Margin,
                    terrain, QueryTriggerInteraction.Ignore))
                    rise = Mathf.Max(0, hit.distance - Margin);
            }
            root.position += Vector3.up * rise;
            lift += rise;
            Physics.SyncTransforms();
        }

        internal bool Advance(Vector3 direction, float distance)
        {
            if (body == null || !body.enabled || distance <= 0) return false;
            var scale = root.lossyScale;
            var radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            var center = root.TransformPoint(body.center);
            var shaft = Mathf.Max(0, 0.5f * body.height * Mathf.Abs(scale.y) - radius);
            var top = center + Vector3.up * shaft;
            // 跳劈保留脚下落地空间，避免越过矮墙或落在玩家胶囊上。
            var bottom = center - Vector3.up * (shaft + lift) + Vector3.up * Margin;
            var count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction, hits, distance + Margin,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // 结果未排序，容量耗尽时宁可原地等待，也不能误用不完整的最近距离。
            if (count == hits.Length) return false;
            for (var i = 0; i < count; i++)
            {
                var other = hits[i].collider;
                if (other == body || other.transform.IsChildOf(root)) continue;
                distance = Mathf.Min(distance, hits[i].distance - Margin);
            }
            if (distance < 0.00001f) return false;
            var next = root.position + direction * distance;
            if (!Physics.Raycast(next + Vector3.up * (0.1f - lift), Vector3.down, out var ground, 0.2f,
                    terrain, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.99f) return false;

            root.position = next;
            // 工程关闭了自动同步。玩家移动和双方近战采集需要本帧的新胶囊位置。
            Physics.SyncTransforms();
            return true;
        }
    }
}
