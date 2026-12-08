using System;
using DdaIT.Object.Character.Player;
using DdaIT.Object.Management;
using DdaIT.Object.Session;
using R3;
using Unity.Netcode;
using UnityEngine;

namespace DdaIT.Object.Character
{
    public partial class PlayerNetwork
    {
        private struct HandState : INetworkSerializable, IEquatable<HandState>
        {
            public int Slot;
            public int Item;
            public uint Revision;
            public HeldItemAction Action;
            public ItemAnimationPhase Phase;
            public double Started;
            public bool Swinging;

            public bool Equals(HandState other) =>
                Slot == other.Slot && Item == other.Item && Revision == other.Revision &&
                Action == other.Action && Phase == other.Phase && Started.Equals(other.Started) && Swinging == other.Swinging;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Slot);
                serializer.SerializeValue(ref Item);
                serializer.SerializeValue(ref Revision);
                serializer.SerializeValue(ref Action);
                serializer.SerializeValue(ref Phase);
                serializer.SerializeValue(ref Started);
                serializer.SerializeValue(ref Swinging);
            }
        }

        [SerializeField] private GameObject _arrowPrefab;
        private readonly NetworkVariable<HandState> _hand = new();
        private IDisposable _handSelection;
        private IDisposable _serverInventoryChanged;
        private int _requestedSlot;
        private bool _worldAim;
        private bool IsUsingConsumable => _hand.Value.Phase is ItemAnimationPhase.Drink or ItemAnimationPhase.Eat;
        private double ServerNow => NetworkManager.ServerTime.Time;

        private void SpawnEquipment()
        {
            _hand.OnValueChanged += OnHandChanged;
            if (IsServer)
            {
                _worldAim = false;
                _requestedSlot = 0;
                _hand.Value = default;
                _serverInventoryChanged = _driver.Inventory.Changed.Subscribe(_ => ApplyRequestedSlot());
                ApplyRequestedSlot();
            }
            _handItems.Show(_hand.Value.Item);
            PresentEquipment();
        }

        private void DespawnEquipment()
        {
            _hand.OnValueChanged -= OnHandChanged;
            _serverInventoryChanged?.Dispose();
            _serverInventoryChanged = null;
            _handSelection?.Dispose();
            _handSelection = null;
            _handItems.Show(0);
            _pawn.ApplyHeldAction(HeldItemAction.None, null, ItemAnimationPhase.None, 0f);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestHandItemRpc(int slot)
        {
            if ((uint)slot >= LocalPlayerDriver.QuickSlotCount) return;
            _requestedSlot = slot;
            ApplyRequestedSlot();
        }

        private void ApplyRequestedSlot()
        {
            if (IsUsingConsumable || _pawn.IsAttacking) return;
            _driver.Inventory.TryGetSlot(_requestedSlot, out int id, out _);
            bool equipped = TableManager.TryGetHeldItem(id, out var definition);
            if (!equipped) id = 0;
            var hand = _hand.Value;
            if (hand.Item == id && hand.Slot == _requestedSlot) return;

            hand.Item = id;
            hand.Slot = _requestedSlot;
            hand.Revision++;
            hand.Action = equipped ? definition.Action : HeldItemAction.None;
            hand.Phase = hand.Action == HeldItemAction.Bow
                ? (_worldAim ? ItemAnimationPhase.AimEnter : ItemAnimationPhase.WeaponHold)
                : ItemAnimationPhase.None;
            hand.Started = ServerNow;
            hand.Swinging = false;
            _hand.Value = hand;
        }

        private void OnHandChanged(HandState previous, HandState current)
        {
            if (!IsServer && previous.Swinging && !current.Swinging)
                _pawn.EndReplicatedAttack();
            if (previous.Item != current.Item)
                _handItems.Show(current.Item);
            PresentEquipment();
        }

        private void PresentEquipment()
        {
            var hand = _hand.Value;
            var phase = _pawn.CanAct ? hand.Phase : ItemAnimationPhase.None;
            var controller = _pawn.CanAct && TableManager.TryGetHeldItem(hand.Item, out var definition)
                ? definition.AnimatorOverride : null;
            _pawn.ApplyHeldAction(_pawn.CanAct ? hand.Action : HeldItemAction.None, controller, phase,
                Mathf.Max(0f, (float)(ServerNow - hand.Started)));
            if (!IsServer && hand.Swinging && _pawn.CanAct)
                _pawn.PlayReplicatedAttack(Mathf.Max(0f, (float)(ServerNow - hand.Started)));
            UpdateBowPose();
        }

        private void UpdateBowPose()
        {
            var hand = _hand.Value;
            if (hand.Action != HeldItemAction.Bow) return;
            bool nocked = _pawn.CanAct && hand.Phase is ItemAnimationPhase.AimEnter
                or ItemAnimationPhase.AimHold or ItemAnimationPhase.AimCancel;
            _handItems.SetBowPose(nocked ? DrawAmount(hand) : 0f, nocked);
        }

        private float DrawAmount(HandState hand)
        {
            if (hand.Phase == ItemAnimationPhase.AimHold) return 1f;
            float duration = _pawn.GetItemMotionDuration(hand.Phase);
            if (duration <= 0f) return 0f;
            float progress = Mathf.Clamp01((float)(ServerNow - hand.Started) / duration);
            return hand.Phase == ItemAnimationPhase.AimCancel ? 1f - progress : progress;
        }

        private void UpdateAim(bool aiming)
        {
            if (_worldAim == aiming) return;
            _worldAim = aiming;
            var hand = _hand.Value;
            if (hand.Action != HeldItemAction.Bow || hand.Phase == ItemAnimationPhase.Fire) return;
            float draw = hand.Phase == ItemAnimationPhase.WeaponHold ? 0f : DrawAmount(hand);
            var next = aiming ? ItemAnimationPhase.AimEnter : ItemAnimationPhase.AimCancel;
            float offset = (aiming ? draw : 1f - draw) * _pawn.GetItemMotionDuration(next);
            SetPhase(next, ServerNow - offset);
        }

        private void SetPhase(ItemAnimationPhase phase, double start, bool swinging = false)
        {
            var hand = _hand.Value;
            hand.Phase = phase;
            hand.Started = start;
            hand.Swinging = swinging;
            _hand.Value = hand;
        }

        private void ResetEquipmentAction()
        {
            _worldAim = false;
            SetPhase(_hand.Value.Action == HeldItemAction.Bow ? ItemAnimationPhase.WeaponHold : ItemAnimationPhase.None, ServerNow);
            ApplyRequestedSlot();
        }

        private void AdvanceEquipment()
        {
            var hand = _hand.Value;
            if (hand.Swinging && !_pawn.IsAttacking)
            {
                SetPhase(ItemAnimationPhase.None, ServerNow);
                ApplyRequestedSlot();
                return;
            }
            if (hand.Phase is ItemAnimationPhase.None or ItemAnimationPhase.WeaponHold or ItemAnimationPhase.AimHold)
                return;

            double end = hand.Started + _pawn.GetItemMotionDuration(hand.Phase);
            if (ServerNow < end) return;
            switch (hand.Phase)
            {
                case ItemAnimationPhase.AimEnter:
                    SetPhase(ItemAnimationPhase.AimHold, end);
                    break;
                case ItemAnimationPhase.AimCancel:
                    SetPhase(ItemAnimationPhase.WeaponHold, end);
                    break;
                case ItemAnimationPhase.Fire:
                    SetPhase(_worldAim ? ItemAnimationPhase.AimEnter : ItemAnimationPhase.WeaponHold, end);
                    break;
                case ItemAnimationPhase.Eat:
                case ItemAnimationPhase.Drink:
                    SetPhase(ItemAnimationPhase.None, end);
                    _driver.Inventory.TryConsumeOne(hand.Slot, hand.Item);
                    ApplyRequestedSlot();
                    break;
            }
        }

        private void RequestAttack()
        {
            if (!IsSpawned || !IsOwner || !_pawn.CanAct || !_driver.InputEnabled) return;
            var hand = _hand.Value;
            if (_driver.SelectedQuickSlot.CurrentValue != hand.Slot || _driver.SelectedItemId != hand.Item) return;
            if (hand.Action is HeldItemAction.Melee or HeldItemAction.Bow && !_driver.WorldAimHeld) return;
            if (hand.Action == HeldItemAction.Bow && hand.Phase != ItemAnimationPhase.AimHold &&
                (hand.Phase != ItemAnimationPhase.AimEnter || DrawAmount(hand) < 1f)) return;
            RequestAttackRpc(hand.Revision);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestAttackRpc(uint revision)
        {
            if (_simulation == null || !_simulation.CanPlayerAct(Slot)) return;
            AdvanceEquipment();
            var hand = _hand.Value;
            if (hand.Revision != revision || hand.Slot != _requestedSlot || hand.Swinging || IsUsingConsumable ||
                !_driver.Inventory.TryGetSlot(hand.Slot, out int id, out _) || id != hand.Item) return;

            if (hand.Action is HeldItemAction.Eat or HeldItemAction.Drink)
            {
                var phase = hand.Action == HeldItemAction.Eat ? ItemAnimationPhase.Eat : ItemAnimationPhase.Drink;
                if (_pawn.GetItemMotionDuration(phase) > 0f)
                    SetPhase(phase, ServerNow);
                return;
            }
            if (!_worldAim || !_pawn.TryPlayAttack()) return;
            if (hand.Action == HeldItemAction.Melee)
            {
                SetPhase(ItemAnimationPhase.None, ServerNow, true);
                return;
            }
            SetPhase(ItemAnimationPhase.Fire, ServerNow);
            Vector3 direction = Quaternion.Euler(0f, _pose.Value.Yaw, 0f) * Vector3.forward;
            LaunchArrowRpc(_handItems.ArrowOrigin, direction);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void LaunchArrowRpc(Vector3 origin, Vector3 direction)
        {
            var arrow = Instantiate(_arrowPrefab, origin, Quaternion.LookRotation(direction));
            arrow.AddComponent<PlayerArrowFlight>().Launch(transform, IsServer ? OnArrowImpact : null);
        }

        private void OnArrowImpact(Collider collider)
        {
            if (!IsSpawned || _simulation == null) return;
            var receiver = collider.GetComponentInParent<IHitReceiver>();
            if (receiver != null && receiver.TryHit(this, out var target))
                _simulation.ResolveHit(new HitTarget(HitTargetKind.Player, Slot.Value), target);
        }
    }
}
