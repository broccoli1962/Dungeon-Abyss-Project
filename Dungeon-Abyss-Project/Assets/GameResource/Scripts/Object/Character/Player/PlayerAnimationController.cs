using System;
using System.Collections.Generic;
using DdaIT.Object.Session;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DdaIT.Object.Character.Player
{
    /// <summary>서버가 확정한 손 아이템의 캐릭터 모션 단계다.</summary>
    public enum ItemAnimationPhase : byte
    {
        None, Eat, Drink, WeaponHold, AimEnter, AimHold, AimCancel, Fire, Redraw, LowerAfterShot, ThrowPrepare, Throw, ThrowCancel
    }

    public class PlayerAnimationController : AnimationController
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int CarryHandsHash = Animator.StringToHash("CarryHands");

        private static readonly int InputXHash = Animator.StringToHash("InputX");
        private static readonly int InputYHash = Animator.StringToHash("InputY");
        private static readonly int AimHash = Animator.StringToHash("IsAiming");
        private static readonly int BowLowerDrawHash = Animator.StringToHash("BowLowerDraw");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int LifeHash = Animator.StringToHash("LifeState");

        private static readonly int LocomotionState = Animator.StringToHash("Base Layer.Locomotion");
        private static readonly int StrafeState = Animator.StringToHash("Base Layer.Strafe");
        private static readonly int DownState = Animator.StringToHash("Base Layer.Down");
        private static readonly int DeadState = Animator.StringToHash("Base Layer.Dead");
        private static readonly int EmptyAttackState = Animator.StringToHash("ItemAction.Empty");
        private static readonly int AttackState = Animator.StringToHash("ItemAction.MeleeAttack");

        private RuntimeAnimatorController _defaultController;
        private int _itemLayer;
        private int _footworkLayer;
        private ItemAnimationPhase _itemPhase;
        private bool _moving;
        private float _itemSecondsRemaining;
        private float _footworkBlend, _lowerBlend, _itemBlend;
        private float _throwRelease = -1f;
        internal float ThrowRelease => _throwRelease;
        private const float STRAFE_EXIT_SECONDS = 0.42f;
        private readonly Dictionary<ItemAnimationPhase, AnimationClip> _baseItemClips = new();
        private readonly Dictionary<ItemAnimationPhase, AnimationClip> _itemClips = new();

        private LifeState _lifeState = LifeState.Absent;
        private bool _hasLifeState;
        private const float ATTACK_RELEASE_SECONDS = 0.1f;
        // 판정이 끝나는 클립 후반 1/3에서 현재 조준·이동 자세로 복귀한다.
        private const float ATTACK_RECOVERY_START = 0.66f;

        protected override void Awake()
        {
            base.Awake();
            _defaultController = _animator.runtimeAnimatorController;
            _itemLayer = _animator.GetLayerIndex("ItemAction");
            _footworkLayer = _animator.GetLayerIndex("ItemFootwork");
            CacheItemClips();
            _itemBlend = _animator.GetFloat("ItemBlendSeconds");
            _lowerBlend = Mathf.Max(0.001f, _animator.GetFloat("LowerBlendSeconds"));
            _footworkBlend = Mathf.Max(0.001f, _animator.GetFloat("FootworkBlendSeconds"));
            CacheThrowRelease();
        }

        private void CacheItemClips()
        {
            if (_defaultController == null || _itemLayer < 0)
                return;

            // 상태에 연결된 실제 클립을 조사한다. 캐릭터의 현재 자세에는 적용하지 않는다.
            var graph = PlayableGraph.Create("Item action clips");
            try
            {
                var playable = AnimatorControllerPlayable.Create(graph, _defaultController);
                var output = AnimationPlayableOutput.Create(graph, "ItemAction", null);
                output.SetSourcePlayable(playable);
                graph.Play();
                graph.Evaluate(0f);
                playable.SetLayerWeight(_itemLayer, 1f);
                foreach (ItemAnimationPhase phase in Enum.GetValues(typeof(ItemAnimationPhase)))
                {
                    if (phase == ItemAnimationPhase.None) continue;
                    playable.Play("ItemAction." + phase, _itemLayer, 0f);
                    graph.Evaluate(0f);
                    var clips = playable.GetCurrentAnimatorClipInfo(_itemLayer);
                    if (clips.Length > 0)
                        _baseItemClips[phase] = _itemClips[phase] = clips[0].clip;
                    else
                        Debug.LogError($"[PlayerAnimationController] ItemAction.{phase}에 클립이 없습니다.", this);
                }
            }
            finally
            {
                graph.Destroy();
            }
        }

        private void SelectItemController(AnimatorOverrideController animatorOverride)
        {
            RuntimeAnimatorController controller = animatorOverride != null ? animatorOverride : _defaultController;
            if (_animator.runtimeAnimatorController == controller) return;

            _animator.runtimeAnimatorController = controller;
            // 오버라이드가 다시 바인딩한 곡선을 현재 보폭에서 평가한 뒤 새 휴대 자세로 전환한다.
            if (_animator.isActiveAndEnabled && _animator.isInitialized)
                _animator.Update(0f);
            foreach (var entry in _baseItemClips)
                _itemClips[entry.Key] = animatorOverride != null ? animatorOverride[entry.Value] ?? entry.Value : entry.Value;
            CacheThrowRelease();
        }

        private void CacheThrowRelease()
        {
            _throwRelease = -1f;
            if (!_itemClips.TryGetValue(ItemAnimationPhase.Throw, out var clip)) return;
            foreach (var marker in clip.events)
            {
                if (marker.functionName != "ReleaseProjectile") continue;
                if (_throwRelease >= 0f || marker.time < 0f || marker.time > clip.length)
                {
                    _throwRelease = -1f;
                    break;
                }
                _throwRelease = marker.time;
            }
            if (_throwRelease < 0f)
                Debug.LogWarning($"[PlayerAnimationController] {clip.name}에 유효한 ReleaseProjectile 이벤트가 하나 필요합니다.", this);
        }

        /// <summary>현재 장착 모델과 관계없이 해당 모션에 연결된 실제 클립 길이를 반환한다.</summary>
        public float GetItemMotionDuration(ItemAnimationPhase phase) =>
            _itemClips.TryGetValue(phase, out var clip) ? clip.length : 0f;

        /// <summary>장착 컨트롤러를 선택하고 경과 시간에 맞춰 아이템 동작을 재생한다.</summary>
        public void ApplyItemMotion(AnimatorOverrideController animatorOverride, ItemAnimationPhase phase,
            float elapsedSeconds, HeldItemCarry carryHands = HeldItemCarry.None, float drawAtRelease = 0f)
        {
            SelectItemController(animatorOverride);
            SetAnimationInt(CarryHandsHash, carryHands <= HeldItemCarry.Both ? (int)carryHands : (int)HeldItemCarry.None);
            if (_itemLayer < 0)
                return;

            _itemPhase = phase;
            if (phase == ItemAnimationPhase.None || !_itemClips.TryGetValue(phase, out var clip) || clip.empty || clip.length <= 0f)
            {
                _itemPhase = ItemAnimationPhase.None;
                // None의 상체 가중치는 Apply에서 낮춰 투척 준비 취소와 베기 회복을 블렌딩한다.
                if (_footworkLayer >= 0) _animator.SetLayerWeight(_footworkLayer, 0f);
                return;
            }

            float age = Mathf.Max(0f, elapsedSeconds);
            float offset = clip.isLooping ? Mathf.Repeat(age, clip.length) : Mathf.Min(age, clip.length);
            if (phase == ItemAnimationPhase.LowerAfterShot)
                SetAnimationFloat(BowLowerDrawHash, Mathf.SmoothStep(0f, 1f, drawAtRelease));
            _itemSecondsRemaining = clip.length - offset;
            _animator.SetLayerWeight(_itemLayer, IsLowering ? LowerWeight() : 1f);
            if (!UsesFootwork && _footworkLayer >= 0) _animator.SetLayerWeight(_footworkLayer, 0f);
            _animator.CrossFadeInFixedTime("ItemAction." + phase, _itemBlend, _itemLayer, offset);
        }

        private bool IsLowering => _itemPhase is ItemAnimationPhase.AimCancel or ItemAnimationPhase.LowerAfterShot;
        private bool UsesFootwork => IsLowering || _itemPhase is ItemAnimationPhase.AimEnter or ItemAnimationPhase.AimHold;

        private float LowerWeight() => Mathf.SmoothStep(0f, 1f, _itemSecondsRemaining / _lowerBlend);

        private void Update() => UpdateItemBlend(Time.deltaTime);

        private void UpdateItemBlend(float deltaTime)
        {
            if (!UsesFootwork) return;

            _itemSecondsRemaining = Mathf.Max(0f, _itemSecondsRemaining - deltaTime);
            float weight = 1f;
            if (IsLowering)
            {
                weight = LowerWeight();
                _animator.SetLayerWeight(_itemLayer, weight);
            }
            if (_footworkLayer < 0) return;

            // 제자리에서는 클립의 디딤을 따르고 이동 중에는 스트레이프의 보폭을 따른다.
            float target = _moving || _itemPhase == ItemAnimationPhase.AimHold ? 0f : weight;
            float footwork = Mathf.MoveTowards(_animator.GetLayerWeight(_footworkLayer), target, deltaTime / _footworkBlend);
            _animator.SetLayerWeight(_footworkLayer, footwork);
        }

        /// <summary>생명 상태가 바뀌면 동작을 정리하고 해당 자세로 전환한다.</summary>
        public void ApplyLifeState(LifeState state){
            if(_hasLifeState && _lifeState == state)
                return;

            _hasLifeState = true;
            _lifeState = state;
            if (state != LifeState.Alive)
            {
                _itemPhase = ItemAnimationPhase.None;
                if (_itemLayer >= 0) _animator.SetLayerWeight(_itemLayer, 0f);
                if (_footworkLayer >= 0) _animator.SetLayerWeight(_footworkLayer, 0f);
            }
            SetAnimationInt(LifeHash, (int)state);
            _animator.ResetTrigger(HitHash);
            _animator.ResetTrigger(AttackHash);
            ResetLocomotionParameters();

            if(_itemLayer >= 0){
                _animator.Play(EmptyAttackState, _itemLayer, 0f);
                _animator.SetLayerWeight(_itemLayer, 0f);
            }

            switch(state){
                case LifeState.Alive:
                    _animator.CrossFadeInFixedTime(LocomotionState, 0.08f, 0, 0f);
                    break;
                case LifeState.Down:
                    _animator.CrossFadeInFixedTime(DownState, 0.08f, 0, 0f);
                    break;
                case LifeState.Dead:
                    _animator.CrossFadeInFixedTime(DeadState, 0.08f, 0, 0f);
                    break;
            }
        }

        public void Apply(in CharacterPresentation p, float dt)
        {
            // Animator 재초기화 후에도 상태 전이 조건을 세션의 생명 상태와 동기화한다.
            SetAnimationInt(LifeHash, (int)_lifeState);
            if(_lifeState != LifeState.Alive){
                ResetLocomotionParameters();
                return;
            }

            _moving = p.SpeedRatio > 0f;
            bool repeatingShot = _itemPhase is ItemAnimationPhase.Fire or ItemAnimationPhase.Redraw;
            bool bowPhase = UsesFootwork || repeatingShot || _itemPhase == ItemAnimationPhase.WeaponHold;
            bool hasFootwork = bowPhase && _footworkLayer >= 0 && GetItemMotionDuration(ItemAnimationPhase.AimCancel) > 0f;
            // 첫 발을 즉시 쏴도 디딤을 마친 아래에 이미 활 스트레이프가 재생되고 있어야 한다.
            bool stanceReady = _itemPhase == ItemAnimationPhase.AimHold ||
                (_itemPhase == ItemAnimationPhase.AimEnter && _itemSecondsRemaining <= _footworkBlend);
            bool startingLower = !_moving && IsLowering &&
                GetItemMotionDuration(_itemPhase) - _itemSecondsRemaining < _footworkBlend;
            bool baseAim = repeatingShot || startingLower || (p.IsAiming && (!hasFootwork || _moving || stanceReady));
            bool leavingMovingAim = hasFootwork && _moving && !baseAim && _animator.GetBool(AimHash);
            SetAnimationBool(AimHash, baseAim);
            if (leavingMovingAim)
            {
                var stride = _animator.GetCurrentAnimatorStateInfo(0);
                if (stride.fullPathHash == StrafeState && stride.length > 0f)
                    _animator.CrossFade(LocomotionState, STRAFE_EXIT_SECONDS / stride.length, 0, Mathf.Repeat(stride.normalizedTime, 1f));
            }
            if(_itemLayer >= 0 && _itemPhase == ItemAnimationPhase.None){
                float weight = p.IsAttacking ? GetAttackPoseWeight() : Mathf.MoveTowards(
                    _animator.GetLayerWeight(_itemLayer), 0f, dt / ATTACK_RELEASE_SECONDS);
                _animator.SetLayerWeight(_itemLayer, weight);
            }
            if (p.IsAiming || repeatingShot || IsLowering)
            {
                var local = transform.InverseTransformDirection(p.MoveDirection);
                SetAnimationFloat(InputXHash, local.x, 0.1f, dt);
                SetAnimationFloat(InputYHash, local.z, 0.1f, dt);
            }
            else
            {
                SetAnimationFloat(InputXHash, 0f, 0.1f, dt);
                SetAnimationFloat(InputYHash, 0f, 0.1f, dt);
            }
            SetAnimationFloat(SpeedHash, p.IsAiming ? 0f : p.SpeedRatio, p.IsAiming ? 0.1f : 0.15f, dt);
        }

        /// <summary>이전 원격 공격의 재생을 끝내고 다음 공격 전이를 준비한다.</summary>
        public void ResetAttackLayer()
        {
            if (_itemLayer >= 0)
                _animator.Play(EmptyAttackState, _itemLayer, 0f);
        }

        internal void SeekMeleeAttack(float elapsedSeconds)
        {
            if (_itemLayer < 0 || elapsedSeconds <= _itemBlend)
                return;

            _animator.ResetTrigger(AttackHash);
            _animator.PlayInFixedTime(AttackState, _itemLayer, elapsedSeconds);
        }

        public void PlayHit(){
            if(_lifeState != LifeState.Alive){
                return;
            }

            SetAnimationTrigger(HitHash);
        }

        private float GetAttackPoseWeight(){
            var state = _animator.GetCurrentAnimatorStateInfo(_itemLayer);
            if(state.fullPathHash != AttackState)
                return 1f;

            float recovery = Mathf.InverseLerp(ATTACK_RECOVERY_START, 1f, state.normalizedTime);
            // 마지막 AttackEnd 이벤트까지 레이어 평가를 유지한다.
            return Mathf.SmoothStep(1f, 0.001f, recovery);
        }

        private void ResetLocomotionParameters(){
            SetAnimationBool(AimHash, false);
            SetAnimationFloat(InputXHash, 0f);
            SetAnimationFloat(InputYHash, 0f);
            SetAnimationFloat(SpeedHash, 0f);
        }
    }
}
