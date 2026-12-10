using System;
using System.Collections.Generic;
using Leidian.Numeric;
using UnityEngine;

namespace Leidian.Battle
{
    public enum EnemyTier
    {
        Minion = 0,       // 杂兵: 自杀式冲撞 (F3.1)
        Elite = 1,        // 精英: 冲撞 + 武器攻击 (F3.2)
        EliteCaptain = 2, // 精英队长: 召唤 + 闪避 + 大量弹幕 (F3.3)
        Boss = 3          // Boss: 多阶段状态机 + 特殊机制 (F3.4)
    }

    public sealed class EnemyUnit : MonoBehaviour
    {
        public int EntityId { get; private set; }
        public EnemyTier Tier { get; private set; }
        public float MaxHp { get; private set; }
        public float CurrentHp { get; private set; }
        public float Armor { get; private set; }
        public float MoveSpeed { get; private set; }
        public float HitRadius { get; private set; }
        public StatusContainer Statuses { get; private set; }

        // Boss phase tracking
        public int BossPhase { get; private set; }
        public float HpRatio { get { return MaxHp > 0f ? CurrentHp / MaxHp : 0f; } }

        public event Action<EnemyUnit> OnKilled;
        public event Action<EnemyUnit, int> OnBossPhaseChanged;

        private float _attackTimer;
        private float _spiralAngle;
        private float _dodgeCooldown;
        private float _summonCooldown;

        public void Init(int id, EnemyTier tier, float maxHp, float armor, float moveSpeed, float radius)
        {
            EntityId = id;
            Tier = tier;
            MaxHp = maxHp;
            CurrentHp = maxHp;
            Armor = armor;
            MoveSpeed = moveSpeed;
            HitRadius = radius;
            Statuses = new StatusContainer();
            BossPhase = 1;
            _attackTimer = 1.0f;
            _dodgeCooldown = 0f;
            _summonCooldown = 4.0f;
        }

        public void Tick(float dt, Vector3 fighterPos, BulletManager bullets, Action<Vector3> requestSummon)
        {
            if (CurrentHp <= 0f) return;

            float dot = Statuses.Tick(dt);
            if (dot > 0f) ApplyDamage(dot);
            if (CurrentHp <= 0f) return;

            // Skip movement/attack while stunned or frozen
            if (Statuses.HasStatus(StatusType.Stun) || Statuses.HasStatus(StatusType.Freeze)) return;

            Vector3 pos = transform.position;
            Vector3 toPlayer = fighterPos - pos;
            Vector2 dir = toPlayer.sqrMagnitude > 0.001f ? ((Vector2)toPlayer).normalized : Vector2.down;

            switch (Tier)
            {
                case EnemyTier.Minion:
                    // Suicide homing ram
                    pos += new Vector3(dir.x, dir.y, 0f) * MoveSpeed * dt;
                    break;

                case EnemyTier.Elite:
                    // Homing ram + aimed bursts
                    pos += new Vector3(dir.x, dir.y, 0f) * MoveSpeed * dt;
                    _attackTimer -= dt;
                    if (_attackTimer <= 0f && bullets != null)
                    {
                        _attackTimer = 1.6f;
                        bullets.SpawnFan(BulletFaction.Enemy, pos, dir, 3, 24f, 8.5f, 0.22f, 1.0f, ElementType.Physical);
                    }
                    break;

                case EnemyTier.EliteCaptain:
                    // Hover near upper third, sidestep dodge, summon, and barrage
                    float targetY = 3.5f;
                    pos.y = Mathf.MoveTowards(pos.y, targetY, MoveSpeed * dt);
                    _dodgeCooldown -= dt;
                    if (_dodgeCooldown <= 0f)
                    {
                        _dodgeCooldown = 2.2f;
                        pos.x += (fighterPos.x > pos.x ? -1.4f : 1.4f);
                        pos.x = Mathf.Clamp(pos.x, -4.2f, 4.2f);
                    }
                    _attackTimer -= dt;
                    if (_attackTimer <= 0f && bullets != null)
                    {
                        _attackTimer = 1.1f;
                        bullets.SpawnRing(BulletFaction.Enemy, pos, 10, _spiralAngle, 6.5f, 0.22f, 1.0f, ElementType.Lightning);
                        _spiralAngle += 18f;
                    }
                    _summonCooldown -= dt;
                    if (_summonCooldown <= 0f && requestSummon != null)
                    {
                        _summonCooldown = 6.5f;
                        requestSummon(pos + Vector3.left * 1.2f);
                        requestSummon(pos + Vector3.right * 1.2f);
                    }
                    break;

                case EnemyTier.Boss:
                    TickBoss(dt, ref pos, dir, bullets);
                    break;
            }

            transform.position = pos;
        }

        private void TickBoss(float dt, ref Vector3 pos, Vector2 toPlayer, BulletManager bullets)
        {
            // Enter arena to top third, then patrol horizontally
            pos.y = Mathf.MoveTowards(pos.y, 4.2f, 3.0f * dt);
            pos.x = Mathf.Sin(Time.time * (0.9f + 0.4f * BossPhase)) * 3.2f;

            // Phase transitions at 66% and 33% HP (F3.4)
            int desiredPhase = HpRatio <= 0.33f ? 3 : (HpRatio <= 0.66f ? 2 : 1);
            if (desiredPhase != BossPhase)
            {
                BossPhase = desiredPhase;
                if (OnBossPhaseChanged != null) OnBossPhaseChanged(this, BossPhase);
            }

            _attackTimer -= dt;
            if (_attackTimer <= 0f && bullets != null)
            {
                if (BossPhase == 1)
                {
                    _attackTimer = 1.2f;
                    bullets.SpawnFan(BulletFaction.Enemy, pos, toPlayer, 5, 45f, 8.0f, 0.25f, 1.2f, ElementType.Fire);
                }
                else if (BossPhase == 2)
                {
                    _attackTimer = 0.85f;
                    bullets.SpawnRing(BulletFaction.Enemy, pos, 14, _spiralAngle, 7.0f, 0.24f, 1.3f, ElementType.Lightning);
                    _spiralAngle += 15f;
                }
                else
                {
                    _attackTimer = 0.55f;
                    bullets.SpawnRing(BulletFaction.Enemy, pos, 16, _spiralAngle, 7.8f, 0.24f, 1.5f, ElementType.Ray);
                    bullets.SpawnFan(BulletFaction.Enemy, pos, toPlayer, 3, 20f, 11.0f, 0.26f, 1.5f, ElementType.Fire);
                    _spiralAngle += 22f;
                }
            }
        }

        public void ApplyDamage(float finalDamage)
        {
            if (CurrentHp <= 0f) return;
            CurrentHp -= Mathf.Max(0f, finalDamage);
            if (CurrentHp <= 0f)
            {
                CurrentHp = 0f;
                if (OnKilled != null) OnKilled(this);
            }
        }
    }
}
