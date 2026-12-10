using UnityEngine;

namespace Leidian.Battle
{
    public sealed class CloudFortressView : MonoBehaviour
    {
        public BattleCameraRig rig;
        public FighterController fighter;
        public BattleController battle;
        public SpriteRenderer sky;
        public SpriteRenderer[] cloudBanks;
        public ParticleSystem sparks;
        private float _flightTime;
        private Vector2 _drift;

        private void OnEnable() { battle.OnEnemyDestroyed += Burst; }
        private void OnDisable() { battle.OnEnemyDestroyed -= Burst; }

        private void LateUpdate()
        {
            float dt = battle.IsPaused ? 0f : Mathf.Min(Time.deltaTime,.08f);
            _flightTime += dt;
            Vector2 desired = (Vector2)fighter.transform.position * .025f;
            _drift = Vector2.Lerp(_drift,desired,1f - Mathf.Exp(-2f * dt));
            float h = rig.ViewHeight, w = rig.ViewWidth;
            Vector2 native = sky.sprite.bounds.size;
            float fit = 1.055f * Mathf.Max(w / native.x,h / native.y);
            sky.transform.localScale = Vector3.one * fit;
            sky.transform.position = new Vector3(-_drift.x + Mathf.Sin(_flightTime * .13f) * w * .004f,
                -_drift.y + Mathf.Sin(_flightTime * .19f) * h * .004f,9f);

            for (int i = 0; i < cloudBanks.Length; i++)
            {
                SpriteRenderer cloud = cloudBanks[i];
                float side = i == 0 ? -1f : 1f;
                float phase = Mathf.Repeat(_flightTime * (.035f + i * .006f) + .35f + i * .42f,1f);
                float cloudWidth = Mathf.Max(w * .68f, h * .73f) * Mathf.Lerp(.8f,1.3f,phase);
                float scale = cloudWidth / cloud.sprite.bounds.size.x;
                cloud.transform.localScale = new Vector3(-scale * side,scale,1f);
                cloud.transform.position = new Vector3(side * w * Mathf.Lerp(.38f,.59f,phase) - _drift.x * 3f,
                    -h * Mathf.Lerp(.40f,.56f,phase) - _drift.y,4f);
                var tint = cloud.color;
                tint.a = .72f * Mathf.SmoothStep(0,1,phase * 6f) * Mathf.SmoothStep(0,1,(1f - phase) * 6f);
                cloud.color = tint;
            }
        }

        private void Burst(EnemyUnit enemy)
        {
            Vector3 centre = rig.Project(enemy.transform.position);
            float size = rig.ViewHeight * rig.DepthScale(enemy.transform.position.y);
            int count = enemy.Tier == EnemyTier.Boss ? 52 : 16;
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.39996f;
                float spread = .5f + (i % 7) * .16f;
                var p = new ParticleSystem.EmitParams {
                    position = centre, velocity = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0) * size * .12f * spread,
                    startSize = size * (i < 2 ? .10f : .014f), startLifetime = .18f + .045f * (i % 8),
                    startColor = i < 3 ? new Color(1f,.95f,.73f) : new Color(1f,.42f,.09f)
                };
                sparks.Emit(p,1);
            }
        }
    }
}
