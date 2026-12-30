using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityARPG.Combat;
using UnityARPG.Player;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    internal sealed class BossGrabConfig
    {
        internal readonly float Step, Gap, Height, Lift, Impact, Rise, Duration;

        internal BossGrabConfig(JToken token)
        {
            var fields = BossBranchesConfig.ReadObject(token);
            CheckFields(fields, "step", "gap", "height", "lift", "slam", "down", "rise");
            Step = ReadNumber(fields["step"], 0, 1) ?? 0.22f;
            Gap = ReadNumber(fields["gap"], 0.75f, 1.25f) ?? 1.04f;
            Height = ReadNumber(fields["height"], 0.1f, 1) ?? 0.48f;
            Lift = ReadSeconds(fields["lift"], 0.05f) ?? 0.44f;
            Impact = Lift + (ReadSeconds(fields["slam"], 0.05f) ?? 0.2f);
            Rise = Impact + (ReadSeconds(fields["down"], 0.01f) ?? 0.42f);
            Duration = Rise + (ReadSeconds(fields["rise"], 0.05f) ?? 0.52f);
            if (!(Lift < Impact && Impact < Rise && Rise < Duration))
                throw new JsonException("投技的提起、摔落和起身时间必须依次递增。");
        }
    }

    // 抓中只绑定双方。移动由 PlayerMotor 提交，摔落由 MeleeExchange 单独结算一次。
    public sealed class BossGrab
    {
        private readonly BossGrabConfig config;
        private readonly EnemyAttackController enemy;
        private readonly DamageReceiver victim;
        private readonly PlayerAttackController player;
        private readonly PlayerMotor motor;
        private readonly CharacterController body;
        private Vector3 start, hold;
        private double began;
        private float damage;

        internal BossGrab(EnemyAttackController source, DamageReceiver receiver, PlayerAttackController attacks,
            BossGrabConfig settings)
        {
            enemy = source;
            victim = receiver;
            player = attacks;
            config = settings;
            motor = player.GetComponent<PlayerMotor>();
            body = player.GetComponent<CharacterController>();
        }

        public bool Active { get; private set; }
        public bool Landed { get; private set; }
        private float Elapsed => (float)(Time.timeAsDouble - began);
        internal float Lift => Mathf.SmoothStep(0, 1, Elapsed / config.Lift);
        internal float Slam => Mathf.InverseLerp(config.Lift, config.Impact, Elapsed);
        internal float Rise => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(config.Rise, config.Duration, Elapsed));
        internal Vector3 Facing => -enemy.transform.forward;
        internal Vector3 GripPoint => victim.transform.position + Vector3.up * (0.93f - 0.52f * Slam)
            + Facing * 0.18f;
        private bool Ready => enemy && enemy.isActiveAndEnabled && player && player.isActiveAndEnabled
            && player.Exchange && player.Exchange.isActiveAndEnabled && victim && victim.isActiveAndEnabled
            && victim.Health.isActiveAndEnabled && victim.Health.IsAlive && motor && motor.isActiveAndEnabled
            && body && body.enabled;

        internal bool TryCatch(float amount, double time)
        {
            if (Active || !Ready || player.IsExecuting || enemy.CurrentStrike != BossStrike.Grab
                || !enemy.HasSight()) return false;
            player.Healing.Advance(time);
            player.CancelAttack();
            player.InterruptDodge();
            motor.StopPlanarMotion();
            start = player.transform.position;
            hold = enemy.transform.position + enemy.transform.forward * config.Gap - enemy.transform.right * 0.29f;
            hold.y = start.y;
            began = Time.timeAsDouble;
            damage = amount;
            Landed = false;
            Active = true;
            return true;
        }

        internal Vector3 Displacement()
        {
            var goal = Vector3.Lerp(start, hold, Mathf.SmoothStep(0, 1, Lift * 2));
            goal.y += config.Height * Lift * (1 - Slam * Slam);
            return goal - player.transform.position;
        }

        internal bool Resolve(out DamageNotice notice)
        {
            notice = default;
            if (!Active || Time.timeScale <= 0) return false;
            if (!Ready || (!Landed && !enemy.HasSight()))
            {
                Cancel();
                return false;
            }
            if (!Landed && Elapsed >= config.Impact)
            {
                var error = player.transform.position - hold;
                if (Mathf.Abs(error.y) > 0.1f || Vector3.ProjectOnPlane(error, Vector3.up).sqrMagnitude > 0.04f
                    || !victim.TryStageInteraction(damage, out notice))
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
            Release();
            if (enemy) enemy.EndGrab();
        }

        internal void Release()
        {
            if (!Active) return;
            Active = false;
            if (motor && !Landed) motor.LandFromGrab(start.y);
        }
    }
}
