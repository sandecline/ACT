using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 在战斗结算及相机之后只读刷新，不推进或重置任何战斗状态。
    [DefaultExecutionOrder(100)]
    public sealed class CombatHudController : MonoBehaviour
    {
        [SerializeField] private ActorHealth playerHealth;
        [SerializeField] private PlayerAttackController attacks;
        [SerializeField] private TargetLockController targetLock;
        [SerializeField] private PauseMenuController pause;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private CanvasGroup visibility;
        [SerializeField] private InputActionAsset gameplayActions;
        [SerializeField] private Text playerValue, targetName, targetValue, chargeValue, continuationValue, hint;
        [SerializeField] private RectTransform playerFill, targetFill, chargeFill, continuationFill, lockMarker;
        [SerializeField] private GameObject targetPanel, chargePanel, continuationPanel;
        private LockableTarget challengeTarget;
        private DamageNumberView numbers;
        private DamageVignette vignette;
        private Font font;
        private LockableTarget shownTarget;
        private ActorHealth targetHealth;
        private EnemyAttackController targetEnemy;
        private Text postureTitle, postureValue;
        private Text executionHint;
        private LightSequenceView lightSequence;
        private HudMeters meters;
        private PlayerAttackPresentation appearance;
        private RectTransform postureFill, targetRect;
        private float targetBaseHeight;
        private int shownPosture = -1;
        private float lastPlayerHealth = -1, lastPlayerMaximum = -1, lastTargetHealth = -1, lastTargetMaximum = -1;
        private int lastChargePercent = -1, lastContinuationTenths = -1, lastNextIndex = -1;
        private double shownDeadline;
        private float continuationDuration;
        private PlayerInputReader input;
        private int bindingRevision = -1;
        private string defaultHint, sheatheHint, readyHint, emptyHint, chargeHint;
        private Text chargeTitle;
        private string heavyTitle;
        private RectTransform staminaFill;
        private Text staminaValue;
        private Text staminaTitle;
        private PlayerHitReaction reaction;
        private float lastStamina = -1;
        private int shownStamina = -1;
        private readonly RectTransform[] spiritFills = new RectTransform[FightingSpirit.MaxLevels];
        private Text spiritTitle, spiritValue;
        private double shownSpirit = -1;
        private Text healingTitle, healingCount;
        private RectTransform healingFill;
        private int shownUses = -1;

        private void Awake()
        {
            font = MenuResources.LoadFont("Microsoft YaHei", "Microsoft YaHei UI", "SimHei");
            foreach (var label in GetComponentsInChildren<Text>(true)) label.font = font;
            if (attacks != null)
            {
                CreateStaminaBar();
                CreateSpiritBar();
                vignette = DamageVignette.Create(lockMarker.parent);
                CreateHealingPanel();
            }
            CreatePostureBar();
            executionHint = Instantiate(targetName, lockMarker.parent);
            executionHint.name = "ExecutionHint";
            executionHint.alignment = TextAnchor.MiddleCenter;
            executionHint.color = new Color32(255, 231, 159, 255);
            var outline = executionHint.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(20, 12, 0, 235);
            outline.effectDistance = new Vector2(2, -2);
            executionHint.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            executionHint.rectTransform.sizeDelta = new Vector2(260, 54);
            executionHint.gameObject.SetActive(false);
            visibility.interactable = visibility.blocksRaycasts = false;
            input = playerHealth != null ? playerHealth.GetComponent<PlayerInputReader>() : null;
            RefreshBindingHint();
            meters = new HudMeters(playerFill, targetFill, postureFill, hint, lockMarker);
            if (attacks) HudMeters.Resources(staminaFill, spiritFills, healingFill, chargeFill, continuationFill);
        }

        private void Start()
        {
            if (!attacks || !attacks.Exchange || !viewCamera) return;
            numbers = new DamageNumberView(attacks.transform, targetValue, lockMarker.parent);
            appearance = attacks.GetComponentInChildren<PlayerAttackPresentation>();
            lightSequence = new LightSequenceView(lockMarker.parent, targetValue);
            if (!EncounterSelection.IsChallenge || !attacks.Exchange.Opponent) return;
            challengeTarget = attacks.Exchange.Opponent.GetComponent<LockableTarget>();
            targetRect.anchorMin = targetRect.anchorMax = targetRect.pivot = new Vector2(0.5f, 0);
            targetRect.anchoredPosition = new Vector2(0, 121);
            var extra = Mathf.Clamp(((RectTransform)targetRect.parent).rect.width - 1580, 0, 310);
            targetRect.sizeDelta += Vector2.right * extra;
            foreach (var bar in new[] { targetFill, postureFill })
                ((RectTransform)bar.parent).sizeDelta += Vector2.right * extra;
            foreach (var value in new[] { targetValue, postureValue })
                value.rectTransform.anchoredPosition += Vector2.right * extra;
        }

        private void CreatePostureBar()
        {
            targetRect = (RectTransform)targetPanel.transform;
            targetBaseHeight = targetRect.sizeDelta.y;
            postureTitle = Instantiate(targetName, targetRect);
            postureTitle.name = "PostureTitle";
            postureTitle.rectTransform.anchoredPosition += Vector2.down * 77;
            postureValue = Instantiate(targetValue, targetRect);
            postureValue.name = "PostureValue";
            postureValue.rectTransform.anchoredPosition += Vector2.down * 77;
            var track = Instantiate((RectTransform)targetFill.parent, targetRect);
            track.name = "PostureTrack";
            track.anchoredPosition += Vector2.down * 70;
            postureFill = (RectTransform)track.GetChild(targetFill.GetSiblingIndex());
            postureFill.name = "PostureFill";
            postureFill.GetComponent<Image>().color = new Color32(218, 177, 90, 255);
        }

        private void RefreshPosture()
        {
            var posture = targetEnemy != null ? targetEnemy.Posture : null;
            var visible = posture != null;
            SetActive(postureTitle.gameObject, visible);
            SetActive(postureValue.gameObject, visible);
            SetActive(postureFill.parent.gameObject, visible);
            var height = targetBaseHeight + (visible ? 70 : 0);
            if (targetRect.sizeDelta.y != height) targetRect.sizeDelta = new Vector2(targetRect.sizeDelta.x, height);
            if (!visible) return;
            postureTitle.text = posture.Phase switch
            {
                PosturePhase.Staggering => "架势 · 失衡",
                PosturePhase.Vulnerable => "架势 · 破势",
                PosturePhase.Rising => "架势 · 起身",
                _ => targetEnemy.IsStunned ? "架势 · 硬直" : "架势"
            };
            SetFill(postureFill, posture.Current / posture.Maximum);
            var value = Mathf.CeilToInt(posture.Current);
            if (shownPosture == value) return;
            shownPosture = value;
            postureValue.text = $"{value} / {Mathf.CeilToInt(posture.Maximum)}";
        }

        private void CreateStaminaBar()
        {
            // 沿用场景生命面板的字体、锚点和轨道，不改动已保存的 HUD 资源。
            var panel = (RectTransform)playerValue.transform.parent;
            panel.sizeDelta += new Vector2(0, 70);
            var title = Instantiate(playerValue, panel);
            staminaTitle = title;
            reaction = playerHealth.GetComponent<PlayerHitReaction>();
            title.name = "StaminaTitle";
            title.rectTransform.anchoredPosition = new Vector2(24, -93);
            title.alignment = TextAnchor.UpperLeft;
            title.text = "体力";
            staminaValue = Instantiate(playerValue, panel);
            staminaValue.name = "StaminaValue";
            staminaValue.rectTransform.anchoredPosition += Vector2.down * 77;
            var track = Instantiate((RectTransform)playerFill.parent, panel);
            track.name = "StaminaTrack";
            track.anchoredPosition += Vector2.down * 70;
            staminaFill = (RectTransform)track.GetChild(playerFill.GetSiblingIndex());
            staminaFill.name = "StaminaFill";
            staminaFill.GetComponent<Image>().color = new Color32(103, 167, 135, 255);
        }

        private void RefreshStamina(PlayerStamina stamina)
        {
            staminaTitle.text = reaction != null && reaction.IsGuardBroken ? "体力 · 破防"
                : attacks.Defense.ShowSuccess ? "弹反成功"
                : attacks.Defense.IsParrying ? "体力 · 弹反"
                : attacks.Defense.IsGuarding ? "体力 · 防御" : "体力";
            var current = Mathf.Max(0, stamina.Current);
            if (lastStamina == current) return;
            lastStamina = current;
            SetFill(staminaFill, current / stamina.Maximum);
            // 正余额即使不足一点仍可发动一次动作，避免可用时显示为零。
            var display = Mathf.CeilToInt(current);
            if (shownStamina == display) return;
            shownStamina = display;
            staminaValue.text = $"{display} / {Mathf.CeilToInt(stamina.Maximum)}";
        }

        private void CreateSpiritBar()
        {
            var panel = (RectTransform)playerValue.transform.parent;
            panel.sizeDelta += new Vector2(0, 70);
            var title = Instantiate(staminaTitle, panel);
            spiritTitle = title;
            title.name = "SpiritTitle";
            title.text = "战意";
            title.rectTransform.anchoredPosition += Vector2.down * 70;
            spiritValue = Instantiate(staminaValue, panel);
            spiritValue.name = "SpiritValue";
            spiritValue.rectTransform.anchoredPosition += Vector2.down * 70;
            var template = (RectTransform)staminaFill.parent;
            const float gap = 8;
            var width = (template.sizeDelta.x - (spiritFills.Length - 1) * gap) / spiritFills.Length;
            for (var i = 0; i < spiritFills.Length; i++)
            {
                var track = Instantiate(template, panel);
                track.name = $"SpiritTrack{i + 1}";
                track.sizeDelta = new Vector2(width, template.sizeDelta.y);
                track.anchoredPosition += new Vector2((width + gap) * i, -70);
                var fill = (RectTransform)track.GetChild(staminaFill.GetSiblingIndex());
                fill.name = $"SpiritFill{i + 1}";
                fill.GetComponent<Image>().color = new Color32(114, 180, 217, 255);
                spiritFills[i] = fill;
            }
        }

        private void RefreshSpirit(FightingSpirit spirit)
        {
            if (attacks.Iai.Active)
            {
                spiritTitle.text = attacks.Iai.Level switch
                {
                    0 => attacks.Iai.Succeeded ? "居合 · 识破" : "普通居合",
                    1 => attacks.Iai.Succeeded ? "一闪 · 识破" : "居合 · 一闪",
                    2 => attacks.Iai.Succeeded ? "断月 · 识破" : "居合 · 断月",
                    _ => attacks.Iai.Succeeded ? "无痕 · 识破" : "居合 · 无痕"
                };
            }
            else if (attacks.Iai.Charging)
            {
                spiritTitle.text = attacks.Iai.ChargeLevel switch
                {
                    1 => "一阶 · 一闪",
                    2 => "二阶 · 断月",
                    3 => "三阶 · 无痕",
                    _ => "居合 · 蓄势"
                };
            }
            else
            {
                spiritTitle.text = attacks.Stance.Ready ? "战意 · 已收刀" : attacks.Stance.Active ? "战意 · 纳刀中"
                    : attacks.Stance.Queued ? "收刀已排队"
                    : attacks.AvailableTechnique == AttackKind.Sheathe ? "战意 · 可收刀"
                    : attacks.Stance.Rejection switch
                    {
                        SheatheRejection.Stamina => "体力不足",
                    _ => "战意"
                    };
            }
            hint.text = attacks.Iai.Charging ? attacks.Iai.ChargeLevel == 0 ? "蓄势中，满一阶后松开可出刀" : chargeHint
                : attacks.Stance.Ready ? spirit.Levels > 0 ? readyHint : emptyHint
                : attacks.Stance.Active || attacks.Stance.Queued
                ? "松开轻重击，等战意栏显示“已收刀”"
                : attacks.AvailableTechnique == AttackKind.Sheathe ? sheatheHint : defaultHint;
            if (shownSpirit == spirit.Current) return;
            shownSpirit = spirit.Current;
            var levels = shownSpirit / spirit.PointsPerLevel;
            for (var i = 0; i < spiritFills.Length; i++) SetFill(spiritFills[i], (float)(levels - i));
            spiritValue.text = $"{shownSpirit:0.##} / {spirit.Maximum:0.##}";
        }

        private void CreateHealingPanel()
        {
            var panel = (RectTransform)Instantiate(chargePanel, chargePanel.transform.parent).transform;
            panel.name = "HealingPanel";
            ((RectTransform)chargePanel.transform).anchoredPosition += Vector2.up * 112;
            chargeTitle = chargePanel.transform.Find("Title").GetComponent<Text>();
            heavyTitle = chargeTitle.text;
            healingTitle = panel.Find("Title").GetComponent<Text>();
            healingTitle.name = "HealingTitle";
            healingTitle.rectTransform.anchoredPosition += Vector2.right * 50;
            healingTitle.resizeTextForBestFit = true;
            healingTitle.resizeTextMaxSize = 25;
            healingTitle.resizeTextMinSize = 14;
            healingCount = panel.Find("ChargeValue").GetComponent<Text>();
            healingCount.name = "HealingCount";
            var track = panel.Find("ChargeFillTrack");
            track.name = "HealingTrack";
            healingFill = (RectTransform)track.Find("ChargeFill");
            healingFill.name = "HealingFill";
            healingFill.GetComponent<Image>().color = new Color32(120, 207, 157, 255);
            // 小瓶轮廓沿用 HUD 的矩形图元，随面板缩放。
            void Icon(string id, float x, float y, float w, float h, Color32 color)
            {
                var part = new GameObject(id, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                part.transform.SetParent(panel, false);
                part.rectTransform.anchorMin = part.rectTransform.anchorMax = part.rectTransform.pivot = Vector2.up;
                part.rectTransform.anchoredPosition = new Vector2(x, -y);
                part.rectTransform.sizeDelta = new Vector2(w, h);
                part.raycastTarget = false;
                part.color = color;
            }
            var jade = new Color32(120, 207, 157, 255);
            var white = new Color32(225, 231, 210, 255);
            Icon("Bottle", 26, 28, 28, 26, jade);
            Icon("Neck", 33, 20, 14, 9, jade);
            Icon("Stopper", 31, 14, 18, 6, new Color32(211, 169, 99, 255));
            Icon("CrossH", 32, 39, 16, 4, white);
            Icon("CrossV", 38, 33, 4, 16, white);
            panel.gameObject.SetActive(true);
        }

        private void RefreshHealing(PlayerHealing healing)
        {
            if (shownUses != healing.Remaining)
            {
                shownUses = healing.Remaining;
                healingCount.text = $"{shownUses} / {healing.Capacity}";
            }
            SetFill(healingFill, healing.Active ? Mathf.Clamp01(healing.Elapsed / healing.ApplyAt)
                : (float)healing.Remaining / Mathf.Max(1, healing.Capacity));
        }

        private void RefreshBindingHint()
        {
            bindingRevision = input != null ? input.BindingRevision : 0;
            executionHint.text = Binding("LightAttack") + "  处决";
            if (healingTitle != null) healingTitle.text = Binding("Heal") + "  药剂";
            defaultHint = $"{Binding("LightAttack")} 轻击    {Binding("HeavyAttack")} 蓄力    {Binding("Dodge")} 闪避    "
                + $"{Binding("Defense")} 防御    "
                + $"{Binding("LockTarget")} 锁定    {Binding("Menu")} 菜单    {Binding("Heal")} 喝药";
            sheatheHint = $"{Binding("LightAttack")} ＋ {Binding("HeavyAttack")} 收刀    也可按住轻击再按重击    {Binding("Dodge")} 闪避";
            var heavy = Binding("HeavyAttack");
            var draw = $"{Binding("LightAttack")} 拔刀斩    点{heavy} 居合识破";
            readyHint = $"{draw}    按住{heavy} 蓄势    {Binding("Dodge")} 退出";
            emptyHint = $"{draw}    满一格可蓄势    {Binding("Dodge")} 退出";
            chargeHint = $"松开{heavy} 出刀    迎击瞬间可识破    每阶消耗一格";
            hint.text = defaultHint;
        }

        private void LateUpdate()
        {
            if (input != null && input.BindingRevision != bindingRevision) RefreshBindingHint();
            if (playerHealth != null)
            {
                vignette?.Sample(lastPlayerHealth, playerHealth.Current);
                RefreshHealth(playerHealth, playerValue, playerFill, ref lastPlayerHealth, ref lastPlayerMaximum);
            }
            if (attacks != null && attacks.Stamina != null) RefreshStamina(attacks.Stamina);
            if (attacks != null && attacks.Spirit != null) RefreshSpirit(attacks.Spirit);
            if (attacks != null && attacks.Healing != null) RefreshHealing(attacks.Healing);
            var visible = playerHealth != null && !(pause != null && (pause.IsPaused || pause.IsDeathVisible || pause.IsTransitioning));
            visibility.alpha = visible ? 1 : 0;
            if (!visible) return;
            numbers?.Refresh(viewCamera);
            RefreshTarget();
            RefreshExecution();
            RefreshCharge();
            RefreshContinuation();
            lightSequence?.Refresh(attacks, appearance && appearance.Feedback && appearance.Feedback.LightConnected);
            meters.Refresh();
        }

        private static void RefreshHealth(ActorHealth health, Text value, RectTransform fill, ref float last, ref float lastMaximum)
        {
            var current = health.Current;
            var maximum = health.Maximum;
            if (current == last && maximum == lastMaximum) return;
            last = current; lastMaximum = maximum;
            value.text = $"{current:0.#} / {maximum:0.#}";
            SetFill(fill, maximum > 0 ? current / maximum : 0);
        }

        private void RefreshTarget()
        {
            var locked = targetLock != null ? targetLock.CurrentTarget : null;
            var target = challengeTarget != null ? challengeTarget : locked;
            if (target != shownTarget)
            {
                shownTarget = target;
                meters.ResetTarget();
                targetHealth = target != null ? target.GetComponent<ActorHealth>() : null;
                targetEnemy = target != null ? target.GetComponent<EnemyAttackController>() : null;
                shownPosture = -1;
                lastTargetHealth = lastTargetMaximum = -1;
                if (target != null) targetName.text = target.DisplayName;
            }
            var valid = target != null && targetHealth != null && targetHealth.IsAlive;
            SetActive(targetPanel, valid && (challengeTarget == null || targetEnemy?.Approach?.HasStarted == true));
            if (!valid) { SetActive(lockMarker.gameObject, false); return; }
            RefreshHealth(targetHealth, targetValue, targetFill, ref lastTargetHealth, ref lastTargetMaximum);
            var phase = targetEnemy != null ? targetEnemy.BattlePhase : null;
            if (phase != null)
                targetName.text = phase.State switch
                {
                    BossPhaseState.Changing => "蚀刃将军 · 觉醒",
                    BossPhaseState.Second => "蚀刃将军 · 二阶",
                    _ => "蚀刃将军 · 一阶"
                };
            RefreshPosture();
            if (locked != target) { SetActive(lockMarker.gameObject, false); return; }
            var viewport = viewCamera.WorldToViewportPoint(target.AimPosition);
            var onScreen = viewport.z > 0 && viewport.x >= 0 && viewport.x <= 1 && viewport.y >= 0 && viewport.y <= 1;
            SetActive(lockMarker.gameObject, onScreen);
            if (!onScreen) return;
            // 使用视口锚点，避免读取相机移动后尚未刷新的画布世界变换。
            lockMarker.anchorMin = lockMarker.anchorMax = new Vector2(viewport.x, viewport.y);
            lockMarker.anchoredPosition = Vector2.zero;
        }

        private void RefreshExecution()
        {
            if (!attacks || !attacks.CanExecute)
            {
                SetActive(executionHint.gameObject, false);
                return;
            }
            var point = viewCamera.WorldToViewportPoint(attacks.Execution.Target.position + Vector3.up * 1.15f);
            var visible = point.z > 0 && point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1;
            SetActive(executionHint.gameObject, visible);
            if (!visible) return;
            var rect = executionHint.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(Mathf.Clamp(point.x, 0.12f, 0.88f), Mathf.Clamp(point.y, 0.12f, 0.75f));
            rect.anchoredPosition = Vector2.up * 52;
        }

        private void RefreshCharge()
        {
            var iai = attacks != null && attacks.Iai != null && attacks.Iai.Charging;
            var charging = playerHealth.IsAlive && attacks != null && attacks.isActiveAndEnabled && (iai || attacks.IsCharging);
            SetActive(chargePanel, charging);
            if (!charging) { lastChargePercent = -1; return; }
            chargeTitle.text = iai ? "居合蓄势" : heavyTitle;
            var progress = iai ? attacks.Iai.ChargeProgress : attacks.ChargeProgress;
            SetFill(chargeFill, progress);
            var percent = iai ? 101 + attacks.Iai.ChargeLevel : Mathf.FloorToInt(progress * 100);
            if (percent == lastChargePercent) return;
            lastChargePercent = percent;
            chargeValue.text = iai ? $"{attacks.Iai.ChargeLevel} / {attacks.Spirit.Levels} 阶" : $"{percent}%";
        }

        private void RefreshContinuation()
        {
            var combo = attacks != null ? attacks.Combo : null;
            var remaining = combo != null ? Mathf.Max(0, (float)(combo.ExpiresAt - Time.timeAsDouble)) : 0;
            var active = playerHealth.IsAlive && attacks != null && attacks.isActiveAndEnabled
                && (combo.DodgePreservationUsed || combo.ParryContinuation) && combo.NextIndex > 0 && remaining > 0;
            SetActive(continuationPanel, active);
            if (!active) { shownDeadline = 0; lastContinuationTenths = lastNextIndex = -1; return; }
            if (shownDeadline != combo.ExpiresAt)
            {
                shownDeadline = combo.ExpiresAt;
                continuationDuration = remaining;
            }
            SetFill(continuationFill, remaining / continuationDuration);
            var tenths = Mathf.CeilToInt(remaining * 10);
            if (tenths == lastContinuationTenths && combo.NextIndex == lastNextIndex) return;
            lastContinuationTenths = tenths; lastNextIndex = combo.NextIndex;
            continuationValue.text = $"轻击 {combo.NextIndex + 1}  ·  {tenths / 10f:0.0} 秒";
        }

        private string Binding(string name, string map = "Gameplay")
        {
            var path = map + "/" + name;
            return input != null ? input.GetBindingLabel(path, true)
                : InputBindingLabels.Describe(gameplayActions.FindAction(path), true);
        }

        private static void SetFill(RectTransform fill, float ratio) => fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1);
        private static void SetActive(GameObject panel, bool active) { if (panel.activeSelf != active) panel.SetActive(active); }
        private void OnDisable() { if (visibility != null) visibility.alpha = 0; }
        private void OnDestroy()
        {
            numbers?.Dispose();
            if (font != null) Destroy(font);
        }
    }
}
