using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityARPG.Combat
{
    // 只消费已提交的动作和接触，不回写战斗状态。切换模型后仍使用同一组反馈。
    [DefaultExecutionOrder(110)]
    public sealed class CombatFeedback : MonoBehaviour
    {
        private readonly LineRenderer[] sparks = new LineRenderer[12];
        private MaterialPropertyBlock tint;
        private PlayerAttackController player;
        private EnemyAttackController enemy;
        private PlayerInputReader input;
        private AudioSource source;
        private ActorHealth opponent;
        private int brokenFrame = -1;
        private Vector3 center, right, forward;
        private double started, lastParry = double.NegativeInfinity;
        private float lifetime, radius;
        private int count, streak;
        private ulong heroSwing, enemySwing;
        private bool suspended;

        internal void Initialize(PlayerAttackController hero, Material material)
        {
            player = hero;
            tint = new MaterialPropertyBlock();
            opponent = hero.Exchange.Opponent;
            enemy = opponent.GetComponent<EnemyAttackController>();
            input = player.GetComponent<PlayerInputReader>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = 0.55f;
            for (var i = 0; i < sparks.Length; i++)
            {
                var node = new GameObject("Spark" + i);
                node.transform.SetParent(transform, false);
                var line = sparks[i] = node.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.enabled = false;
                line.positionCount = 2;
                line.receiveShadows = false;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.generateLightingData = true;
                line.sharedMaterial = material;
                line.endWidth = 0;
            }
            enemy.Strikes.Resolved += Receive;
            player.Strikes.Resolved += Deal;
            enemy.Posture.Broken += BreakPosture;
            hero.Exchange.InteractionLanded += Impact;
            opponent.Reset += ResetFeedback;
        }

        private void Play(ContactCue sound, float scale = 1)
        {
            if (source && isActiveAndEnabled && input.IsGameplayActive && !input.IsMenuPaused)
                source.PlayOneShot(CombatSounds.Get(sound), scale);
        }

        private void Receive(DefenseResult result, float damage)
        {
            if (result == DefenseResult.GuardBroken)
                Burst(ContactCue.GuardBreak, player.transform, new Color(1.8f, 0.41f, 0.14f), 8, 0.54f);
            else if (result == DefenseResult.Parried)
            {
                streak = Time.timeAsDouble - lastParry < 1.15 ? Mathf.Min(streak + 1, 3) : 1;
                lastParry = Time.timeAsDouble;
                Burst(ContactCue.Parry, player.transform, new Color(1.75f, 1.64f, 0.64f), 6 + 2 * streak, 0.72f + streak * 0.095f);
            }
            else if (result == DefenseResult.Countered)
                Burst(ContactCue.Counter, player.transform, new Color(0.57f, 1.53f, 2.4f), 12, 1.04f);
            else if (result == DefenseResult.Blocked) Block(player.transform);
            else if (damage > 0) Play(ContactCue.Cut);
        }

        private void Deal(DefenseResult result, float damage)
        {
            if (result == DefenseResult.Blocked) Block(enemy.transform);
            else if (damage > 0) Play(ContactCue.Cut, 0.84f);
        }

        private void Block(Transform defender) =>
            Burst(ContactCue.Guard, defender, new Color(1.18f, 0.78f, 0.35f), 5, 0.47f);

        private void BreakPosture()
        {
            brokenFrame = Time.frameCount;
            Burst(ContactCue.PostureBreak, enemy.transform, new Color(1.9f, 1.04f, 0.32f), 12, 0.98f);
        }

        private void Impact(bool execution) => Play(execution ? ContactCue.Cut : ContactCue.Slam);

        private void Burst(ContactCue cue, Transform defender, Color color, int amount, float size)
        {
            if (!isActiveAndEnabled || !input.IsGameplayActive) return;
            Play(cue);
            // 最后一次格挡或弹反可能同时引发破势，保留破势的视觉提示。
            if (cue != ContactCue.PostureBreak && brokenFrame == Time.frameCount) return;
            center = defender.position + defender.forward * 0.41f + Vector3.up * 1.13f;
            right = defender.right;
            forward = defender.forward;
            radius = size;
            count = amount;
            lifetime = cue == ContactCue.Guard ? 0.115f : 0.205f;
            started = Time.timeAsDouble;
            tint.SetColor("_BaseColor", color);
            for (var i = 0; i < sparks.Length; i++)
            {
                sparks[i].enabled = i < count;
                if (i < count) sparks[i].SetPropertyBlock(tint);
            }
        }

        private void LateUpdate()
        {
            if (!player || !enemy) return;
            if (!input.IsGameplayActive || Time.timeScale <= 0)
            {
                if (!suspended) Clear();
                return;
            }
            suspended = false;
            if (player.Phase == AttackPhase.Active && heroSwing != player.AttackSequence)
            {
                heroSwing = player.AttackSequence;
                Play(ContactCue.Swing, 0.6f);
            }
            if (enemy.Phase == AttackPhase.Active && enemySwing != enemy.AttackSequence)
            {
                enemySwing = enemy.AttackSequence;
                Play(ContactCue.Swing, 0.52f);
            }
            if (count == 0) return;
            var t = (float)(Time.timeAsDouble - started) / lifetime;
            if (t >= 1) { ClearSparks(); return; }
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2.4f + 0.4f;
                var direction = right * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle) + forward * (i % 3 - 1) * 0.28f;
                var distance = radius * (1 - i % 4 * 0.12f);
                var origin = center + Vector3.down * (0.17f * t * t);
                var line = sparks[i];
                line.startWidth = (1 - t) * 0.039f;
                line.SetPosition(0, origin + direction * (distance * t));
                line.SetPosition(1, origin + direction * (distance * (0.67f + 0.33f * t)));
            }
        }

        private void ClearSparks()
        {
            for (var i = 0; i < count; i++)
                if (sparks[i]) sparks[i].enabled = false;
            count = 0;
        }

        private void Clear()
        {
            suspended = true;
            if (source) source.Stop();
            ClearSparks();
        }

        private void ResetFeedback()
        {
            Clear();
            lastParry = double.NegativeInfinity;
            brokenFrame = -1;
            heroSwing = enemySwing = 0;
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            if (opponent) opponent.Reset -= ResetFeedback;
            if (enemy)
            {
                enemy.Strikes.Resolved -= Receive;
                enemy.Posture.Broken -= BreakPosture;
            }
            if (!player) return;
            player.Strikes.Resolved -= Deal;
            if (player.Exchange) player.Exchange.InteractionLanded -= Impact;
        }
    }
}
