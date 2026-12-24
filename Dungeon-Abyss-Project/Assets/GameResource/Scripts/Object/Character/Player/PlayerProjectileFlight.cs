using System;
using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    /// <summary>투척 프리팹에 부착한 효과가 서버에서 최초 착탄을 처리한다.</summary>
    public interface IProjectileImpact
    {
        void OnProjectileImpact(RaycastHit hit);
    }

    public sealed class PlayerProjectileFlight : MonoBehaviour
    {
        private const float MAX_RANGE = 24f;
        private Vector3 _velocity;
        private float _gravity;
        private float _travelled;
        private Transform _owner;
        private Action<RaycastHit> _onImpact;

        internal void Launch(Transform owner, Vector3 velocity, float gravity, Action<RaycastHit> onImpact)
        {
            _owner = owner;
            _velocity = velocity;
            _gravity = gravity;
            _onImpact = onImpact;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 acceleration = Vector3.down * _gravity;
            Vector3 delta = _velocity * dt + acceleration * (0.5f * dt * dt);
            _velocity += acceleration * dt;
            Vector3 direction = delta.normalized;
            float step = Mathf.Min(delta.magnitude, MAX_RANGE - _travelled);
            var hits = Physics.RaycastAll(transform.position, direction, step, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            RaycastHit nearest = default;
            float distance = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if ((_owner != null && hit.transform.IsChildOf(_owner)) || hit.distance >= distance) continue;
                nearest = hit;
                distance = hit.distance;
            }
            if (nearest.collider != null)
            {
                transform.position = nearest.point;
                enabled = false;
                _onImpact?.Invoke(nearest);
                Destroy(gameObject);
                return;
            }
            transform.position += direction * step;
            _travelled += step;
            if (_travelled >= MAX_RANGE) Destroy(gameObject);
        }
    }
}
