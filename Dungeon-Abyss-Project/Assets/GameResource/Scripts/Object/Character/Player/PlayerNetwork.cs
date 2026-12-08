using System;
using System.Collections.Generic;
using DdaIT.Object.Character.Player;
using DdaIT.Object.Session;
using R3;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Serialization;

namespace DdaIT.Object.Character
{
    public class PlayerNetwork : NetworkBehaviour
    {
        [FormerlySerializedAs("_actor")]
        [SerializeField] private PlayerPawn _pawn;
        [SerializeField] private LocalPlayerDriver _driver;
        [SerializeField] private PlayerHandItems _handItems;
        [SerializeField] private GameObject _arrowPrefab;

        private struct HandState : INetworkSerializable, IEquatable<HandState>
        {
            public int Item;
            public MotionPhase Phase;
            public double Started;

            public bool Equals(HandState other) => Item == other.Item && Phase == other.Phase && Started == other.Started;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Item);
                serializer.SerializeValue(ref Phase);
                serializer.SerializeValue(ref Started);
            }
        }

        private readonly NetworkVariable<HandState> _hand = new();
        private ItemMotionPlayback _motion;
        private int _useSlot = -1;
        private int _requestedItem;
        private double Now => NetworkManager.ServerTime.Time;
        private IDisposable _handSelection;
        private readonly NetworkVariable<byte> _slot = new();
        private readonly NetworkVariable<PlayerPose> _pose = new();
        private readonly NetworkVariable<PlayerVital> _vitals = new(
            readPerm: NetworkVariableReadPermission.Owner
        );
        private readonly NetworkVariable<LifeState> _lifeState = new(
            LifeState.Absent, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
        );

        private readonly Subject<PlayerVital> _vitalChanged = new();
        private IDisposable _damageSub;
        private IDisposable _attackSub;
        private RunSimulation _simulation;
        private CharacterCommand _pending;
        private bool _hasCommand;
        private byte _assignedSlot;

        public PlayerPawn Pawn => _pawn;
        public LocalPlayerDriver LocalDriver => _driver;
        public PlayerVital Vitals => _vitals.Value;
        public Observable<PlayerVital> VitalChanged => _vitalChanged;
        public SlotId Slot => new SlotId(_slot.Value);

        /// <summary>초기 복제 상태와 소유자의 입력 권한을 적용한다.</summary>
        public override void OnNetworkSpawn()
        {
            _hasCommand = false;
            if (IsServer)
            {
                _slot.Value = _assignedSlot;
                _pose.Value = new PlayerPose { Position = transform.position, Yaw = transform.eulerAngles.y };
                _lifeState.Value = LifeState.Absent;
            }

            _slot.OnValueChanged += OnSlotChanged;
            _vitals.OnValueChanged += OnVitalsChanged;
            _lifeState.OnValueChanged += OnLifeStateChanged;
            if (IsServer)
            {
                _motion = new ItemMotionPlayback(_handItems.DrawSeconds, _handItems.ReleaseSeconds);
                _motion.Equip(HandItemKind.Empty, Now);
                _useSlot = -1;
                _requestedItem = 0;
                PublishHand(0);
            }
            _hand.OnValueChanged += OnHandChanged;
            _handItems.Show(_hand.Value.Item);
            ApplyHand();
            _pawn.SetSlot(Slot);
            _pawn.ApplyLifeState(_lifeState.Value);
            _attackSub = _driver.AttackRequested.Subscribe(_ => RequestAttack());
            RefreshInputAuthority();
        }

        /// <summary>입력, 타격 수집과 세션 구독을 해제한다.</summary>
        public override void OnNetworkDespawn()
        {
            _slot.OnValueChanged -= OnSlotChanged;
            _vitals.OnValueChanged -= OnVitalsChanged;
            _lifeState.OnValueChanged -= OnLifeStateChanged;
            _hand.OnValueChanged -= OnHandChanged;
            _handSelection?.Dispose();
            _handSelection = null;
            _handItems.Show(0);
            _hasCommand = false;
            _attackSub?.Dispose();
            _attackSub = null;
            _driver.SetInputAuthority(false);
            UnbindServer();
            _pawn.ApplyLifeState(LifeState.Absent);
        }

        /// <summary>소유권 획득을 입력 권한에 반영한다.</summary>
        public override void OnGainedOwnership() => RefreshInputAuthority();

        /// <summary>소유권 상실을 입력 권한에 반영한다.</summary>
        public override void OnLostOwnership() => RefreshInputAuthority();

        private void RefreshInputAuthority()
        {
            bool ownsInput = IsSpawned && IsOwner;
            _driver.SetInputAuthority(ownsInput);
            if (!ownsInput)
            {
                _handSelection?.Dispose();
                _handSelection = null;
                return;
            }

            _handSelection ??= _driver.SelectedQuickSlot
                .Select(_ => Unit.Default)
                .Merge(_driver.Inventory.Changed)
                .Select(_ => _driver.SelectedItemId)
                .DistinctUntilChanged()
                .Subscribe(id => RequestHandItemRpc(id));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestHandItemRpc(int itemId)
        {
            _requestedItem = _handItems.ResolveItemId(itemId);
            ApplyRequestedItem();
        }

        private void ApplyRequestedItem()
        {
            if (_motion.Phase == MotionPhase.Acting || _pawn.IsAttacking) return;
            int next = _requestedItem;
            if (next == _hand.Value.Item) return;
            _useSlot = -1;
            _motion.Equip(_handItems.Kind(next), Now);
            PublishHand(next);
        }

        private void PublishHand(int id)
        {
            _hand.Value = new HandState { Item = id, Phase = _motion.Phase, Started = _motion.Started };
        }

        private void OnHandChanged(HandState previous, HandState next) => ApplyHand();

        private void ApplyHand()
        {
            var hand = _hand.Value;
            _handItems.SetMotion(hand.Item, hand.Phase, hand.Started, Now, _lifeState.Value == LifeState.Alive);
        }

        private void AdvanceHand()
        {
            _motion.Tick(Now);
            if (_useSlot >= 0 && _motion.Phase != MotionPhase.Acting)
            {
                int slot = _useSlot;
                _useSlot = -1;
                ConsumeItemRpc(slot, _hand.Value.Item);
            }
            PublishHand(_hand.Value.Item);
            ApplyRequestedItem();
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ConsumeItemRpc(int index, int id) => _driver.Inventory.TryConsumeOne(index, id);

        private void FixedUpdate()
        {
            if (!IsSpawned)
                return;

            _handItems.ServerTime = Now;
            if (IsServer && _pawn.CanAct) AdvanceHand();

            if (IsOwner && _pawn.CanAct)
                SubmitCommandRpc(_driver.Tick(Time.fixedDeltaTime));
            else
                _pawn.ApplyPose(_pose.Value, Time.fixedDeltaTime);
        }

        /// <summary>서버에서 아직 처리하지 않은 소유자 명령을 꺼낸다.</summary>
        public bool TryConsumeCommand(out CharacterCommand command)
        {
            command = _pending;
            bool hasCommand = _hasCommand;
            _hasCommand = false;
            return hasCommand;
        }

        /// <summary>스폰 시 사용할 슬롯을 지정한다.</summary>
        public void PrepareSlot(byte slot) => _assignedSlot = slot;

        private void OnSlotChanged(byte oldValue, byte newValue) => _pawn.SetSlot(new SlotId(newValue));

        private void OnVitalsChanged(PlayerVital oldValue, PlayerVital newValue) => _vitalChanged.OnNext(newValue);

        private void OnLifeStateChanged(LifeState oldValue, LifeState newValue)
        {
            if (newValue != LifeState.Alive)
                _hasCommand = false;

            if (IsServer && newValue != LifeState.Alive && _motion != null)
            {
                _useSlot = -1;
                _motion.Equip(_handItems.Kind(_hand.Value.Item), Now);
                PublishHand(_hand.Value.Item);
            }
            ApplyHand();
            _pawn.ApplyLifeState(newValue);
            _driver.RefreshInputState();
        }

        /// <summary>서버의 피격 이벤트와 무기 타격 수집을 연결한다.</summary>
        public void BindServer(RunEvents events, RunSimulation simulation)
        {
            if (!IsSpawned || !IsServer)
                return;

            UnbindServer();
            _simulation = simulation;
            _damageSub = events.DamageApplied.Subscribe(OnDamage);
            _pawn.SetHitAuthority(true);
        }

        /// <summary>서버 구독을 해제하고 미처리 타격을 버린다.</summary>
        public void UnbindServer()
        {
            _damageSub?.Dispose();
            _damageSub = null;
            _simulation = null;
            _pawn.SetHitAuthority(false);
        }

        /// <summary>호스트 틱에서 처리할 타격을 수집한다.</summary>
        public void DrainHits(List<HitTarget> hits)
        {
            if (IsSpawned && IsServer)
                _pawn.DrainHits(hits);
        }

        /// <summary>서버 슬롯의 생명 상태, 자세와 자원을 복제한다.</summary>
        public void ServerPublish(in PlayerSlotState state)
        {
            if (!IsServer || !IsSpawned)
                return;

            _lifeState.Value = state.LifeState;
            _pose.Value = new PlayerPose
            {
                Position = state.Position,
                Yaw = state.Yaw,
                MoveDirection = state.AnimationParams.MoveDirection,
                SpeedRatio = state.AnimationParams.SpeedRatio,
                IsAiming = state.Aiming,
            };
            _vitals.Value = new PlayerVital
            {
                Health = state.Combat.Hp,
                MaxHealth = state.Combat.MaxHp,
                Stamina = state.Stamina,
                MaxStamina = state.MaxStamina,
                Hunger = state.Hunger,
                MaxHunger = state.MaxHunger,
            };
        }

        private void RequestAttack()
        {
            if (!IsSpawned || !IsOwner || !_pawn.CanAct || !_driver.InputEnabled) return;
            int id = _driver.SelectedItemId;
            if (_handItems.UseSeconds(id) > 0 || _driver.WorldAimHeld)
                RequestAttackRpc(id, _driver.SelectedQuickSlot.CurrentValue);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestAttackRpc(int id, int index)
        {
            if (_simulation == null || !_simulation.CanPlayerAct(Slot) || id != _hand.Value.Item ||
                index < 0 || index >= LocalPlayerDriver.QuickSlotCount) return;
            if (id == 1003)
            {
                if (_pawn.TryPlayAttack()) AttackApproveRpc();
                return;
            }

            AdvanceHand();
            if (id != _hand.Value.Item || !_motion.Attack(Now, _handItems.UseSeconds(id))) return;
            if (id == PlayerHandItems.BowId)
            {
                Vector3 direction = Quaternion.Euler(0, _pose.Value.Yaw, 0) * Vector3.forward;
                LaunchArrowRpc(_handItems.ArrowOrigin, direction);
            }
            else _useSlot = index;
            PublishHand(id);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void LaunchArrowRpc(Vector3 origin, Vector3 direction)
        {
            var arrow = Instantiate(_arrowPrefab, origin, Quaternion.LookRotation(direction));
            arrow.AddComponent<PlayerArrowFlight>().Launch(transform, IsServer ? OnArrowImpact : null);
        }

        private void OnArrowImpact(Collider other)
        {
            if (!IsSpawned || _simulation == null) return;
            var receiver = other.GetComponentInParent<IHitReceiver>();
            if (receiver != null && receiver.TryHit(this, out var target))
                _simulation.ResolveHit(new HitTarget(HitTargetKind.Player, Slot.Value), target);
        }

        private void OnDamage(DamageApplied damage)
        {
            if (!IsServer || !IsSpawned || damage.TargetKind != (int)HitTargetKind.Player || damage.TargetId != _slot.Value)
                return;

            _lifeState.Value = damage.LifeStateAfter;
            if (damage.Amount > 0f && damage.LifeStateAfter == LifeState.Alive)
                PlayHitRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SubmitCommandRpc(CharacterCommand command)
        {
            if (_lifeState.Value != LifeState.Alive)
                return;

            AdvanceHand();
            _motion.Aim(command.Aim, Now);
            PublishHand(_hand.Value.Item);
            command.SlotId = Slot;
            _pending = command;
            _hasCommand = true;
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void AttackApproveRpc() => _pawn.PlayReplicatedAttack();

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void PlayHitRpc() => _pawn.PlayHit();
    }
}
