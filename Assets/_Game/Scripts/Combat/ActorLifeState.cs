using UnityARPG.Input;
using UnityEngine;

namespace UnityARPG.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorHealth))]
    public sealed class ActorLifeState : MonoBehaviour
    {
        [SerializeField] private GameObject visual;
        [SerializeField] private Behaviour[] disableOnDeath = System.Array.Empty<Behaviour>();
        private ActorHealth health;
        private PlayerInputReader input;
        private Collider[] colliders;
        private bool[] colliderStates;
        private bool[] behaviourStates;
        private bool visualWasActive;
        private bool deathApplied;
        private DefeatMotion fall;

        private void Awake()
        {
            health = GetComponent<ActorHealth>();
            input = GetComponent<PlayerInputReader>();
            if (visual == null)
            {
                Debug.LogError("生命状态组件缺少 Visual 引用。", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            health.Died += ApplyDeath;
            health.Reset += RestoreActor;
            if (health.IsAlive) RestoreActor();
            else ApplyDeath();
        }

        private void ApplyDeath()
        {
            if (deathApplied)
                return;
            deathApplied = true;
            visualWasActive = visual.activeSelf;
            if (visualWasActive) fall = DefeatMotion.Begin(transform, visual);
            input?.SetGameplayBlocked(true);
            // 死亡不是高频路径，届时收集碰撞体以包含运行时增加的受击碰撞体。
            colliders = GetComponentsInChildren<Collider>(true);
            colliderStates = new bool[colliders.Length];
            for (var index = 0; index < colliders.Length; index++)
            {
                colliderStates[index] = colliders[index].enabled;
                colliders[index].enabled = false;
            }
            behaviourStates = new bool[disableOnDeath.Length];
            for (var index = 0; index < disableOnDeath.Length; index++)
            {
                var behaviour = disableOnDeath[index];
                if (behaviour == null)
                    continue;
                behaviourStates[index] = behaviour.enabled;
                behaviour.enabled = false;
            }
            visual.SetActive(false);
            if (fall != null) StartCoroutine(fall.Play());
        }

        private void RestoreActor()
        {
            if (!deathApplied)
                return;
            deathApplied = false;
            if (fall != null)
            {
                StopAllCoroutines();
                fall.Restore();
                fall = null;
            }
            for (var index = 0; index < colliders.Length; index++)
                if (colliders[index] != null)
                    colliders[index].enabled = colliderStates[index];
            for (var index = 0; index < disableOnDeath.Length; index++)
                if (disableOnDeath[index] != null)
                    disableOnDeath[index].enabled = behaviourStates[index];
            visual.SetActive(visualWasActive);
            input?.SetGameplayBlocked(false);
        }

        private void OnDisable()
        {
            if (health == null)
                return;
            health.Died -= ApplyDeath;
            health.Reset -= RestoreActor;
        }
    }
}
