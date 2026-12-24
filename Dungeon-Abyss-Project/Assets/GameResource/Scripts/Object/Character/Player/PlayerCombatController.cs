using System.Collections.Generic;
using DdaIT.Object.Session;
using R3;
using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    public class PlayerCombatController : CombatController
    {
        private readonly List<HitTarget> _pendingHits = new();

        /// <summary>서버에서 조회한 무기 충돌을 세션 타격 대상으로 변환한다.</summary>
        protected override void Awake()
        {
            base.Awake();
            WeaponHit.Subscribe(OnWeaponHit).AddTo(this);
        }

        private HeldItemAction _heldAction;
        private ItemAnimationPhase _phase;

        internal void SetHeldAction(HeldItemAction action, ItemAnimationPhase phase)
        {
            _heldAction = action;
            _phase = phase;
        }

        /// <summary>검은 기존 베기를 시작하고 활은 완전 당김 상태에서만 발사를 승인한다.</summary>
        protected override bool TryStartAttack()
        {
            return _heldAction switch
            {
                HeldItemAction.Melee => HasWeapon && base.TryStartAttack(),
                HeldItemAction.Bow => _phase == ItemAnimationPhase.AimHold,
                _ when _phase == ItemAnimationPhase.ThrowPrepare => true,
                _ => false
            };
        }

        private void OnWeaponHit(Collider other)
        {
            if (other == null || other.transform.IsChildOf(transform))
                return;

            if (other.TryGetComponent<IHitReceiver>(out var receiver) && receiver.TryHit(this, out var target))
                _pendingHits.Add(target);
        }

        /// <summary>누적된 타격을 시뮬레이션 버퍼에 옮기고 비운다.</summary>
        public void DrainHit(List<HitTarget> hits)
        {
            hits.AddRange(_pendingHits);
            ClearHits();
        }

        /// <summary>상태 전환 전에 수집한 타격을 버린다.</summary>
        public void ClearHits() => _pendingHits.Clear();
    }
}
