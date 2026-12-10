using UnityEngine;

namespace Leidian.Battle
{
    public enum AircraftRole { Player, Wingman, Enemy }

    // Only the artwork banks and changes apparent size. The simulation root
    // continues to own input, energy, hit radius and world-space collisions.
    public sealed class ChaseAircraftView : MonoBehaviour
    {
        public AircraftRole role;
        public Transform artwork;
        public SpriteRenderer hull;
        public BattleCameraRig rig;
        public BattleController battle;
        private float _widthFraction;
        private float _bank;
        private float _enemyWidth = .08f;
        private float _lastX;
        private bool _placed;

        public void SetEnemyTier(EnemyTier tier)
        {
            _enemyWidth = tier == EnemyTier.Boss ? .46f : tier == EnemyTier.EliteCaptain ? .21f :
                tier == EnemyTier.Elite ? .16f : .105f;
            hull.color = tier == EnemyTier.EliteCaptain ? new Color(1f,.76f,.63f) : Color.white;
        }

        private void OnEnable() { _lastX = transform.position.x; _placed = false; }

        private void LateUpdate()
        {
            if (!rig || !artwork) return;
            Vector3 logic = transform.position;
            bool ready = battle.CurrentState == BattleState.Ready;
            Vector3 position = rig.Project(logic);
            float depth = rig.DepthScale(logic.y);
            float span = Mathf.Min(rig.ViewWidth, rig.ViewHeight * 1.9f);
            float fraction;
            if (role == AircraftRole.Player)
            {
                if (ready)
                    position = new Vector3(0, -rig.ViewHeight * .10f + .05f * Mathf.Sin(Time.time * .72f), -3f);
                fraction = ready ? .89f : .51f * depth;
            }
            else if (role == AircraftRole.Wingman)
                fraction = .077f * depth;
            else
                fraction = _enemyWidth * depth;

            float dt = Mathf.Min(Time.deltaTime,.08f);
            float lerp = 1f - Mathf.Exp(-6f * dt);
            float vx = _placed && dt > .0001f ? (logic.x - _lastX) / dt : 0f;
            float targetBank = Mathf.Clamp(-vx * 1.7f,-21f,21f);
            if (ready && role == AircraftRole.Player) targetBank = Mathf.Sin(Time.time * .43f) * 1.35f;
            _bank = Mathf.Lerp(_bank, targetBank, lerp);
            _widthFraction = _placed ? Mathf.Lerp(_widthFraction,fraction,lerp) : fraction;
            artwork.SetPositionAndRotation(position,Quaternion.Euler(0f,_bank * .75f,_bank));
            artwork.localScale = new Vector3(span * _widthFraction,span * _widthFraction,1f);
            _lastX = logic.x;
            _placed = true;
        }
    }
}
