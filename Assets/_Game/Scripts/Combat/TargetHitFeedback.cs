using UnityARPG.Input;
using UnityEngine;

namespace UnityARPG.Combat
{
    [RequireComponent(typeof(DamageReceiver))]
    public sealed class TargetHitFeedback : MonoBehaviour
    {
        [SerializeField] private Renderer visual;
        [SerializeField, Min(0.01f)] private float flashDuration = 0.12f;
        [SerializeField] private Color flashColor = new(1, 0.95f, 0.25f);
        private DamageReceiver receiver;
        private PlayerInputReader input;
        private MaterialPropertyBlock properties;
        private Color normalColor;
        private Renderer character;
        private Color characterColor;
        private float remaining;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        internal float Recoil => remaining > 0 ? Mathf.SmoothStep(0, 1, remaining / flashDuration) : 0;

        internal void SetCharacter(Renderer body)
        {
            character = body && body.sharedMaterial && body.sharedMaterial.HasProperty(BaseColor) ? body : null;
            if (character != null) characterColor = character.sharedMaterial.GetColor(BaseColor);
        }

        private void Awake()
        {
            receiver = GetComponent<DamageReceiver>();
            input = GetComponent<PlayerInputReader>();
            properties = new MaterialPropertyBlock();
            if (visual == null || visual.sharedMaterial == null)
            {
                Debug.LogError("命中反馈缺少显示材质。", this);
                enabled = false;
                return;
            }
            normalColor = visual.sharedMaterial.GetColor(BaseColor);
        }

        private void OnEnable()
        {
            receiver.HitReceived += Flash;
            receiver.Health.Reset += ResetFeedback;
            receiver.Health.Died += ResetFeedback;
            if (input != null)
                input.GameplayDeactivated += ResetFeedback;
        }

        private void Flash()
        {
            // 致命伤害的命中通知晚于死亡事件，不重新点亮已死亡角色。
            if (!receiver.Health.IsAlive || (input != null && !input.IsGameplayActive))
                return;
            remaining = flashDuration;
            SetColor(ImpactColor);
        }

        private void Update()
        {
            if (remaining <= 0 || Time.timeScale <= 0)
                return;
            remaining = Mathf.Max(0, remaining - Time.deltaTime);
            SetColor(Color.Lerp(normalColor, ImpactColor, Intensity));
        }

        private Color ImpactColor => input ? new Color(2.5f, 0.31f, 0.2f)
            : new Color(flashColor.r * 2.6f, flashColor.g * 1.48f, flashColor.b, flashColor.a);
        private float Intensity => Mathf.Clamp01(remaining / flashDuration * 1.4f);

        private void SetColor(Color color)
        {
            if (visual == null || properties == null)
                return;
            visual.GetPropertyBlock(properties);
            properties.SetColor(BaseColor, color);
            visual.SetPropertyBlock(properties);
            if (character != null)
            {
                character.GetPropertyBlock(properties);
                properties.SetColor(BaseColor, Color.Lerp(characterColor, ImpactColor, Intensity));
                character.SetPropertyBlock(properties);
            }
        }

        private void OnDisable()
        {
            if (receiver != null)
            {
                receiver.HitReceived -= Flash;
                receiver.Health.Reset -= ResetFeedback;
                receiver.Health.Died -= ResetFeedback;
            }
            if (input != null)
                input.GameplayDeactivated -= ResetFeedback;
            ResetFeedback();
        }

        private void ResetFeedback()
        {
            remaining = 0;
            SetColor(normalColor);
        }
    }
}
