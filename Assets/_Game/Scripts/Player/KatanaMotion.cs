using UnityARPG.Combat;
using UnityEngine;

namespace UnityARPG.Player
{
    // 战斗时钟决定每个动作的阶段。已行走距离决定步态，不从姿态反推命中或位移。
    internal sealed class KatanaMotion
    {
        private readonly PlayerAttackController attacks;
        private readonly PlayerMotor motor;
        private readonly PlayerHitReaction reaction;
        private readonly PlayerDodgeController dodge;
        private Vector3 previous, direction;
        private float cycle, moving, pace, breath;
        private KatanaPose pose = KatanaPose.Guard;

        internal KatanaMotion(PlayerAttackController controller)
        {
            attacks = controller;
            motor = controller.GetComponent<PlayerMotor>();
            reaction = controller.GetComponent<PlayerHitReaction>();
            dodge = controller.GetComponent<PlayerDodgeController>();
            Reset();
        }

        internal void Reset()
        {
            previous = attacks.transform.position;
            direction = Vector3.forward;
            cycle = moving = pace = breath = 0;
            pose = KatanaPose.Guard;
        }

        internal KatanaPose Sample()
        {
            if (Time.deltaTime <= 0) return pose;
            var actor = attacks.transform;
            var delta = actor.InverseTransformDirection(actor.position - previous);
            previous = actor.position;
            delta.y = 0;
            var free = !attacks.IsAttacking && !attacks.IsExecuting && !attacks.IsGrabbed && !reaction.IsStunned && !dodge.IsDodging;
            var speed = free && motor.IsGrounded && delta.magnitude < 1.5f ? delta.magnitude / Time.deltaTime : 0;
            breath += Time.deltaTime * 2.8f;
            moving = Mathf.MoveTowards(moving, Mathf.Clamp01(speed / 1.15f), Time.deltaTime * 10);
            pace = Mathf.MoveTowards(pace, Mathf.InverseLerp(3.5f, 5.5f, speed), Time.deltaTime * 7);
            if (speed > 0.01f)
            {
                direction = delta.normalized;
                cycle = Mathf.Repeat(cycle + delta.magnitude / Mathf.Lerp(1.25f, 1.68f, pace), 1);
            }

            var guard = KatanaPose.Guard;
            guard.hip.y = Mathf.Sin(breath) * 0.006f;
            guard.torso.x = 2 + 1.8f * Mathf.Sin(breath);
            guard.angle *= Quaternion.Euler(1.7f * Mathf.Cos(breath), 0, 0);
            if (attacks.IsGrabbed)
            {
                var grab = attacks.Grab;
                var strain = guard;
                strain.support = 1;
                strain.hand = new Vector3(0.4f, 0.65f, 0.18f);
                strain.angle = Quaternion.Euler(25, 90, 0);
                strain.torso = new Vector3(-10, -15, -8);
                strain.leftStep = new Vector3(-0.08f, 0.19f, 0.13f);
                strain.rightStep = new Vector3(0.04f, 0.08f, -0.1f);
                guard = KatanaPose.Mix(guard, strain, (1 - grab.Rise) * Ease(grab.Lift * 3));
            }
            else if (reaction.IsStunned)
                guard = KatanaCombatPoses.Stagger(guard, reaction);
            else if (dodge.IsDodging)
                guard = KatanaCombatPoses.Evade(guard, dodge, actor);
            else if (attacks.IsExecuting)
            {
                var action = attacks.Execution;
                var drawBack = Cut(new Vector3(0.23f, 0.81f, 0.1f), new Vector3(-7, -12, 23),
                    new Vector3(4, 28, 0), -0.05f);
                var pierce = Cut(new Vector3(0.06f, 0.9f, 0.45f), new Vector3(-3, -4, 12),
                    new Vector3(20, -33, 0), 0.065f);
                var ready = KatanaPose.Mix(guard, drawBack, Ease(action.Align));
                var thrust = KatanaPose.Mix(ready, pierce, Ease(action.Thrust));
                var pull = KatanaPose.Mix(thrust, drawBack, Ease(action.Withdraw * 2));
                guard = KatanaPose.Mix(pull, guard, Ease(action.Withdraw * 2 - 1));
            }
            else if (attacks.Healing.Active)
            {
                var healing = attacks.Healing;
                var toMouth = Mathf.Clamp01(healing.Elapsed / (healing.ApplyAt * 0.82f));
                var back = Mathf.InverseLerp(healing.ApplyAt, healing.Duration, healing.Elapsed);
                guard.drink = Ease(Mathf.Min(toMouth, 1 - back));
                guard.flask = true;
                guard.support = 1;
                guard.hand = new Vector3(0.24f, 0.69f, 0.24f);
                guard.angle = Quaternion.Euler(6, 64, -28);
                guard.torso = new Vector3(-8 * guard.drink, 13, 3);
            }
            else if (attacks.Stance.Active)
                guard = Sheathe(guard, attacks.Stance.Progress);
            else if (attacks.IsAttacking)
                guard = Strike(guard);
            else if (attacks.Defense.IsGuarding || attacks.Defense.IsParrying || attacks.Defense.ShowSuccess)
                guard = KatanaCombatPoses.Defend(attacks.Defense);
            if (free && moving > 0) Walk(ref guard);
            pose = guard;
            return pose;
        }

        private void Walk(ref KatanaPose p)
        {
            var wave = cycle * 2 * Mathf.PI;
            var weight = Mathf.Sin(wave);
            p.hip += new Vector3(weight * 0.019f, -0.042f + 0.016f * Mathf.Cos(2 * wave), 0) * moving;
            p.torso += new Vector3(7 + pace * 10, weight * 7, weight * 2) * moving;
            p.hand += new Vector3(0.036f + 0.017f * weight, 0.016f * Mathf.Cos(2 * wave), -0.035f) * moving;
            Foot(ref p.leftStep, ref p.leftToe, cycle, -1);
            Foot(ref p.rightStep, ref p.rightToe, Mathf.Repeat(cycle + 0.5f, 1), 1);
        }

        private void Foot(ref Vector3 step, ref float toe, float time, int side)
        {
            // 支撑段反向等速补偿根位移，摆动段抬脚回摆。锁定侧走沿实际移动方向落脚。
            var span = Mathf.Lerp(1.25f, 1.68f, pace);
            var support = 0.416f / span;
            var swing = Mathf.InverseLerp(support, 1, time);
            var along = time <= support ? 0.208f - time * span : Mathf.SmoothStep(-0.208f, 0.208f, swing);
            var lift = Mathf.Sin(swing * Mathf.PI);
            var foot = direction * along;
            foot.x = Mathf.Clamp(foot.x, -0.085f, 0.085f);
            foot.z -= 0.086f * side;
            foot.y = lift * Mathf.Lerp(0.094f, 0.165f, pace);
            step = Vector3.Lerp(step, foot, moving);
            toe = moving * lift * (1 - swing) * (18 + 26 * pace);
        }

        private static KatanaPose Sheathe(KatanaPose guard, float progress)
        {
            var align = KatanaPose.Ready;
            align.seat = 0;
            align.hand = new Vector3(0.038f, 0.73f, 0.336f);
            align.angle = Quaternion.Euler(15, -119, -25);
            align.torso.y = -19;
            if (progress < 0.5f) return KatanaPose.Mix(guard, align, Ease(progress * 2));
            var pose = KatanaPose.Mix(align, KatanaPose.Ready, Ease(progress * 2 - 1));
            pose.hand = align.hand;
            pose.angle = align.angle;
            return pose;
        }

        private KatanaPose Strike(KatanaPose guard)
        {
            var kind = attacks.CurrentKind;
            var phase = attacks.Phase;
            var t = Ease(attacks.PhaseProgress);
            var thrust = kind == AttackKind.Heavy || kind == AttackKind.ChargedHeavy;
            var iai = kind == AttackKind.Iai;
            var draw = iai || kind == AttackKind.DrawSlash;
            if (draw) return Draw(guard, phase, t, iai);
            if (KatanaCombatPoses.TrySpecial(guard, attacks, t, out var special)) return special;

            var mirror = kind == AttackKind.Light && attacks.CurrentAttackIndex == 1;
            var side = mirror ? -1 : 1;
            var windup = Cut(new Vector3(side * 0.21f, 0.942f, 0.192f), new Vector3(-57, side * 61, -side * 24),
                new Vector3(3, side * 29, side * 5), -0.02f);
            var end = Cut(new Vector3(-side * 0.108f, 0.677f, 0.271f), new Vector3(12, -side * 68, side * 29),
                new Vector3(13, -side * 32, -side * 6), 0.044f);
            if (thrust)
            {
                windup = Cut(new Vector3(0.21f, 0.748f, 0.18f), new Vector3(-7, -10, 20), new Vector3(5, 27, 0), -0.04f);
                end = Cut(new Vector3(0.066f, 0.866f, 0.417f), new Vector3(-2, -5, 10), new Vector3(19, -35, 0), 0.05f);
                if (kind == AttackKind.ChargedHeavy)
                {
                    end.hip += new Vector3(0, -0.044f, 0.035f);
                    end.torso.x += 9;
                    end.rightStep.z += 0.115f;
                    end.leftToe = 19;
                }
            }
            if (attacks.IsCharging) return KatanaPose.Mix(guard, windup, Ease(attacks.ChargeProgress));
            if (phase == AttackPhase.Windup)
            {
                var p = KatanaPose.Mix(guard, windup, thrust ? Mathf.Lerp(attacks.ReleasedChargeProgress, 1, t) : t);
                p.rightStep.y += 0.045f * Mathf.Sin(t * Mathf.PI);
                return p;
            }
            if (phase == AttackPhase.Recovery) return KatanaPose.Mix(end, guard, t);
            var hit = KatanaPose.Mix(windup, end, t);
            hit.hand.z += Mathf.Sin(t * Mathf.PI) * (thrust ? 0 : 0.155f);
            hit.rightStep.z += 0.055f * Mathf.Sin(t * Mathf.PI);
            return hit;
        }

        private KatanaPose Draw(KatanaPose guard, AttackPhase phase, float t, bool iai)
        {
            var start = KatanaPose.Ready;
            start.hip.y -= iai ? 0.064f : 0.032f;
            start.torso.x += iai ? 13 : 5;
            if (phase == AttackPhase.Windup) return KatanaPose.Mix(KatanaPose.Ready, start, t);
            var high = iai ? 0.88f : 0.784f;
            var end = Cut(new Vector3(0.381f, high, 0.186f), new Vector3(iai ? -12 : -28, 78, -70),
                new Vector3(11, 25, 4), 0.053f);
            end.support = 1;
            var doubleCut = iai && attacks.Iai.Level == 2;
            var crossed = end;
            if (doubleCut)
            {
                crossed = Cut(new Vector3(0.01f, 0.87f, 0.33f), new Vector3(-20, -80, 35),
                    new Vector3(12, -22, -4), 0.046f);
                crossed.support = 1;
            }
            if (phase == AttackPhase.Recovery)
            {
                if (iai && attacks.Iai.Level == 3 && t < 0.56f)
                    return Sheathe(end, t / 0.56f);
                if (iai && attacks.Iai.Level == 3) return Sheathe(guard, (1 - t) / 0.44f);
                return KatanaPose.Mix(crossed, guard, t);
            }
            var release = Cut(new Vector3(0.018f, 0.743f, 0.375f), new Vector3(2, -93, -55),
                new Vector3(19, -24, -3), 0.02f);
            release.support = 1;
            if (t < 0.30f)
            {
                var unsheathe = KatanaPose.Mix(start, release, t / 0.30f);
                unsheathe.hand = release.hand;
                unsheathe.angle = release.angle;
                return unsheathe;
            }
            var arc = (t - 0.30f) / 0.70f;
            if (doubleCut && arc > 0.5f) return KatanaPose.Mix(end, crossed, (arc - 0.5f) * 2);
            if (doubleCut) arc *= 2;
            var sweep = KatanaPose.Mix(release, end, arc);
            sweep.hand.z += 0.112f * Mathf.Sin(arc * Mathf.PI);
            sweep.rightStep.z += 0.064f * Mathf.Sin(arc * Mathf.PI);
            return sweep;
        }

        private static KatanaPose Cut(Vector3 grip, Vector3 angle, Vector3 rotation, float advance) => new()
        {
            hand = grip, angle = Quaternion.Euler(angle), torso = rotation, hip = new Vector3(0, -0.047f, advance),
            rightStep = new Vector3(0.02f, 0, advance), leftStep = new Vector3(-0.026f, 0, -0.02f)
        };

        private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
    }
}
