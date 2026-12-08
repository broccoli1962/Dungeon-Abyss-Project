using DdaIT.Object.Session;
using DdaIT.Object.Common;
using DdaIT.Util.Input;
using R3;
using UnityEngine;
using UnityEngine.Serialization;

namespace DdaIT.Object.Character.Player
{
    public sealed class LocalPlayerDriver : MonoBehaviour
    {
        [SerializeField] private LocalPlayerInput _input;
        [SerializeField] private PlayerPawn _pawn;
        [FormerlySerializedAs("_pickupRadius")]
        [SerializeField, Min(0f)] private float _interactionRadius = 1.5f;

        private System.IDisposable _quickSlotSubscription;
        private PlayerNetwork _network;
        private bool _hasInputAuthority;
        internal bool WorldAimHeld => _input.WorldAimHeld;
        internal void BindInventoryNetwork(PlayerNetwork network) => _network = network;

        internal void ClickInventorySlot(int index, bool rightClick) =>
            _network?.RequestInventoryClickRpc(index, rightClick);

        internal void PickUp(ItemBox box)
        {
            if (_network != null && box.IsSpawned)
                _network.RequestPickUpRpc(box.NetworkObject);
        }

        internal bool CanReach(ItemBox box, Vector3 position) =>
            box.TryGetComponent<Collider>(out var collider) &&
            (collider.ClosestPoint(position) - position).sqrMagnitude <= _interactionRadius * _interactionRadius;

        private bool _gameplayInputEnabled = true;
        private readonly Subject<Unit> _inventoryRequested = new();
        private readonly ReactiveProperty<int> _selectedQuickSlot = new();
        public ReadOnlyReactiveProperty<int> SelectedQuickSlot => _selectedQuickSlot;

        public const int QuickSlotCount = 5;
        public bool InputEnabled => _input.IsListening;
        public Observable<bool> InputEnabledChanged => _input.ListeningChanged;
        public Observable<Unit> AttackRequested => _input.AttackRequested;
        public Observable<Unit> InventoryRequested => _inventoryRequested;
        public LocalPlayerInventory Inventory { get; } = new();
        public int SelectedItemId => Inventory.TryGetSlot(_selectedQuickSlot.Value, out int itemId, out _) ? itemId : 0;

        public void SelectQuickSlot(int index)
        {
            if (!InputEnabled || !_pawn.CanAct)
                return;

            if (index < 0 || index >= QuickSlotCount)
                return;

            _selectedQuickSlot.Value = index;
        }

        /// <summary>플레이어 앞에 커서 스택이 담긴 상자를 떨어뜨린다.</summary>
        public void DropHeldStack()
        {
            if (InputEnabled && _pawn.CanAct)
                _network?.RequestDropRpc();
        }

        /// <summary>소유자의 입력을 한 번 소비하고 서버에 전송할 명령을 구성한다.</summary>
        public CharacterCommand Tick(float deltaTime)
        {
            LocalInputSnapShot input = default;
            if (InputEnabled && _pawn.CanAct)
            {
                input = _input.Consume();
                if (input.InventoryPressed)
                {
                    _inventoryRequested.OnNext(Unit.Default);
                    input.Aim = false;
                }
                _pawn.ApplyIntent(input, deltaTime);
            }
            else
            {
                _pawn.StopMovement(deltaTime);
            }

            var pose = _pawn.ReadPose();
            if (input.InteractPressed)
                FindNearestInteractable(pose.Position)?.Interact(this);

            return new CharacterCommand
            {
                Position = pose.Position,
                Yaw = pose.Yaw,
                MoveDirection = pose.MoveDirection,
                SpeedRatio = pose.SpeedRatio,
                Aim = pose.IsAiming,
            };
        }

        private IInteractable FindNearestInteractable(Vector3 origin)
        {
            var hits = Physics.OverlapSphere(origin, _interactionRadius, Physics.AllLayers,
                QueryTriggerInteraction.Collide);
            IInteractable nearest = null;
            float nearestDistanceSq = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                var target = hit.GetComponentInParent<IInteractable>();
                if (target == null || !target.CanInteract(this))
                    continue;

                float distanceSq = (hit.ClosestPoint(origin) - origin).sqrMagnitude;
                if (distanceSq < nearestDistanceSq)
                {
                    nearest = target;
                    nearestDistanceSq = distanceSq;
                }
            }

            return nearest;
        }

        /// <summary>네트워크 소유자에게만 로컬 입력을 허용한다.</summary>
        public void SetInputAuthority(bool hasAuthority)
        {
            _hasInputAuthority = hasAuthority;
            enabled = hasAuthority;
            RefreshInputState();
        }

        /// <summary>컷씬 등에서 게임플레이 입력을 차단하거나 재개한다.</summary>
        public void SetGameplayInputEnabled(bool enabled)
        {
            _gameplayInputEnabled = enabled;
            RefreshInputState();
        }

        /// <summary>현재 권한과 생명 상태를 입력 리스너에 반영한다.</summary>
        public void RefreshInputState()
        {
            _input.SetListening(isActiveAndEnabled && _hasInputAuthority && _gameplayInputEnabled && _pawn.CanAct);
        }

        /// <summary>씬의 UI 포인터 차단 서비스를 입력에 연결한다.</summary>
        public void BindUiPointerService(UiPointerBlockerService service) => _input.BindUiPointerService(service);

        private void OnEnable()
        {
            _quickSlotSubscription = _input.QuickSlotRequested.Subscribe(SelectQuickSlot);
            _input.TestItemRequested += AddTestItems;
            RefreshInputState();
        }

        private void AddTestItems()
        {
            if (_pawn.CanAct)
                _network?.RequestTestItemsRpc();
        }

        private void OnDisable()
        {
            _quickSlotSubscription?.Dispose();
            _quickSlotSubscription = null;
            if (_input != null)
            {
                _input.TestItemRequested -= AddTestItems;
                _input.SetListening(false);
            }
        }

        private void OnDestroy()
        {
            Inventory.Dispose();
            _selectedQuickSlot.Dispose();
            _inventoryRequested.Dispose();
        }
    }
}
