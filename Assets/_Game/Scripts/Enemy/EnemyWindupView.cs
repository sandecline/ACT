using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityARPG.Enemy
{
    // 从已采样的武器或手部读取位置。蓄力沿刀锋推进，短尾迹只记录实际扫过的空间。
    internal sealed class EnemyWindupView
    {
        private readonly Transform blade;
        private readonly LineRenderer edge, trail;
        private readonly MaterialPropertyBlock tint = new();
        private readonly Vector3[] points = new Vector3[16];
        private readonly double[] times = new double[16];
        private int count;
        private ulong sequence;

        internal EnemyWindupView(Transform parent, Transform blade, Material material)
        {
            this.blade = blade;
            edge = CreateLine("WindupEdge", parent, material);
            trail = CreateLine("SwingTrail", parent, material);
            trail.startWidth = 0;
            trail.endWidth = 0.073f;
        }

        private static LineRenderer CreateLine(string name, Transform parent, Material material)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, false);
            var line = node.AddComponent<LineRenderer>();
            line.enabled = false;
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.generateLightingData = true;
            line.numCapVertices = 3;
            line.numCornerVertices = 3;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        internal void Sample(EnemyAttackController attack, BossRig rig)
        {
            if (attack.Phase is not (AttackPhase.Windup or AttackPhase.Active) || attack.GroundBurst)
            {
                Clear();
                return;
            }
            if (Time.deltaTime <= 0) return;
            if (sequence != attack.AttackSequence)
            {
                Clear();
                sequence = attack.AttackSequence;
            }
            var casting = attack.CurrentStrike is BossStrike.BloodMoon or BossStrike.Rift;
            var close = attack.CurrentStrike is BossStrike.Grab or BossStrike.Shoulder;
            var origin = rig != null ? rig.Sword.position : blade.position - blade.forward * (blade.lossyScale.z * 0.5f);
            var tip = rig != null ? rig.Tip : blade.position + blade.forward * (blade.lossyScale.z * 0.5f);
            if (close)
            {
                var body = attack.transform;
                tip = attack.CurrentStrike == BossStrike.Grab && rig != null
                    ? rig.FreeHand : body.TransformPoint(-0.32f, 1.27f, 0.42f);
                origin = tip - (body.right * 0.12f + body.forward * 0.22f);
            }
            var active = attack.Phase == AttackPhase.Active;
            var remaining = active ? 0 : attack.Timing.Windup - attack.Elapsed;
            var release = 1 - Mathf.Clamp01(remaining / Mathf.Min(0.19f, attack.Timing.Windup));
            var intensity = active ? 1 - attack.PhaseProgress * 0.65f : 0.2f + attack.PhaseProgress * 0.35f + release * 0.45f;
            var color = close ? new Color(2.9f, 0.6f, 3.6f)
                : casting ? new Color(1.8f, 0.72f, 4.5f) : new Color(0.33f, 2.5f, 4.4f);
            tint.SetColor("_BaseColor", color * intensity);
            edge.SetPropertyBlock(tint);
            edge.enabled = true;
            edge.startWidth = (close ? 0.11f : 0.065f) + 0.12f * intensity;
            edge.endWidth = close ? 0.19f : 0.078f + 0.052f * intensity;
            var normal = Vector3.Cross(tip - origin, Vector3.up).normalized;
            // 把高光放在剑刃外侧，避免前摇在宽剑内部不可见。
            var offset = close ? Vector3.zero : normal * 0.045f;
            edge.SetPosition(0, Vector3.Lerp(origin, tip, close ? 0 : 0.68f - intensity * 0.49f) + offset);
            edge.SetPosition(1, tip + offset);
            if (!close && remaining < 0.09f) Trace(tip + offset);
        }

        private void Trace(Vector3 tip)
        {
            var now = Time.timeAsDouble;
            var start = count == points.Length ? 1 : 0;
            while (start < count && now - times[start] > 0.085) start++;
            count -= start;
            if (start > 0)
            {
                System.Array.Copy(times, start, times, 0, count);
                System.Array.Copy(points, start, points, 0, count);
            }
            times[count] = now;
            points[count++] = tip;
            trail.enabled = count > 1;
            trail.SetPropertyBlock(tint);
            trail.positionCount = count;
            trail.SetPositions(points);
        }

        internal void Clear()
        {
            count = 0;
            edge.enabled = trail.enabled = false;
        }
    }
}
