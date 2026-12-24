using System;
using Cysharp.Threading.Tasks;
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
            public uint ActionId;
            public HeldItemAction Action;
            public ItemAnimationPhase Phase;
            public double Started;
            public float DrawAtRelease;
            public bool Swinging;

            public bool Equals(HandState other) =>
                Slot == other.Slot && Item == other.Item && Revision == other.Revision && ActionId == other.ActionId &&
                Action == other.Action && Phase == other.Phase && Started.Equals(other.Started) &&
                DrawAtRelease.Equals(other.DrawAtRelease) && Swinging == other.Swinging;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Slot);
                serializer.SerializeValue(ref Item);
                serializer.SerializeValue(ref Revision);
                serializer.SerializeValue(ref ActionId);
                serializer.SerializeValue(ref Action);
                serializer.SerializeValue(ref Phase);
                serializer.SerializeValue(ref Started);
                serializer.SerializeValue(ref DrawAtRelease);
                serializer.SerializeValue(ref Swinging);
            }
        }

        [SerializeField] private GameObject _arrowPrefab;
        private readonly NetworkVariable<HandState> _hand = new();
        private IDisposable _handSelection;
        private IDisposable _equipmentInventoryChanged;
        private int _equipmentLifetime;
        private int _requestedSlot;
        private bool _worldAim;
        private bool _throwQueued, _throwReleased;
        private uint _launchSequence, _lastLaunch;
        private uint _attackRequest, _lastAttackRequest;
        private ulong _lastRequester;
        private bool EquipmentLocked => _hand.Value.Phase is ItemAnimationPhase.Drink or ItemAnimationPhase.Eat or ItemAnimationPhase.Throw;
        private double ServerNow => NetworkManager.ServerTime.Time;

        private void SpawnEquipment()
        {
            _lastLaunch = _launchSequence = 0;
            _attackRequest = _lastAttackRequest = 0;
            _throwQueued = _throwReleased = false;
            _hand.OnValueChanged += OnHandChanged;
            if (IsServer)
            {
                _worldAim = false;
                _requestedSlot = 0;
                _hand.Value = default;
            }
            _equipmentInventoryChanged = _driver.Inventory.Changed.Subscribe(_ => PrepareQuickSlots());
            PrepareQuickSlots();
            PresentEquipment();
        }

        private void PrepareQuickSlots()
        {
            if (!IsServer && !IsOwner) return;
            for (int i = 0; i < LocalPlayerDriver.QuickSlotCount; i++)
                if (_driver.Inventory.TryGetSlot(i, out int id, out _))
                    TableManager.PrepareHeldItemAsync(id).Forget();
            if (IsServer) ApplyRequestedSlot();
        }

        private void DespawnEquipment()
        {
            _hand.OnValueChanged -= OnHandChanged;
            _equipmentLifetime++;
            _equipmentInventoryChanged?.Dispose();
            _equipmentInventoryChanged = null;
            _handSelection?.Dispose();
            _handSelection = null;
            _handItems.Show(0, null);
            _pawn.ApplyHeldAction(HeldItemAction.None, null, ItemAnimationPhase.None, 0f);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestHandItemRpc(int slot)
        {
            if ((uint)slot >= LocalPlayerDriver.QuickSlotCount) return;
            _requestedSlot = slot;
            ApplyRequestedSlot();
        }

        private void ApplyRequestedSlot() => ApplyRequestedSlotAsync().Forget();

        private async UniTask ApplyRequestedSlotAsync()
        {
            if (EquipmentLocked || _pawn.IsAttacking) return;

            int slot = _requestedSlot;
            int lifetime = _equipmentLifetime;
            _driver.Inventory.TryGetSlot(slot, out int id, out _);

            var definition = await TableManager.PrepareHeldItemAsync(id);

            if (this == null || lifetime != _equipmentLifetime || !IsSpawned || _requestedSlot != slot ||
                EquipmentLocked || _pawn.IsAttacking) return;

            _driver.Inventory.TryGetSlot(slot, out int currentId, out _);

            if (currentId != id) return;
            bool equipped = definition != null;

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
            hand.DrawAtRelease = 0f;
            hand.Swinging = false;
            _throwQueued = false;
            _hand.Value = hand;
            
            if (_worldAim && equipped && definition.ThrowPrefab != null)
                BeginThrowPreparation();
        }

        private void OnHandChanged(HandState previous, HandState current)
        {
            if (!IsServer && previous.Swinging && !current.Swinging)
                _pawn.EndReplicatedAttack();
            if (previous.Item != current.Item) _handItems.Show(0, null);
            PresentEquipment();
        }

        private void PresentEquipment() => PresentEquipmentAsync().Forget();

        private async UniTask PresentEquipmentAsync()
        {
            var hand = _hand.Value;
            int lifetime = _equipmentLifetime;
            var prefab = await TableManager.PrepareHeldItemAsync(hand.Item);
            if (this == null || lifetime != _equipmentLifetime || !IsSpawned || !hand.Equals(_hand.Value)) return;
            _handItems.Show(hand.Item, prefab);
            var phase = _pawn.CanAct ? hand.Phase : ItemAnimationPhase.None;
            UpdateThrowView();
            var item = _pawn.CanAct ? prefab : null;
            _pawn.ApplyHeldAction(_pawn.CanAct ? hand.Action : HeldItemAction.None, item, phase,
                Mathf.Max(0f, (float)(ServerNow - hand.Started)), hand.DrawAtRelease);
            if (!IsServer && hand.Swinging && _pawn.CanAct)
                _pawn.PlayReplicatedAttack(Mathf.Max(0f, (float)(ServerNow - hand.Started)));
            UpdateBowPose();
        }

        private void UpdateBowPose()
        {
            var hand = _hand.Value;
            if (hand.Action != HeldItemAction.Bow) return;
            bool nocked = _pawn.CanAct && (hand.Phase is ItemAnimationPhase.AimEnter or ItemAnimationPhase.AimHold
                or ItemAnimationPhase.AimCancel or ItemAnimationPhase.Redraw ||
                (hand.Phase == ItemAnimationPhase.LowerAfterShot && hand.DrawAtRelease > 0f));
            // 재장전 클립에서는 시위에 닿은 손가락이 실제 당김 거리와 방향을 결정한다.
            float pinchWeight = hand.Phase switch
            {
                ItemAnimationPhase.Redraw => 1f,
                ItemAnimationPhase.LowerAfterShot => 1f - PhaseProgress(hand),
                _ => DrawAmount(hand)
            };
            _handItems.SetBowPose(nocked ? pinchWeight : 0f, nocked);
        }

        private float PhaseProgress(HandState hand)
        {
            float duration = _pawn.GetItemMotionDuration(hand.Phase);
            return duration > 0f ? Mathf.Clamp01((float)(ServerNow - hand.Started) / duration) : 0f;
        }

        private float DrawAmount(HandState hand)
        {
            if (hand.Phase == ItemAnimationPhase.AimHold) return 1f;
            float progress = PhaseProgress(hand);
            return hand.Phase switch
            {
                ItemAnimationPhase.AimCancel => 1f - progress,
                ItemAnimationPhase.LowerAfterShot => hand.DrawAtRelease * (1f - progress),
                _ => progress
            };
        }

        private void UpdateAim(bool aiming)
        {
            if (_worldAim == aiming) return;
            _worldAim = aiming;
            var hand = _hand.Value;
            if ((!aiming && hand.Phase == ItemAnimationPhase.ThrowPrepare) ||
                (aiming && hand.Phase == ItemAnimationPhase.ThrowCancel))
            {
                _throwQueued = false;
                var phase = aiming ? ItemAnimationPhase.ThrowPrepare : ItemAnimationPhase.ThrowCancel;
                float elapsed = (1f - PhaseProgress(hand)) * _pawn.GetItemMotionDuration(phase);
                SetPhase(phase, ServerNow - elapsed);
                return;
            }
            if (aiming && hand.Phase == ItemAnimationPhase.None)
                BeginThrowPreparation();
            if (hand.Action != HeldItemAction.Bow || hand.Phase == ItemAnimationPhase.Fire) return;
            float draw = hand.Phase == ItemAnimationPhase.WeaponHold ? 0f : DrawAmount(hand);
            if (!aiming && hand.Phase == ItemAnimationPhase.Redraw && _pawn.GetItemMotionDuration(ItemAnimationPhase.LowerAfterShot) > 0f)
            {
                SetPhase(ItemAnimationPhase.LowerAfterShot, ServerNow, drawAtRelease: draw);
                return;
            }
            var next = aiming ? ItemAnimationPhase.AimEnter : ItemAnimationPhase.AimCancel;
            if (aiming && hand.Phase == ItemAnimationPhase.LowerAfterShot && _pawn.GetItemMotionDuration(ItemAnimationPhase.Redraw) > 0f)
                next = ItemAnimationPhase.Redraw;
            float offset = (aiming ? draw : 1f - draw) * _pawn.GetItemMotionDuration(next);
            SetPhase(next, ServerNow - offset);
        }

        private void SetPhase(ItemAnimationPhase phase, double start, bool swinging = false, float drawAtRelease = 0f)
        {
            var hand = _hand.Value;
            if (phase != hand.Phase && phase is (ItemAnimationPhase.Throw or ItemAnimationPhase.Fire))
                hand.ActionId = ++_launchSequence;
            hand.Phase = phase;
            hand.Started = start;
            hand.DrawAtRelease = drawAtRelease;
            hand.Swinging = swinging;
            _hand.Value = hand;
        }

        private void ResetEquipmentAction()
        {
            _throwQueued = _throwReleased = false;
            _worldAim = false;
            SetPhase(_hand.Value.Action == HeldItemAction.Bow ? ItemAnimationPhase.WeaponHold : ItemAnimationPhase.None, ServerNow);
            ApplyRequestedSlot();
        }

        private void AdvanceEquipment()
        {
            var hand = _hand.Value;
            if (hand.Phase == ItemAnimationPhase.ThrowPrepare)
            {
                if (_throwQueued && _worldAim && PhaseProgress(hand) >= 1f && _pawn.TryPlayAttack())
                {
                    _throwQueued = _throwReleased = false;
                    SetPhase(ItemAnimationPhase.Throw, ServerNow);
                }
                return;
            }
            if (hand.Phase == ItemAnimationPhase.Throw && !_throwReleased && ServerNow >= hand.Started + _pawn.ThrowRelease)
            {
                if (!TryReleaseThrow(hand))
                {
                    SetPhase(ItemAnimationPhase.None, ServerNow);
                    ApplyRequestedSlot();
                    return;
                }
            }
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
                case ItemAnimationPhase.ThrowCancel:
                    SetPhase(ItemAnimationPhase.None, end);
                    break;
                case ItemAnimationPhase.AimEnter:
                case ItemAnimationPhase.Redraw:
                    SetPhase(ItemAnimationPhase.AimHold, end);
                    break;
                case ItemAnimationPhase.AimCancel:
                case ItemAnimationPhase.LowerAfterShot:
                    SetPhase(ItemAnimationPhase.WeaponHold, end);
                    break;
                case ItemAnimationPhase.Fire:
                    var followUp = _worldAim ? ItemAnimationPhase.Redraw : ItemAnimationPhase.LowerAfterShot;
                    if (_pawn.GetItemMotionDuration(followUp) <= 0f)
                        followUp = _worldAim ? ItemAnimationPhase.AimEnter : ItemAnimationPhase.WeaponHold;
                    SetPhase(followUp, end);
                    break;
                case ItemAnimationPhase.Eat:
                case ItemAnimationPhase.Drink:
                    SetPhase(ItemAnimationPhase.None, end);
                    _driver.Inventory.TryConsumeOne(hand.Slot, hand.Item);
                    ApplyRequestedSlot();
                    if (_worldAim) BeginThrowPreparation();
                    break;
                case ItemAnimationPhase.Throw:
                    SetPhase(ItemAnimationPhase.None, end);
                    ApplyRequestedSlot();
                    if (_worldAim) BeginThrowPreparation();
                    break;
            }
        }

        private void RequestAttack()
        {
            if (!IsSpawned || !IsOwner || !_pawn.CanAct || !_driver.InputEnabled) return;
            var hand = _hand.Value;
            if (_driver.SelectedQuickSlot.CurrentValue != hand.Slot || _driver.SelectedItemId != hand.Item) return;
            if (hand.Action is HeldItemAction.Melee or HeldItemAction.Bow && !_driver.WorldAimHeld) return;
            bool finishingDraw = hand.Phase is ItemAnimationPhase.AimEnter or ItemAnimationPhase.Redraw;
            if (hand.Action == HeldItemAction.Bow && hand.Phase != ItemAnimationPhase.AimHold &&
                (!finishingDraw || DrawAmount(hand) < 1f)) return;
            RequestAttackRpc(++_attackRequest, hand.Revision, hand.Slot, hand.Item, _driver.WorldAimHeld);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestAttackRpc(uint request, uint revision, int slot, int item, bool aiming)
        {
            if (_simulation == null || !_simulation.CanPlayerAct(Slot)) return;
            if (_lastRequester == OwnerClientId && unchecked((int)(request - _lastAttackRequest)) <= 0) return;
            _lastRequester = OwnerClientId;
            _lastAttackRequest = request;
            AdvanceEquipment();
            var hand = _hand.Value;
            if (hand.Revision != revision || hand.Slot != slot || hand.Item != item || hand.Slot != _requestedSlot || hand.Swinging || EquipmentLocked ||
                !_driver.Inventory.TryGetSlot(hand.Slot, out int id, out _) || id != hand.Item) return;

            UpdateAim(aiming);
            if (aiming && TableManager.TryGetHeldItem(item, out var held) && held.ThrowPrefab != null)
            {
                BeginThrowPreparation();
                if (_hand.Value.Phase == ItemAnimationPhase.ThrowPrepare)
                {
                    _throwQueued = true;
                    AdvanceEquipment();
                }
                return;
            }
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
            var origin = _handItems.ArrowOrigin;
            var rotation = Quaternion.LookRotation(direction);
            SpawnProjectile(_arrowPrefab, origin, rotation, direction * 16f, 0f, true);
            ShowProjectileRpc(_hand.Value.ActionId, 0, origin, rotation, direction * 16f, 0f);
        }

        private void BeginThrowPreparation()
        {
            var hand = _hand.Value;
            if (!_pawn.CanAct || hand.Phase != ItemAnimationPhase.None || hand.Swinging ||
                !TableManager.TryGetHeldItem(hand.Item, out var item) || item.ThrowPrefab == null ||
                _pawn.ThrowRelease < 0 || _pawn.GetItemMotionDuration(ItemAnimationPhase.ThrowPrepare) <= 0f) return;
            SetPhase(ItemAnimationPhase.ThrowPrepare, ServerNow);
        }

        private bool TryReleaseThrow(HandState hand)
        {
            if (_pawn.ThrowRelease < 0 || !TableManager.TryGetHeldItem(hand.Item, out var item) || item.ThrowPrefab == null)
                return false;
            Vector3 origin = _handItems.ThrowOrigin;
            Quaternion rotation = _handItems.ThrowRotation;
            Vector3 forward = Quaternion.Euler(0f, _pose.Value.Yaw, 0f) * Vector3.forward;
            Vector3 velocity = forward * item.ThrowSpeed + Vector3.up * item.ThrowLift;
            var projectile = SpawnProjectile(item.ThrowPrefab, origin, rotation, velocity, item.ThrowGravity, false);
            if (!_driver.Inventory.TryConsumeOne(hand.Slot, hand.Item))
            {
                projectile.SetActive(false);
                Destroy(projectile);
                return false;
            }
            _throwReleased = true;
            ShowProjectileRpc(hand.ActionId, hand.Item, origin, rotation, velocity, item.ThrowGravity);
            return true;
        }

        private void UpdateThrowView()
        {
            var hand = _hand.Value;
            _handItems.SetReleased(_pawn.CanAct && hand.Phase == ItemAnimationPhase.Throw && _pawn.ThrowRelease >= 0 &&
                ServerNow >= hand.Started + _pawn.ThrowRelease);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void ShowProjectileRpc(uint sequence, int itemId, Vector3 origin, Quaternion rotation, Vector3 velocity, float gravity)
        {
            if (_lastLaunch != 0 && unchecked((int)(sequence - _lastLaunch)) <= 0) return;
            _lastLaunch = sequence;
            ShowProjectileAsync(itemId, origin, rotation, velocity, gravity).Forget();
        }

        private async UniTask ShowProjectileAsync(int itemId, Vector3 origin, Quaternion rotation, Vector3 velocity, float gravity)
        {
            var prefab = _arrowPrefab;
            if (itemId != 0)
            {
                int lifetime = _equipmentLifetime;
                var item = await TableManager.PrepareHeldItemAsync(itemId);
                if (this == null || lifetime != _equipmentLifetime || !IsSpawned || item == null || item.ThrowPrefab == null) return;
                prefab = item.ThrowPrefab;
            }
            SpawnProjectile(prefab, origin, rotation, velocity, gravity, false);
        }

        private GameObject SpawnProjectile(GameObject prefab, Vector3 origin, Quaternion rotation, Vector3 velocity, float gravity, bool arrow)
        {
            var projectile = Instantiate(prefab, origin, rotation);
            Action<RaycastHit> impact = null;
            if (IsServer && arrow) impact = OnArrowImpact;
            else if (IsServer && projectile.TryGetComponent<IProjectileImpact>(out var effect))
                impact = effect.OnProjectileImpact;
            projectile.AddComponent<PlayerProjectileFlight>().Launch(transform, velocity, gravity, impact);
            return projectile;
        }

        private void OnArrowImpact(RaycastHit hit)
        {
            if (!IsSpawned || _simulation == null) return;
            var receiver = hit.collider.GetComponentInParent<IHitReceiver>();
            if (receiver != null && receiver.TryHit(this, out var target))
                _simulation.ResolveHit(new HitTarget(HitTargetKind.Player, Slot.Value), target);
        }
    }
}
