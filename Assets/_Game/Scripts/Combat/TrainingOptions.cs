using UnityEngine;

namespace UnityARPG.Combat
{
    internal sealed class TrainingOptions
    {
        private readonly PlayerAttackController attacks;
        private readonly ActorHealth player;
        private readonly LockableTarget[] targets;
        internal bool Stamina { get; set; }
        internal bool Spirit { get; set; }

        internal TrainingOptions(PlayerAttackController actions, ActorHealth health)
        {
            attacks = actions;
            player = health;
            targets = Object.FindObjectsByType<LockableTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        internal void RestorePlayer() => player.Restore(player.Maximum);

        internal void RestoreOpponents()
        {
            foreach (var target in targets)
            {
                if (!target || !target.TryGetComponent<ActorHealth>(out var health)) continue;
                if (health.IsAlive) health.Restore(health.Maximum);
                else health.ResetForEncounter();
            }
        }

        // 动作先正常验证并支付，之后补回资源。训练补充不计入真实战意收益。
        internal void Refill()
        {
            if (!player || !player.IsAlive || !attacks) return;
            if (Stamina) attacks.Stamina.Restore(attacks.Stamina.Maximum - attacks.Stamina.Current);
            if (Spirit) attacks.Spirit.RefillForPractice();
        }
    }
}
