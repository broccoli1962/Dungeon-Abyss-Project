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
        None, Eat, Drink, WeaponHold, AimEnter, AimHold, AimCancel, Fire
    }

    public class PlayerAnimationController : AnimationController
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int CarryHandsHash = Animator.StringToHash("CarryHands");
        private static readonly int InputXHash = Animator.StringToHash("InputX");
        private static readonly int InputYHash = Animator.StringToHash("InputY");
        private static readonly int AimHash = Animator.StringToHash("IsAiming");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int LifeHash = Animator.StringToHash("LifeState");

        private static readonly int LocomotionState = Animator.StringToHash("Base Layer.Locomotion");
        private static readonly int DownState = Animator.StringToHash("Base Layer.Down");
        private static readonly int DeadState = Animator.StringToHash("Base Layer.Dead");
        private static readonly int EmptyAttackState = Animator.StringToHash("Attack.Empty");
        private static readonly int AttackState = Animator.StringToHash("Attack.Attack");

        private RuntimeAnimatorController _baseController;
        private int _itemLayer;
        private readonly Dictionary<ItemAnimationPhase, AnimationClip> _baseItemClips = new();
        private readonly Dictionary<ItemAnimationPhase, AnimationClip> _itemClips = new();

        private LifeState _lifeState = LifeState.Absent;
        private bool _hasLifeState;
        private int _attackLayer = -1;
        private float _attackWeight;
        private const float ATTACK_RELEASE_SECONDS = 0.1f;
        // 판정이 끝나는 클립 후반 1/3에서 현재 조준·이동 자세로 복귀한다.
        private const float ATTACK_RECOVERY_START = 0.66f;

        protected override void Awake()
        {
            base.Awake();
            _baseController = _animator.runtimeAnimatorController;
            _itemLayer = _animator.GetLayerIndex("ItemAction");
            CacheItemClips();
            _attackLayer = _animator.GetLayerIndex("Attack");
            if(_attackLayer >= 0){
                _attackWeight = _animator.GetLayerWeight(_attackLayer);
                _animator.SetLayerWeight(_attackLayer, 0f);
            }
        }

        private void CacheItemClips()
        {
            if (_baseController == null || _itemLayer < 0)
                return;

            // 상태에 연결된 실제 클립을 조사한다. 캐릭터의 현재 자세에는 적용하지 않는다.
            var graph = PlayableGraph.Create("Item action clips");
            try
            {
                var playable = AnimatorControllerPlayable.Create(graph, _baseController);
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
            RuntimeAnimatorController controller = animatorOverride != null ? animatorOverride : _baseController;
            if (_animator.runtimeAnimatorController == controller) return;

            _animator.runtimeAnimatorController = controller;
            foreach (var entry in _baseItemClips)
                _itemClips[entry.Key] = animatorOverride != null ? animatorOverride[entry.Value] ?? entry.Value : entry.Value;
        }

        /// <summary>현재 장착 모델과 관계없이 해당 모션에 연결된 실제 클립 길이를 반환한다.</summary>
        public float GetItemMotionDuration(ItemAnimationPhase phase) =>
            _itemClips.TryGetValue(phase, out var clip) ? clip.length : 0f;

        /// <summary>장착 컨트롤러를 선택하고 경과 시간에 맞춰 상체 상태를 재생한다.</summary>
        public void ApplyItemMotion(AnimatorOverrideController animatorOverride, ItemAnimationPhase phase,
            float elapsedSeconds, HeldItemCarry carryHands = HeldItemCarry.None)
        {
            SelectItemController(animatorOverride);
            SetAnimationFloat(CarryHandsHash, (float)carryHands);
            if (_itemLayer < 0)
                return;

            if (phase == ItemAnimationPhase.None || !_itemClips.TryGetValue(phase, out var clip) || clip.empty || clip.length <= 0f)
            {
                _animator.SetLayerWeight(_itemLayer, 0f);
                return;
            }

            float age = Mathf.Max(0f, elapsedSeconds);
            float offset = clip.isLooping ? Mathf.Repeat(age, clip.length) : Mathf.Min(age, clip.length);
            _animator.SetLayerWeight(_itemLayer, 1f);
            _animator.CrossFadeInFixedTime("ItemAction." + phase, 0.08f, _itemLayer, offset);
        }

        /// <summary>생명 상태가 바뀌면 동작을 정리하고 해당 자세로 전환한다.</summary>
        public void ApplyLifeState(LifeState state){
            if(_hasLifeState && _lifeState == state)
                return;

            _hasLifeState = true;
            _lifeState = state;
            if (state != LifeState.Alive && _itemLayer >= 0)
                _animator.SetLayerWeight(_itemLayer, 0f);
            SetAnimationInt(LifeHash, (int)state);
            _animator.ResetTrigger(HitHash);
            _animator.ResetTrigger(AttackHash);
            ResetLocomotionParameters();

            if(_attackLayer >= 0){
                _animator.Play(EmptyAttackState, _attackLayer, 0f);
                _animator.SetLayerWeight(_attackLayer, 0f);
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

            SetAnimationBool(AimHash, p.IsAiming);
            if(_attackLayer >= 0){
                float weight = p.IsAttacking ? GetAttackPoseWeight() : Mathf.MoveTowards(
                    _animator.GetLayerWeight(_attackLayer), 0f, _attackWeight * dt / ATTACK_RELEASE_SECONDS);
                _animator.SetLayerWeight(_attackLayer, weight);
            }
            if (p.IsAiming)
            {
                var local = transform.InverseTransformDirection(p.MoveDirection);
                SetAnimationFloat(InputXHash, local.x, 0.1f, dt);
                SetAnimationFloat(InputYHash, local.z, 0.1f, dt);
                SetAnimationFloat(SpeedHash, 0f, 0.1f, dt);
            }
            else
            {
                SetAnimationFloat(SpeedHash, p.SpeedRatio, 0.15f, dt);
                SetAnimationFloat(InputXHash, 0f, 0.1f, dt);
                SetAnimationFloat(InputYHash, 0f, 0.1f, dt);
            }
        }

        /// <summary>이전 원격 공격의 재생을 끝내고 다음 공격 전이를 준비한다.</summary>
        public void ResetAttackLayer()
        {
            if (_attackLayer >= 0)
                _animator.Play(EmptyAttackState, _attackLayer, 0f);
        }

        internal void SeekMeleeAttack(float elapsedSeconds)
        {
            if (_attackLayer < 0 || elapsedSeconds <= 0.08f)
                return;

            _animator.ResetTrigger(AttackHash);
            _animator.PlayInFixedTime(AttackState, _attackLayer, elapsedSeconds);
        }

        public void PlayHit(){
            if(_lifeState != LifeState.Alive){
                return;
            }

            SetAnimationTrigger(HitHash);
        }

        private float GetAttackPoseWeight(){
            var state = _animator.GetCurrentAnimatorStateInfo(_attackLayer);
            if(state.fullPathHash != AttackState)
                return _attackWeight;

            float recovery = Mathf.InverseLerp(ATTACK_RECOVERY_START, 1f, state.normalizedTime);
            // 마지막 AttackEnd 이벤트까지 레이어 평가를 유지한다.
            return _attackWeight * Mathf.SmoothStep(1f, 0.001f, recovery);
        }

        private void ResetLocomotionParameters(){
            SetAnimationBool(AimHash, false);
            SetAnimationFloat(InputXHash, 0f);
            SetAnimationFloat(InputYHash, 0f);
            SetAnimationFloat(SpeedHash, 0f);
        }
    }
}
