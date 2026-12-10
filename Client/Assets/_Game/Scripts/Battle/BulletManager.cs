using System;
using System.Collections.Generic;
using Leidian.Core;
using Leidian.Numeric;
using UnityEngine;

namespace Leidian.Battle
{
    public enum BulletFaction
    {
        Player = 0,
        Enemy = 1
    }

    public sealed class BulletData
    {
        public int Id;
        public BulletFaction Faction;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Radius;
        public float DamageCoef;
        public ElementType Element;
        public bool Pierce;
        public float DecayPerPierce; // e.g. 0.5 for Pulse Coordinator (F5.7)
        public float CurrentMult;
        public float Lifetime;
        public bool Active;
        public Transform Visual;
    }

    /// <summary>
    /// High-density pooled bullet manager using SpatialGrid2D (zero Unity Physics2D, F1.9).
    /// Supports fan, ring, spiral, aimed, and piercing decay shots.
    /// </summary>
    public sealed class BulletManager : MonoBehaviour
    {
        [SerializeField] private GameObject playerBulletPrefab;
        [SerializeField] private GameObject enemyBulletPrefab;
        [SerializeField] private BattleCameraRig chaseCamera;
        [SerializeField] private int prewarmCount = 256;

        private ObjectPool<BulletData> _playerPool;
        private ObjectPool<BulletData> _enemyPool;
        private readonly List<BulletData> _active = new List<BulletData>(1024);
        private readonly SpatialGrid2D _playerBulletGrid = new SpatialGrid2D(-8f, -16f, 16f, 32f, 1.0f);
        private readonly SpatialGrid2D _enemyBulletGrid = new SpatialGrid2D(-8f, -16f, 16f, 32f, 1.0f);
        private readonly List<int> _queryBuffer = new List<int>(32);
        private int _nextId = 1;

        public int ActiveBulletCount { get { return _active.Count; } }

        private void Awake()
        {
            _playerPool = CreatePool(prewarmCount / 2);
            _enemyPool = CreatePool(prewarmCount - prewarmCount / 2);
        }

        private static ObjectPool<BulletData> CreatePool(int prewarm)
        {
            var pool = new ObjectPool<BulletData>(
                () => new BulletData(),
                b => { b.Active = true; b.CurrentMult = 1.0f; },
                b =>
                {
                    b.Active = false;
                    if (b.Visual != null) b.Visual.gameObject.SetActive(false);
                },
                prewarm,
                2048);
            pool.Prewarm(prewarm);
            return pool;
        }

        private ObjectPool<BulletData> PoolFor(BulletFaction faction)
        {
            return faction == BulletFaction.Player ? _playerPool : _enemyPool;
        }

        public BulletData Spawn(
            BulletFaction faction,
            Vector2 pos,
            Vector2 velocity,
            float radius,
            float damageCoef,
            ElementType element = ElementType.Physical,
            bool pierce = false,
            float decayPerPierce = 0f,
            float lifetime = 5f)
        {
            BulletData b = PoolFor(faction).Get();
            b.Id = _nextId++;
            b.Faction = faction;
            b.X = pos.x;
            b.Y = pos.y;
            b.Vx = velocity.x;
            b.Vy = velocity.y;
            b.Radius = radius;
            b.DamageCoef = damageCoef;
            b.Element = element;
            b.Pierce = pierce;
            b.DecayPerPierce = decayPerPierce;
            b.CurrentMult = 1.0f;
            b.Lifetime = lifetime;

            EnsureVisual(b);
            if (b.Visual != null)
            {
                PlaceVisual(b);
                b.Visual.gameObject.SetActive(true);
            }
            _active.Add(b);
            return b;
        }

        public void SpawnFan(BulletFaction faction, Vector2 origin, Vector2 dir, int count, float totalSpreadDeg, float speed, float radius, float dmgCoef, ElementType elem)
        {
            if (count <= 1)
            {
                Spawn(faction, origin, dir.normalized * speed, radius, dmgCoef, elem);
                return;
            }
            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float start = baseAngle - totalSpreadDeg * 0.5f;
            float step = totalSpreadDeg / (count - 1);
            for (int i = 0; i < count; i++)
            {
                float rad = (start + step * i) * Mathf.Deg2Rad;
                Vector2 v = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * speed;
                Spawn(faction, origin, v, radius, dmgCoef, elem);
            }
        }

        public void SpawnRing(BulletFaction faction, Vector2 origin, int count, float startAngleDeg, float speed, float radius, float dmgCoef, ElementType elem)
        {
            float step = 360f / Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                float rad = (startAngleDeg + step * i) * Mathf.Deg2Rad;
                Vector2 v = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * speed;
                Spawn(faction, origin, v, radius, dmgCoef, elem);
            }
        }

        public void Tick(float dt, Rect playBounds)
        {
            _playerBulletGrid.Clear();
            _enemyBulletGrid.Clear();

            float margin = 2.0f;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                BulletData b = _active[i];
                if (!b.Active)
                {
                    _active.RemoveAt(i);
                    PoolFor(b.Faction).Release(b);
                    continue;
                }

                b.X += b.Vx * dt;
                b.Y += b.Vy * dt;
                b.Lifetime -= dt;

                bool outOfBounds =
                    b.Lifetime <= 0f ||
                    b.X < playBounds.xMin - margin || b.X > playBounds.xMax + margin ||
                    b.Y < playBounds.yMin - margin || b.Y > playBounds.yMax + margin;

                if (outOfBounds)
                {
                    _active.RemoveAt(i);
                    PoolFor(b.Faction).Release(b);
                    continue;
                }

                if (b.Visual != null)
                {
                    PlaceVisual(b);
                }

            }
            // Removing an expired shot shifts later indices. Publish only the final list positions.
            for (int i = 0; i < _active.Count; i++)
            {
                BulletData b = _active[i];
                CircleBody body = new CircleBody { EntityId = i, X = b.X, Y = b.Y, Radius = b.Radius };
                if (b.Faction == BulletFaction.Player) _playerBulletGrid.Insert(body);
                else _enemyBulletGrid.Insert(body);
            }
        }

        public void ResolveHitsAgainstCircle(BulletFaction incomingFaction, float x, float y, float targetRadius, Action<BulletData> onHit)
        {
            SpatialGrid2D grid = incomingFaction == BulletFaction.Player ? _playerBulletGrid : _enemyBulletGrid;
            int hits = grid.QueryCircle(x, y, targetRadius, _queryBuffer);
            for (int i = 0; i < hits; i++)
            {
                int idx = _queryBuffer[i];
                if (idx < 0 || idx >= _active.Count) continue;
                BulletData b = _active[idx];
                if (!b.Active) continue;

                if (onHit != null) onHit(b);

                if (b.Pierce)
                {
                    if (b.DecayPerPierce > 0f)
                    {
                        b.CurrentMult *= (1.0f - b.DecayPerPierce);
                        if (b.CurrentMult < 0.05f) b.Active = false;
                    }
                }
                else
                {
                    b.Active = false;
                }
            }
        }

        public void ClearAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                PoolFor(_active[i].Faction).Release(_active[i]);
            }
            _active.Clear();
            _playerBulletGrid.Clear();
            _enemyBulletGrid.Clear();
        }

        private void EnsureVisual(BulletData b)
        {
            if (b.Visual != null) return;
            GameObject prefab = b.Faction == BulletFaction.Player ? playerBulletPrefab : enemyBulletPrefab;
            if (prefab != null)
            {
                GameObject go = Instantiate(prefab, transform);
                b.Visual = go.transform;
            }
        }

        private void PlaceVisual(BulletData b)
        {
            Vector2 p = new Vector2(b.X,b.Y);
            if (chaseCamera == null)
            {
                b.Visual.position = p;
                return;
            }
            Vector3 centre = chaseCamera.Project(p);
            Vector3 tangent = chaseCamera.Project(p + new Vector2(b.Vx,b.Vy) * .025f) - centre;
            float angle = Mathf.Atan2(tangent.y,tangent.x) * Mathf.Rad2Deg - 90f;
            float scale = chaseCamera.ViewHeight * chaseCamera.DepthScale(b.Y);
            bool enemy = b.Faction == BulletFaction.Enemy;
            b.Visual.localScale = new Vector3(scale * (enemy ? .032f : .017f),
                scale * (enemy ? .046f : .068f),1f);
            b.Visual.SetPositionAndRotation(centre,Quaternion.Euler(0f,0f,angle));
        }
    }
}
