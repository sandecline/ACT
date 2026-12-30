using System;
using UnityARPG.Core;
using UnityARPG.Input;
using UnityEngine;

namespace UnityARPG.Combat
{
    [DefaultExecutionOrder(-105)]
    public sealed class CombatSandboxReset : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        public bool IsReloading { get; private set; }
        public event Action ReloadStarted;
        public event Action<string> ReloadFailed;

        private void Awake() => EncounterSelection.BeginScene();


        public void RestartEncounter() => RestartEncounter(EncounterSelection.Drill);

        internal void RestartEncounter(UnityARPG.Enemy.BossStrike drill)
        {
            if (!isActiveAndEnabled || IsReloading || SceneTransition.IsLoading)
                return;
            var path = gameObject.scene.path;
            if (!SceneTransition.TryLoad(path, out var error))
            {
                ReloadFailed?.Invoke(error);
                return;
            }
            EncounterSelection.Choose(EncounterSelection.Challenge, drill);
            IsReloading = true;
            // 先停用输入，消费与重置同帧的攻击；旧场景的缓存和设备副本随卸载清理。
            if (input != null)
                input.enabled = false;
            ReloadStarted?.Invoke();
        }
    }
}
