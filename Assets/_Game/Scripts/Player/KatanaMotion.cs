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

        internal KatanaPose Sample(AttackPhase phase, float progress)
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
                guard = attacks.Iai.Preparing ? Coil(attacks.Iai.ChargeProgress) : Sheathe(guard, attacks.Stance.Progress);
            else if (attacks.IsAttacking)
                guard = Strike(guard, phase, progress);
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

        private KatanaPose Strike(KatanaPose guard, AttackPhase phase, float progress)
        {
            var kind = attacks.CurrentKind;
            var t = Ease(progress);
            var thrust = kind == AttackKind.Heavy || kind == AttackKind.ChargedHeavy;
            if (kind == AttackKind.Iai) return IaiStrike(guard, attacks.Iai, phase, progress);
            if (kind == AttackKind.DrawSlash) return Draw(guard, phase, t);
            if (KatanaCombatPoses.TrySpecial(guard, attacks, phase, t, out var special)) return special;

            // 一段从右肩斜劈至左胯，二段从左侧低位展臂横扫，落脚时向外打开。
            var sweep = kind == AttackKind.Light && attacks.CurrentAttackIndex == 1;
            var windup = sweep
                ? Cut(new(-0.17f, 0.88f, 0.23f), new(2, -109, 74), new(15, -57, -8), -0.076f)
                : Cut(new(0.29f, 1.17f, 0.12f), new(-52, 105, -34), new(-6, 56, 11), -0.086f);
            var end = sweep
                ? Cut(new(0.34f, 0.95f, 0.15f), new(-6, 110, -73), new(10, 62, 10), 0.144f)
                : Cut(new(-0.16f, 0.68f, 0.27f), new(17, -101, 28), new(29, -52, -12), 0.146f);
            if (sweep)
            {
                windup.hip.y -= 0.05f;
                end.rightStep.x += 0.11f;
                end.leftStep.x -= 0.055f;
            }
            if (thrust)
            {
                windup = Cut(new Vector3(0.268f, 0.748f, 0.082f), new Vector3(-7, -12, 24), new Vector3(11, 43, 4), -0.1f);
                end = Cut(new Vector3(0.045f, 0.904f, 0.5f), new Vector3(-4, -3, 8), new Vector3(26, -39, -3), 0.16f);
                if (kind == AttackKind.ChargedHeavy)
                {
                    end.hip += new Vector3(0, -0.044f, 0.035f);
                    end.torso.x += 6;
                    end.rightStep.z += 0.115f;
                    end.leftToe = 19;
                }
            }
            if (attacks.IsCharging) return KatanaPose.Mix(guard, windup, Ease(attacks.ChargeProgress));
            if (phase == AttackPhase.Windup)
            {
                var prepare = thrust ? Mathf.Lerp(attacks.ReleasedChargeProgress, 1, t) : Ease(progress * 1.25f);
                var p = KatanaPose.Mix(guard, windup, prepare);
                p.rightStep.y += (thrust ? 0.045f : 0.076f) * Mathf.Sin(prepare * Mathf.PI);
                return p;
            }
            if (phase == AttackPhase.Recovery)
                return KatanaPose.Mix(end, guard, thrust ? t : Ease(Mathf.InverseLerp(0.18f, 1, progress)));
            if (!thrust)
            {
                var contact = sweep
                    ? Cut(new(0.01f, 0.9f, 0.5f), new(-4, -2, 77), new(21, 6, 3), 0.115f)
                    : Cut(new(0.045f, 0.97f, 0.49f), new(-5, 3, -34), new(19, -7, -2), 0.12f);
                return progress < 0.5f ? KatanaPose.Mix(windup, contact, progress * 2)
                    : KatanaPose.Mix(contact, end, (progress - 0.5f) * 2);
            }
            return KatanaPose.Mix(windup, end, t);
        }

        // 蓄势只改变重心、腰和步幅，刀仍锁在鞘口，松开后从实际蓄势姿态出刀。
        private static KatanaPose Coil(float amount)
        {
            var p = KatanaPose.Ready;
            p.hip += new Vector3(-0.03f, -0.105f, -0.076f) * amount;
            p.torso += new Vector3(18, -21, -6) * amount;
            p.leftStep += new Vector3(-0.08f, 0, -0.12f) * amount;
            p.rightStep += new Vector3(0.06f, 0, 0.085f) * amount;
            p.leftToe = 19 * amount;
            return p;
        }

        private static KatanaPose IaiStrike(KatanaPose guard, IaiCounter iai, AttackPhase phase, float t)
        {
            var level = iai.Level;
            var cross = level == 2;
            var dash = level == 3;
            var load = Coil(iai.ChargeProgress);
            var pull = Cut(new Vector3(-0.042f, cross ? 0.64f : 0.82f, 0.39f),
                new Vector3(cross ? 22 : 0, -80, -52), new Vector3(dash ? 34 : 17, -45, -5), 0.025f);
            pull.support = 1;
            if (phase == AttackPhase.Windup)
            {
                var ready = Mathf.InverseLerp(0.62f, 1, t);
                var pose = KatanaPose.Mix(load, pull, Ease(ready));
                pose.hand = pull.hand;
                pose.angle = pull.angle;
                return pose;
            }

            var pass = Cut(new Vector3(0.026f, 0.88f, 0.49f), new Vector3(-3, 3, -40),
                new Vector3(dash ? 35 : 16, 0, -3), dash ? 0.19f : 0.105f);
            var end = Cut(new Vector3(0.34f, cross ? 1.14f : 0.88f, 0.19f),
                new Vector3(cross ? -35 : dash ? -18 : 3, level == 0 ? 61 : 96, -68),
                new Vector3(dash ? 29 : 12, level == 0 ? 33 : 54, 7), dash ? 0.19f : 0.1f);
            pass.support = end.support = 1;
            var finish = end;
            if (cross)
            {
                finish = Cut(new Vector3(-0.086f, 1.08f, 0.36f), new Vector3(-29, -86, 56),
                    new Vector3(12, -47, -6), 0.07f);
                finish.support = 1;
            }

            if (phase == AttackPhase.Recovery)
            {
                if (!dash) return KatanaPose.Mix(finish, guard, Ease(t));
                // 无痕先定势，再沿鞘口收刀。归位只是动作收尾，不重新打开纳刀派生。
                if (t < 0.16f) return end;
                if (t < 0.62f) return Sheathe(end, (t - 0.16f) / 0.46f);
                if (t < 0.72f) return KatanaPose.Ready;
                return Sheathe(guard, (1 - t) / 0.28f);
            }

            // 用身前的过刃姿态约束插值路径，避免大角度翻腕时刀尖从背后绕过。
            if (!cross)
            {
                var arc = dash ? 1 - (1 - t) * (1 - t) : t;
                return arc < 0.38f ? KatanaPose.Mix(pull, pass, arc / 0.38f)
                    : KatanaPose.Mix(pass, end, (arc - 0.38f) / 0.62f);
            }

            if (t < 0.17f) return KatanaPose.Mix(pull, pass, t / 0.17f);
            if (t < 0.39f) return KatanaPose.Mix(pass, end, (t - 0.17f) / 0.22f);
            // 断月在右侧翻腕落刀，再从右下回撩至左上，第二道刀光横穿第一道。
            var low = Cut(new Vector3(0.34f, 0.69f, 0.24f), new Vector3(22, 74, 40),
                new Vector3(20, 44, 5), 0.11f);
            low.support = 1;
            if (t < 0.56f) return KatanaPose.Mix(end, low, (t - 0.39f) / 0.17f);
            pass.angle = Quaternion.Euler(-4, -3, 40);
            return t < 0.73f ? KatanaPose.Mix(low, pass, (t - 0.56f) / 0.17f)
                : KatanaPose.Mix(pass, finish, (t - 0.73f) / 0.19f);
        }

        private static KatanaPose Draw(KatanaPose guard, AttackPhase phase, float t)
        {
            var start = KatanaPose.Ready;
            start.hip.y -= 0.032f;
            start.torso.x += 5;
            if (phase == AttackPhase.Windup) return KatanaPose.Mix(KatanaPose.Ready, start, t);
            var end = Cut(new Vector3(0.405f, 0.784f, 0.17f), new Vector3(-19, 93, -70),
                new Vector3(16, 42, 6), 0.102f);
            end.support = 1;
            if (phase == AttackPhase.Recovery) return KatanaPose.Mix(end, guard, t);
            var release = Cut(new Vector3(0.018f, 0.76f, 0.4f), new Vector3(2, -98, -55),
                new Vector3(23, -35, -4), 0.043f);
            release.support = 1;
            if (t < 0.30f)
            {
                var unsheathe = KatanaPose.Mix(start, release, t / 0.30f);
                unsheathe.hand = release.hand;
                unsheathe.angle = release.angle;
                return unsheathe;
            }
            var arc = (t - 0.30f) / 0.70f;
            var sweep = KatanaPose.Mix(release, end, arc);
            sweep.hand.z += 0.112f * Mathf.Sin(arc * Mathf.PI);
            sweep.rightStep.z += 0.064f * Mathf.Sin(arc * Mathf.PI);
            return sweep;
        }

        private static KatanaPose Cut(Vector3 grip, Vector3 angle, Vector3 rotation, float advance) => new()
        {
            hand = grip, angle = Quaternion.Euler(angle), torso = rotation,
            hip = new Vector3(0, -0.055f - Mathf.Abs(advance) * 0.32f, advance * 0.76f),
            rightStep = new Vector3(0.048f, 0, advance * 1.24f),
            leftStep = new Vector3(-0.05f, 0, -0.045f - Mathf.Max(0, advance) * 0.5f),
            leftToe = Mathf.Max(0, advance) * 110
        };

        private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
    }
}
