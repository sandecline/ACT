using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityARPG.Enemy;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    internal sealed class ExecutionConfig
    {
        internal readonly float Range, EnemyAngle, PlayerAngle, Gap, Damage, Align, Strike, Release, Duration;

        internal ExecutionConfig(JToken token)
        {
            if (token != null && token.Type is not (JTokenType.Null or JTokenType.Object))
                throw new JsonException("execution 应为对象或 null。");
            var f = token as JObject ?? new JObject();
            CheckFields(f, "range", "frontHalfAngle", "facingHalfAngle", "gap", "damage", "align", "thrust", "hold", "recover");
            Range = ReadNumber(f["range"], 0.1f) ?? 1.8f;
            EnemyAngle = ReadNumber(f["frontHalfAngle"], 0, 90) ?? 60;
            PlayerAngle = ReadNumber(f["facingHalfAngle"], 0, 90) ?? 45;
            Gap = ReadNumber(f["gap"], 0.1f) ?? 1.1f;
            Damage = ReadNumber(f["damage"], 0.01f) ?? 180;
            Align = ReadSeconds(f["align"], 0.01f) ?? 0.28f;
            Strike = Align + (ReadSeconds(f["thrust"], 0.01f) ?? 0.18f);
            Release = Strike + (ReadSeconds(f["hold"], 0.01f) ?? 0.18f);
            Duration = Release + (ReadSeconds(f["recover"], 0.01f) ?? 0.42f);
            if (Gap > Range || !(Align < Strike && Strike < Release && Release < Duration))
                throw new JsonException("处决对位距离或动作分段不合法。");
        }
    }

    // 单次破势只开放一轮交互。两方读取同一时钟，命中交给 MeleeExchange 统一发布。
    public sealed class ExecutionAction
    {
        private readonly ExecutionConfig config;
        private readonly EnemyAttackController enemy;
        private readonly DamageReceiver target, player;
        private readonly TargetLockController targetLock;
        private Vector3 start;
        private double began;

        public bool Active { get; private set; }
        public bool Landed { get; private set; }
        public Transform Target => enemy.transform;
        internal Vector3 Direction { get; private set; }
        private float Elapsed => (float)(Time.timeAsDouble - began);
        internal float Align => Mathf.Clamp01(Elapsed / config.Align);
        internal float Thrust => Mathf.InverseLerp(config.Align, config.Strike, Elapsed);
        internal float Withdraw => Mathf.InverseLerp(config.Release, config.Duration, Elapsed);

        internal ExecutionAction(EnemyAttackController source, DamageReceiver victim, DamageReceiver attacker,
            ExecutionConfig settings)
        {
            enemy = source;
            target = victim;
            player = attacker;
            targetLock = player.GetComponent<TargetLockController>();
            config = settings;
        }

        private bool Ready => enemy && enemy.isActiveAndEnabled && target && target.isActiveAndEnabled
            && target.Health.isActiveAndEnabled && target.Health.IsAlive && player && player.isActiveAndEnabled
            && player.Health.isActiveAndEnabled && player.Health.IsAlive;

        internal bool CanBegin()
        {
            if (Active || !Ready || !enemy.Posture.CanExecute(Time.timeAsDouble)
                || (targetLock && targetLock.IsLocked && targetLock.CurrentTarget.transform != Target)) return false;
            var toward = Target.position - player.transform.position;
            if (toward.sqrMagnitude > config.Range * config.Range) return false;
            toward.y = 0;
            return toward.sqrMagnitude > 0.0001f && Vector3.Angle(-Target.forward, toward) <= config.EnemyAngle
                && Vector3.Angle(player.transform.forward, toward) <= config.PlayerAngle && enemy.HasSight();
        }

        internal void Begin()
        {
            start = player.transform.position;
            Direction = Vector3.ProjectOnPlane(Target.position - start, Vector3.up).normalized;
            began = Time.timeAsDouble;
            Active = true;
            Landed = false;
        }

        // 仅给 PlayerMotor 提供水平位移，胶囊碰撞仍由 CharacterController.Move 处理。
        internal Vector3 Step()
        {
            if (!enemy || Landed) return Vector3.zero;
            var end = Target.position - Direction * config.Gap;
            var goal = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, Align));
            return Vector3.ProjectOnPlane(goal - player.transform.position, Vector3.up);
        }

        internal bool Resolve(out DamageNotice notice)
        {
            notice = default;
            if (!Active || Time.timeScale <= 0) return false;
            if (!Landed)
            {
                if (!Ready || !enemy.HasSight() || !enemy.Posture.IsBroken)
                {
                    Cancel();
                    return false;
                }
                if (Elapsed < config.Strike) return false;
                var offset = Vector3.ProjectOnPlane(Target.position - player.transform.position, Vector3.up);
                if ((offset - Direction * config.Gap).sqrMagnitude > 0.01f
                    || !target.TryStageInteraction(config.Damage, out notice))
                {
                    Cancel();
                    return false;
                }
                Landed = true;
            }
            if (Elapsed >= config.Duration) Cancel();
            return notice.HasResult;
        }

        internal void Cancel()
        {
            if (!Active) return;
            Active = false;
            if (enemy && enemy.Posture.IsBroken) enemy.Posture.Rise(Time.timeAsDouble);
        }
    }
}
