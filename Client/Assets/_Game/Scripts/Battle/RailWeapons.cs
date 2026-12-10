using System.Collections.Generic;
using Leidian.Core;
using Leidian.Numeric;
using UnityEngine;

namespace Leidian.Battle
{
    public sealed class RailWeapons : MonoBehaviour
    {
        public GameObject gunTemplate, overdriveGunTemplate, droneBoltTemplate, missileTemplate, threatTemplate;
        public GameObject shockwaveTemplate, beamTemplate, arcTemplate, debrisTemplate, streakTemplate;
        public GameObject fireballTemplate, flareTemplate;
        public ParticleSystem impact, vapour;

        private enum ShotType { Gun, OverdriveGun, DroneBolt, Missile, Threat }

        private sealed class Shot
        {
            public Transform View;
            public TrailRenderer Trail;
            public ShotType Type;
            public float Life;
            public float Age;
            public float SpinPhase;
            public Vector3 Velocity;
            public RailTarget Target;
            public float DmgCoef;
        }

        private sealed class RingFx
        {
            public Transform View;
            public Renderer Rend;
            public float Age;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public Color Tint;
        }

        private sealed class FireballFx
        {
            public Transform View;
            public Renderer Rend;
            public float Age;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public Vector3 Drift;
            public Vector3 Spin;
            public Color Tint;
        }

        private sealed class FlareFx
        {
            public Transform View;
            public Renderer Rend;
            public float Age;
            public float Duration;
            public float ScaleX;
            public float ScaleY;
            public Color Tint;
        }

        private sealed class BeamFx
        {
            public Transform View;
            public Renderer Rend;
            public bool IsArc;
            public float Age;
            public float Duration;
            public float Width;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public Color Tint;
        }

        private sealed class LiveArcLink
        {
            public Transform FromT;
            public Vector3 FromPos;
            public Transform ToT;
            public Vector3 ToPos;
            public float Age;
            public float Duration;
            public float RefreshTick;
            public float Width;
            public Color Tint;
        }

        private sealed class DebrisFx
        {
            public Transform View;
            public Vector3 Velocity;
            public Vector3 AngularVel;
            public float Age;
            public float Duration;
        }

        private sealed class StreakFx
        {
            public Transform View;
            public Vector3 LocalPos;
            public float Speed;
            public float Length;
        }

        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static MaterialPropertyBlock _mpb;

        private readonly List<Shot> live = new List<Shot>(256);
        private readonly List<RingFx> rings = new List<RingFx>(64);
        private readonly List<FireballFx> fireballs = new List<FireballFx>(48);
        private readonly List<FlareFx> flares = new List<FlareFx>(32);
        private readonly List<BeamFx> beams = new List<BeamFx>(96);
        private readonly List<LiveArcLink> liveArcs = new List<LiveArcLink>(16);
        private readonly List<DebrisFx> debris = new List<DebrisFx>(64);
        private readonly List<StreakFx> streaks = new List<StreakFx>(24);
        private readonly List<Transform> activeThreats = new List<Transform>(32);

        private ObjectPool<Shot>[] pools;
        private ObjectPool<RingFx> ringPool;
        private ObjectPool<FireballFx> fireballPool;
        private ObjectPool<FlareFx> flarePool;
        private ObjectPool<BeamFx> beamPool;
        private ObjectPool<BeamFx> arcPool;
        private ObjectPool<DebrisFx> debrisPool;
        private RailMission mission;

        public int LiveCount { get { return live.Count; } }
        public int MissilesFired { get; private set; }
        public int MissileHits { get; private set; }
        public int ThreatsFired { get; private set; }
        public int DeflectedThreats { get; private set; }
        public int LightningStrikes { get; private set; }
        public Transform NearestThreat { get; private set; }
        public IReadOnlyList<Transform> ActiveThreats { get { return activeThreats; } }

        public void Begin(RailMission owner)
        {
            mission = owner;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (pools == null)
            {
                pools = new[]
                {
                    Pool(ShotType.Gun, gunTemplate, 42),
                    Pool(ShotType.OverdriveGun, overdriveGunTemplate ? overdriveGunTemplate : gunTemplate, 36),
                    Pool(ShotType.DroneBolt, droneBoltTemplate ? droneBoltTemplate : gunTemplate, 32),
                    Pool(ShotType.Missile, missileTemplate, 20),
                    Pool(ShotType.Threat, threatTemplate, 48)
                };
            }
            if (ringPool == null && shockwaveTemplate)
            {
                ringPool = new ObjectPool<RingFx>(() =>
                {
                    var go = Instantiate(shockwaveTemplate, transform);
                    return new RingFx { View = go.transform, Rend = go.GetComponentInChildren<Renderer>() };
                }, null, r => r.View.gameObject.SetActive(false), 24, 128);
                ringPool.Prewarm(24);
            }
            if (fireballPool == null && fireballTemplate)
            {
                fireballPool = new ObjectPool<FireballFx>(() =>
                {
                    var go = Instantiate(fireballTemplate, transform);
                    return new FireballFx { View = go.transform, Rend = go.GetComponentInChildren<Renderer>() };
                }, null, f => f.View.gameObject.SetActive(false), 20, 84);
                fireballPool.Prewarm(20);
            }
            if (flarePool == null && flareTemplate)
            {
                flarePool = new ObjectPool<FlareFx>(() =>
                {
                    var go = Instantiate(flareTemplate, transform);
                    return new FlareFx { View = go.transform, Rend = go.GetComponentInChildren<Renderer>() };
                }, null, f => f.View.gameObject.SetActive(false), 16, 64);
                flarePool.Prewarm(16);
            }
            if (beamPool == null && beamTemplate)
            {
                beamPool = new ObjectPool<BeamFx>(() =>
                {
                    var go = Instantiate(beamTemplate, transform);
                    return new BeamFx { View = go.transform, Rend = go.GetComponentInChildren<Renderer>(), IsArc = false };
                }, null, b => b.View.gameObject.SetActive(false), 20, 96);
                beamPool.Prewarm(20);
            }
            if (arcPool == null && (arcTemplate || beamTemplate))
            {
                var tpl = arcTemplate ? arcTemplate : beamTemplate;
                arcPool = new ObjectPool<BeamFx>(() =>
                {
                    var go = Instantiate(tpl, transform);
                    return new BeamFx { View = go.transform, Rend = go.GetComponentInChildren<Renderer>(), IsArc = true };
                }, null, b => b.View.gameObject.SetActive(false), 48, 220);
                arcPool.Prewarm(48);
            }
            if (debrisPool == null && debrisTemplate)
            {
                debrisPool = new ObjectPool<DebrisFx>(() =>
                {
                    var go = Instantiate(debrisTemplate, transform);
                    return new DebrisFx { View = go.transform };
                }, null, d => d.View.gameObject.SetActive(false), 28, 120);
                debrisPool.Prewarm(28);
            }
            InitStreaks();
            Clear();
            MissilesFired = MissileHits = ThreatsFired = DeflectedThreats = LightningStrikes = 0;
        }

        private void InitStreaks()
        {
            if (streaks.Count > 0 || !streakTemplate) return;
            // Clean, tasteful peripheral air streaks (18 subtle lines, never cluttering the center!)
            for (int i = 0; i < 18; i++)
            {
                var go = Instantiate(streakTemplate, transform);
                go.SetActive(true);
                float angle = i * 2.39996f;
                float radius = 24f + (i % 5) * 6.5f;
                streaks.Add(new StreakFx
                {
                    View = go.transform,
                    LocalPos = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.58f, (i * 9.5f) % 175f),
                    Speed = 135f + (i % 4) * 26f,
                    Length = 6.5f + (i % 3) * 3.5f
                });
            }
        }

        private ObjectPool<Shot> Pool(ShotType type, GameObject template, int reserve)
        {
            var pool = new ObjectPool<Shot>(() =>
            {
                var go = Instantiate(template, transform);
                return new Shot { Type = type, View = go.transform, Trail = go.GetComponent<TrailRenderer>() };
            }, null, s => { s.View.gameObject.SetActive(false); s.Target = null; }, reserve, 256);
            pool.Prewarm(reserve);
            return pool;
        }

        private Shot Spawn(ShotType type, Vector3 p, Vector3 velocity, float life, float dmgCoef)
        {
            Shot shot = pools[(int)type].Get();
            shot.View.SetPositionAndRotation(p, Quaternion.LookRotation(velocity.sqrMagnitude > 0.001f ? velocity : Vector3.forward));
            shot.Velocity = velocity;
            shot.Life = life;
            shot.Age = 0f;
            shot.Target = null;
            shot.DmgCoef = dmgCoef;
            shot.SpinPhase = (live.Count * 1.618f) % 6.283f;
            shot.View.gameObject.SetActive(true);
            if (shot.Trail) shot.Trail.Clear();
            live.Add(shot);
            return shot;
        }

        public void Gun(Vector3 p, Vector3 aim, bool overdrive = false, float dmgMult = 1f)
        {
            ShotType t = overdrive ? ShotType.OverdriveGun : ShotType.Gun;
            float speed = overdrive ? 650f : 560f;
            float coef = (overdrive ? 0.28f : 0.20f) * dmgMult;
            Spawn(t, p, (aim - p).normalized * speed, 0.95f, coef);
            MuzzleFlash(p, overdrive ? new Color(1f, 0.88f, 0.30f) : new Color(0.24f, 0.95f, 1f));
        }

        public void DroneShot(Vector3 p, Vector3 aim, bool overdrive = false)
        {
            float speed = overdrive ? 590f : 490f;
            float coef = overdrive ? 0.16f : 0.10f;
            Spawn(ShotType.DroneBolt, p, (aim - p).normalized * speed, 0.95f, coef);
        }

        public void Missile(Vector3 p, Vector3 kick, RailTarget target, int salvoIndex = 0)
        {
            var s = Spawn(ShotType.Missile, p, kick.normalized * 145f, 3.8f, 2.0f);
            s.Target = target;
            s.SpinPhase = salvoIndex * 1.15f;
            MissilesFired++;
            MuzzleFlash(p, new Color(1f, 0.72f, 0.22f));
        }

        public void Threat(Vector3 p, Vector3 heading, float speed = 60f)
        {
            if (heading.sqrMagnitude < 0.0001f) heading = Vector3.back;
            Spawn(ShotType.Threat, p, heading.normalized * speed, 5.2f, 1f);
            ThreatsFired++;
        }

        public int FireRailgun(Vector3 origin, Vector3 targetPoint, float dmgCoef, bool overdrive)
        {
            Vector3 dir = (targetPoint - origin).normalized;
            Vector3 end = origin + dir * 320f;
            Color beamCol = overdrive ? new Color(1f, 0.86f, 0.28f) : new Color(0.22f, 0.94f, 1f);
            SpawnBeam(origin, end, overdrive ? 2.8f : 1.9f, 0.22f, beamCol);
            SpawnBeam(origin, end, overdrive ? 0.95f : 0.65f, 0.14f, Color.white);
            SpawnFlare(origin + dir * 2.5f, 14f, 4.5f, 0.18f, beamCol);

            int hits = 0;
            for (int i = mission.Targets.Count - 1; i >= 0; i--)
            {
                var actor = mission.Targets[i];
                if (!actor || !actor.Alive || !actor.Vulnerable) continue;
                Vector3 toActor = actor.transform.position - origin;
                float proj = Vector3.Dot(toActor, dir);
                if (proj < 5f || proj > 320f) continue;
                Vector3 closest = origin + dir * proj;
                float hitRad = actor.Radius + 3.2f;
                if ((actor.transform.position - closest).sqrMagnitude <= hitRad * hitRad)
                {
                    mission.Hit(actor, dmgCoef, false, overdrive);
                    hits++;
                    if (!actor.Alive) Explode(actor.transform.position, actor.IsHeavy ? 2.0f : 1.3f, true);
                    else Burst(actor.transform.position, 10, beamCol, 0.95f);
                }
            }
            return hits;
        }

        public int DeflectNearbyThreats(Vector3 center, float radius)
        {
            float rSq = radius * radius;
            int deflected = 0;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Shot s = live[i];
                if (s.Type != ShotType.Threat) continue;
                if ((s.View.position - center).sqrMagnitude <= rSq)
                {
                    SpawnShockwave(s.View.position, 0.9f, 9f, 0.26f, new Color(0.28f, 0.95f, 1f));
                    Burst(s.View.position, 10, new Color(0.35f, 0.96f, 1f));
                    pools[(int)s.Type].Release(s);
                    live.RemoveAt(i);
                    deflected++;
                    DeflectedThreats++;
                }
            }
            return deflected;
        }

        // === HERO CHAIN LIGHTNING VFX ENGINE ===
        public void StrikeLightningHop(Transform fromT, Vector3 fromFallback, Transform toT, Vector3 toPos, int hopIndex, bool isFinalHop, bool overdrive)
        {
            LightningStrikes++;
            Color arcCol = overdrive
                ? new Color(0.55f, 0.95f, 1f)
                : (isFinalHop ? new Color(0.62f, 0.45f, 1f) : new Color(0.22f, 0.88f, 1f));
            float width = (isFinalHop ? 4.4f : 3.2f) + hopIndex * 0.25f;

            // 1. Live sizzling persistent electric conduit tracking between source & target for 0.52s!
            liveArcs.Add(new LiveArcLink
            {
                FromT = fromT,
                FromPos = fromT ? fromT.position : fromFallback,
                ToT = toT,
                ToPos = toPos,
                Age = 0f,
                Duration = isFinalHop ? 0.62f : 0.48f,
                RefreshTick = 0f,
                Width = width,
                Tint = arcCol
            });

            // 2. Immediate blazing multi-fork lightning trunk + side crackles
            Vector3 startP = fromT ? fromT.position : fromFallback;
            SpawnJaggedArc(startP, toPos, 7, 3.8f, width * 1.15f, 0.14f, arcCol, 2);

            // 3. Electric plasma node detonation at target (violet-cyan shockwaves + anamorphic flare + electric sparks!)
            float scale = (isFinalHop ? 1.85f : 1.15f) + hopIndex * 0.18f;
            SpawnShockwave(toPos, 1.4f * scale, 18f * scale, 0.36f, arcCol);
            SpawnShockwave(toPos, 0.8f * scale, 11f * scale, 0.24f, new Color(0.88f, 0.96f, 1f));
            SpawnFlare(toPos, 30f * scale, 8.5f * scale, 0.26f, arcCol);
            Burst(toPos, Mathf.RoundToInt(22 * scale), arcCol, scale);

            if (isFinalHop)
            {
                // 4th hop finisher EMP shockwave blasts clustered neighbors!
                SpawnShockwave(toPos, 2.5f, 36f, 0.48f, new Color(0.55f, 0.42f, 1f));
                SpawnFireball(toPos, 2.2f, 10.5f, 0.55f, new Color(0.28f, 0.82f, 1f), Vector3.up * 2f);
            }
        }

        public void SpawnJaggedArc(Vector3 a, Vector3 b, int segments, float jitter, float width, float duration, Color tint, int branches = 1)
        {
            Vector3 prev = a;
            Vector3 dir = b - a;
            float dist = dir.magnitude;
            if (dist < 0.1f) return;
            Vector3 fwd = dir / dist;
            Vector3 orthoA = Vector3.Cross(fwd, Vector3.up);
            if (orthoA.sqrMagnitude < 0.01f) orthoA = Vector3.right;
            else orthoA.Normalize();
            Vector3 orthoB = Vector3.Cross(fwd, orthoA);
            float scaledJitter = Mathf.Min(jitter, dist * 0.16f);

            for (int i = 1; i <= segments; i++)
            {
                float u = (float)i / segments;
                Vector3 next = Vector3.Lerp(a, b, u);
                if (i < segments)
                {
                    float env = Mathf.Sin(u * Mathf.PI);
                    next += (orthoA * Random.Range(-scaledJitter, scaledJitter) + orthoB * Random.Range(-scaledJitter, scaledJitter)) * env;
                }
                SpawnArcSegment(prev, next, width, duration, tint);
                // Side crackling branch tendrils off main trunk!
                if (branches > 0 && (i == 2 || i == segments - 2))
                {
                    Vector3 forkMid = next + (orthoA * Random.Range(-1f, 1f) + orthoB * Random.Range(-1f, 1f) + fwd * 0.4f).normalized * (dist * 0.18f);
                    SpawnArcSegment(next, forkMid, width * 0.48f, duration * 0.85f, new Color(0.65f, 0.55f, 1f));
                    branches--;
                }
                prev = next;
            }
        }

        private void SpawnArcSegment(Vector3 start, Vector3 end, float width, float duration, Color tint)
        {
            if (arcPool == null) return;
            var b = arcPool.Get();
            b.StartPos = start;
            b.EndPos = end;
            b.Width = width;
            b.Age = 0f;
            b.Duration = Mathf.Max(0.03f, duration);
            b.Tint = tint;
            b.View.gameObject.SetActive(true);
            OrientBeam(b);
            beams.Add(b);
        }

        public void SpawnShockwave(Vector3 pos, float startScale, float endScale, float duration, Color tint)
        {
            if (ringPool == null) return;
            var r = ringPool.Get();
            r.Age = 0f;
            r.Duration = Mathf.Max(0.05f, duration);
            r.StartScale = startScale;
            r.EndScale = endScale;
            r.Tint = tint;
            r.View.position = pos;
            r.View.localScale = Vector3.one * startScale;
            r.View.gameObject.SetActive(true);
            rings.Add(r);
        }

        public void SpawnFireball(Vector3 pos, float startScale, float endScale, float duration, Color tint, Vector3 drift)
        {
            if (fireballPool == null) return;
            var f = fireballPool.Get();
            f.Age = 0f;
            f.Duration = Mathf.Max(0.12f, duration);
            f.StartScale = startScale;
            f.EndScale = endScale;
            f.Tint = tint;
            f.Drift = drift;
            f.Spin = new Vector3(Random.Range(-110f, 110f), Random.Range(-110f, 110f), Random.Range(-110f, 110f));
            f.View.position = pos;
            f.View.rotation = Random.rotation;
            f.View.localScale = Vector3.one * startScale;
            f.View.gameObject.SetActive(true);
            fireballs.Add(f);
        }

        public void SpawnFlare(Vector3 pos, float scaleX, float scaleY, float duration, Color tint)
        {
            if (flarePool == null) return;
            var fl = flarePool.Get();
            fl.Age = 0f;
            fl.Duration = Mathf.Max(0.06f, duration);
            fl.ScaleX = scaleX;
            fl.ScaleY = scaleY;
            fl.Tint = tint;
            fl.View.position = pos;
            fl.View.localScale = new Vector3(scaleX, scaleY, 1f);
            fl.View.gameObject.SetActive(true);
            flares.Add(fl);
        }

        public void SpawnBeam(Vector3 start, Vector3 end, float width, float duration, Color tint)
        {
            if (beamPool == null) return;
            var b = beamPool.Get();
            b.StartPos = start;
            b.EndPos = end;
            b.Width = width;
            b.Age = 0f;
            b.Duration = Mathf.Max(0.04f, duration);
            b.Tint = tint;
            b.View.gameObject.SetActive(true);
            OrientBeam(b);
            beams.Add(b);
        }

        public void SpawnSpiralFlame(Vector3 pos, float scale)
        {
            SpawnFireball(pos, 0.85f * scale, 3.2f * scale, 0.32f, new Color(1f, 0.42f, 0.08f), Vector3.up * 2f);
            Burst(pos, 4, new Color(1f, 0.56f, 0.14f), 0.65f * scale);
        }

        private void OrientBeam(BeamFx b)
        {
            Vector3 dir = b.EndPos - b.StartPos;
            float len = dir.magnitude;
            if (len < 0.01f) { b.View.localScale = Vector3.zero; return; }
            Vector3 mid = (b.StartPos + b.EndPos) * 0.5f;
            Vector3 toCam = mission && mission.flightCamera ? (mission.flightCamera.transform.position - mid).normalized : Vector3.back;
            Vector3 forward = dir / len;
            Vector3 right = Vector3.Cross(forward, toCam);
            if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
            else right.Normalize();
            Vector3 normal = Vector3.Cross(right, forward);
            b.View.position = mid;
            b.View.rotation = Quaternion.LookRotation(normal, forward);
            b.View.localScale = new Vector3(b.Width, len, 1f);
        }

        public void Explode(Vector3 p, float scale = 1f, bool cyanAccent = false)
        {
            Color mainCol = cyanAccent ? new Color(0.24f, 0.90f, 1f) : new Color(1f, 0.52f, 0.10f);
            Color hotCol = cyanAccent ? new Color(0.58f, 0.96f, 1f) : new Color(1f, 0.74f, 0.24f);

            SpawnFireball(p, 1.7f * scale, 9.2f * scale, 0.48f + 0.12f * scale, mainCol, Vector3.up * 2.5f);
            if (scale >= 1.35f)
            {
                int subBalls = scale >= 2.2f ? 3 : 2;
                for (int i = 0; i < subBalls; i++)
                {
                    Vector3 off = Random.onUnitSphere * (2.4f * scale);
                    SpawnFireball(p + off, 1.1f * scale, 7.0f * scale, 0.56f + i * 0.10f,
                        cyanAccent ? new Color(0.45f, 0.40f, 1f) : new Color(1f, 0.36f, 0.08f), off.normalized * 5f);
                }
            }
            SpawnFlare(p, 24f * scale, 7.5f * scale, 0.24f + 0.05f * scale, hotCol);
            SpawnShockwave(p, 1.6f * scale, 18f * scale, 0.36f + 0.08f * scale, hotCol);
            if (scale >= 1.4f)
                SpawnShockwave(p, 0.9f * scale, 26f * scale, 0.52f, cyanAccent ? new Color(0.55f, 0.42f, 1f) : new Color(1f, 0.32f, 0.08f));

            Burst(p, Mathf.Clamp(Mathf.RoundToInt(26 * scale), 16, 68), mainCol, scale);

            if (debrisPool != null)
            {
                int shards = Mathf.Clamp(Mathf.RoundToInt(5 * scale), 3, 14);
                for (int i = 0; i < shards; i++)
                {
                    var d = debrisPool.Get();
                    float a = i * 2.39996f + p.x;
                    Vector3 v = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.25f, Mathf.Sin(a * 1.7f)) * ((20f + (i % 5) * 7f) * Mathf.Sqrt(scale));
                    d.View.position = p;
                    d.View.localScale = new Vector3(0.46f, 0.22f, 1.25f) * (0.75f + (i % 3) * 0.32f) * Mathf.Min(scale, 2.2f);
                    d.Velocity = v;
                    d.AngularVel = new Vector3(260f + i * 71f, 320f - i * 43f, 220f + i * 53f);
                    d.Age = 0f;
                    d.Duration = 0.55f + (i % 4) * 0.14f;
                    d.View.gameObject.SetActive(true);
                    debris.Add(d);
                }
            }
        }

        public void MuzzleFlash(Vector3 p, Color tint)
        {
            if (!impact) return;
            var emit = new ParticleSystem.EmitParams
            {
                position = p,
                velocity = mission ? mission.airframe.forward * 22f : Vector3.forward * 22f,
                startSize = 1.6f,
                startColor = tint,
                startLifetime = 0.05f
            };
            impact.Emit(emit, 1);
        }

        public void Clear()
        {
            for (int i = live.Count - 1; i >= 0; i--) pools[(int)live[i].Type].Release(live[i]);
            live.Clear();
            activeThreats.Clear();
            NearestThreat = null;
            for (int i = rings.Count - 1; i >= 0; i--) ringPool.Release(rings[i]);
            rings.Clear();
            for (int i = fireballs.Count - 1; i >= 0; i--) fireballPool.Release(fireballs[i]);
            fireballs.Clear();
            for (int i = flares.Count - 1; i >= 0; i--) flarePool.Release(flares[i]);
            flares.Clear();
            for (int i = beams.Count - 1; i >= 0; i--)
            {
                var b = beams[i];
                if (b.IsArc) arcPool.Release(b); else beamPool.Release(b);
            }
            beams.Clear();
            liveArcs.Clear();
            for (int i = debris.Count - 1; i >= 0; i--) debrisPool.Release(debris[i]);
            debris.Clear();
            if (impact) { impact.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); impact.Play(); }
            if (vapour) { vapour.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); vapour.Play(); }
        }

        public void SetPaused(bool pause)
        {
            foreach (var s in live) if (s.Trail) s.Trail.emitting = !pause;
            if (impact) { if (pause) impact.Pause(); else impact.Play(); }
            if (vapour) { if (pause) vapour.Pause(); else vapour.Play(); }
        }

        private static float ClosestFraction(Vector3 relativeStart, Vector3 relativeDelta)
        {
            float n = relativeDelta.sqrMagnitude;
            return n < 0.00001f ? 0f : Mathf.Clamp01(-Vector3.Dot(relativeStart, relativeDelta) / n);
        }

        public void Step(float dt, float enemyDt)
        {
            float closest = float.MaxValue;
            NearestThreat = null;
            activeThreats.Clear();

            for (int i = live.Count - 1; i >= 0; i--)
            {
                Shot s = live[i];
                bool hostile = s.Type == ShotType.Threat;
                float step = hostile ? enemyDt : dt;
                s.Age += step;
                Vector3 p = s.View.position;

                if (s.Type == ShotType.Missile)
                {
                    if (s.Target && s.Target.Alive)
                    {
                        Vector3 desired = (s.Target.transform.position - p).normalized;
                        if (s.Age < 0.24f)
                        {
                            float w = Mathf.Sin(s.Age * 26f + s.SpinPhase);
                            desired = (desired + Vector3.Cross(desired, Vector3.up).normalized * (w * 0.50f)).normalized;
                        }
                        float turnRate = s.Age < 0.18f ? 4.4f : 10.4f;
                        float speed = Mathf.Min(400f, s.Velocity.magnitude + 450f * step);
                        s.Velocity = Vector3.RotateTowards(s.Velocity.normalized, desired, turnRate * step, 0f) * speed;
                    }
                    else
                    {
                        RailTarget fallback = FindNearestTarget(p, 260f);
                        if (fallback) s.Target = fallback;
                    }
                }
                else if (hostile && s.Life > 3.2f)
                {
                    Vector3 desired = (mission.Pilot.transform.position - p).normalized;
                    s.Velocity = Vector3.RotateTowards(s.Velocity.normalized, desired, 0.34f * step, 0f) * s.Velocity.magnitude;
                }

                Vector3 delta = s.Velocity * step;
                float limit = 1f;
                RaycastHit wall = default;
                bool blocked = delta.sqrMagnitude > 0.0001f &&
                               Physics.Raycast(p, delta.normalized, out wall, delta.magnitude, RailCourse.StructureMask);
                if (blocked) limit = wall.distance / Mathf.Max(0.0001f, delta.magnitude);

                RailTarget hit = null;
                bool hitPlayer = false;
                if (hostile)
                {
                    Vector3 r = p - mission.PreviousPilotPosition;
                    Vector3 rel = delta - (mission.Pilot.transform.position - mission.PreviousPilotPosition);
                    float t = ClosestFraction(r, rel);
                    if (t <= limit && (r + rel * t).sqrMagnitude < 4.0f) { hitPlayer = true; limit = t; }
                    float distSq = r.sqrMagnitude;
                    if (!hitPlayer)
                    {
                        activeThreats.Add(s.View);
                        if (distSq < closest) { closest = distSq; NearestThreat = s.View; }
                    }
                }
                else
                {
                    for (int ti = 0; ti < mission.Targets.Count; ti++)
                    {
                        var actor = mission.Targets[ti];
                        if (!actor || !actor.Alive || !actor.Vulnerable) continue;
                        Vector3 r = p - actor.PreviousPosition;
                        Vector3 rel = delta - (actor.transform.position - actor.PreviousPosition);
                        float t = ClosestFraction(r, rel);
                        float hitRad = actor.Radius + (s.Type == ShotType.Missile ? 1.5f : 0.50f);
                        if (t <= limit && (r + rel * t).sqrMagnitude <= hitRad * hitRad)
                        {
                            hit = actor;
                            limit = t;
                        }
                    }
                }

                s.Life -= step;
                if (hit || hitPlayer || blocked || s.Life <= 0f)
                {
                    Vector3 impactPos = p + delta * limit;
                    if (hit)
                    {
                        bool isMissile = s.Type == ShotType.Missile;
                        if (isMissile) MissileHits++;
                        mission.Hit(hit, s.DmgCoef, isMissile, s.Type == ShotType.OverdriveGun);
                        if (isMissile)
                        {
                            SpawnShockwave(impactPos, 1.2f, 15f, 0.28f, new Color(1f, 0.72f, 0.22f));
                            SpawnFlare(impactPos, 18f, 5.5f, 0.18f, new Color(1f, 0.78f, 0.30f));
                            ApplySplashDamage(impactPos, hit, 16f, 1.0f);
                        }
                    }
                    if (hitPlayer) mission.OnPlayerHit(impactPos, 42f, ElementType.Fire);
                    if (hit || hitPlayer || blocked)
                    {
                        if (hit && !hit.Alive)
                        {
                            float exScale = hit.Kind == RailTargetKind.Core ? 3.6f :
                                            hit.Kind == RailTargetKind.Dreadnought ? 3.0f :
                                            hit.Kind == RailTargetKind.PowerNode ? 2.3f :
                                            hit.IsHeavy ? 1.9f :
                                            hit.Kind == RailTargetKind.SwarmDrone ? 0.95f : 1.25f;
                            Explode(impactPos, exScale, s.Type == ShotType.OverdriveGun);
                        }
                        else
                        {
                            Burst(impactPos, s.Type == ShotType.Missile ? 18 : 6,
                                s.Type == ShotType.OverdriveGun ? new Color(0.3f, 0.96f, 1f) : new Color(1f, 0.65f, 0.22f),
                                s.Type == ShotType.Missile ? 1.25f : 0.72f);
                        }
                    }
                    pools[(int)s.Type].Release(s);
                    live.RemoveAt(i);
                    if (mission.Battle.IsPaused) return;
                }
                else
                {
                    s.View.SetPositionAndRotation(p + delta, Quaternion.LookRotation(s.Velocity));
                    if (vapour && (s.Type == ShotType.Missile || s.Type == ShotType.Threat))
                    {
                        var emit = new ParticleSystem.EmitParams
                        {
                            position = p,
                            velocity = -s.Velocity * 0.04f + Random.insideUnitSphere * 1.4f,
                            startSize = s.Type == ShotType.Missile ? 1.55f : 1.15f,
                            startColor = s.Type == ShotType.Missile ? new Color(0.95f, 0.94f, 0.92f, 0.72f) : new Color(0.55f, 0.42f, 0.40f, 0.55f),
                            startLifetime = s.Type == ShotType.Missile ? 0.65f : 0.38f
                        };
                        vapour.Emit(emit, 1);
                    }
                }
            }

            TickLiveArcs(dt);
            TickVisualEffects(dt);
        }

        private void TickLiveArcs(float dt)
        {
            for (int i = liveArcs.Count - 1; i >= 0; i--)
            {
                var link = liveArcs[i];
                link.Age += dt;
                if (link.Age >= link.Duration) { liveArcs.RemoveAt(i); continue; }
                if (link.FromT && link.FromT.gameObject.activeInHierarchy) link.FromPos = link.FromT.position;
                if (link.ToT && link.ToT.gameObject.activeInHierarchy) link.ToPos = link.ToT.position;

                link.RefreshTick -= dt;
                if (link.RefreshTick <= 0f)
                {
                    link.RefreshTick = 0.048f;
                    float fade = 1f - link.Age / link.Duration;
                    SpawnJaggedArc(link.FromPos, link.ToPos, 6, 3.2f, link.Width * (0.55f + 0.55f * fade), 0.058f, link.Tint, fade > 0.45f ? 1 : 0);
                }
            }
        }

        public void ApplyEmpSplash(Vector3 center, RailTarget exclude, float radius, float coef)
        {
            float rSq = radius * radius;
            for (int i = mission.Targets.Count - 1; i >= 0; i--)
            {
                var other = mission.Targets[i];
                if (!other || other == exclude || !other.Alive || !other.Vulnerable) continue;
                if ((other.transform.position - center).sqrMagnitude <= rSq)
                {
                    SpawnJaggedArc(center, other.transform.position, 4, 2.2f, 1.5f, 0.16f, new Color(0.55f, 0.48f, 1f), 0);
                    mission.Hit(other, coef, false, true);
                    if (!other.Alive) Explode(other.transform.position, 1.2f, true);
                }
            }
        }

        private void ApplySplashDamage(Vector3 center, RailTarget primary, float radius, float coef)
        {
            float rSq = radius * radius;
            for (int i = mission.Targets.Count - 1; i >= 0; i--)
            {
                var other = mission.Targets[i];
                if (!other || other == primary || !other.Alive || !other.Vulnerable) continue;
                if ((other.transform.position - center).sqrMagnitude <= rSq)
                {
                    mission.Hit(other, coef, true, false);
                    if (!other.Alive) Explode(other.transform.position, other.IsHeavy ? 1.7f : 1.1f, false);
                }
            }
        }

        private RailTarget FindNearestTarget(Vector3 from, float maxDist)
        {
            RailTarget best = null;
            float bestSq = maxDist * maxDist;
            for (int i = 0; i < mission.Targets.Count; i++)
            {
                var t = mission.Targets[i];
                if (!t || !t.Alive || !t.Vulnerable) continue;
                float dSq = (t.transform.position - from).sqrMagnitude;
                if (dSq < bestSq) { bestSq = dSq; best = t; }
            }
            return best;
        }

        private void TickVisualEffects(float dt)
        {
            Camera cam = mission ? mission.flightCamera : null;

            for (int i = fireballs.Count - 1; i >= 0; i--)
            {
                var f = fireballs[i];
                f.Age += dt;
                float u = f.Age / f.Duration;
                if (u >= 1f) { fireballPool.Release(f); fireballs.RemoveAt(i); continue; }
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                f.View.position += f.Drift * dt;
                f.View.Rotate(f.Spin * dt, Space.Self);
                f.View.localScale = Vector3.one * Mathf.Lerp(f.StartScale, f.EndScale, ease);
                if (f.Rend)
                {
                    _mpb.Clear();
                    _mpb.SetColor(TintId, f.Tint);
                    _mpb.SetFloat(ProgressId, u);
                    f.Rend.SetPropertyBlock(_mpb);
                }
            }

            for (int i = flares.Count - 1; i >= 0; i--)
            {
                var fl = flares[i];
                fl.Age += dt;
                float u = fl.Age / fl.Duration;
                if (u >= 1f) { flarePool.Release(fl); flares.RemoveAt(i); continue; }
                float punch = u < 0.2f ? Mathf.Lerp(0.5f, 1.2f, u / 0.2f) : Mathf.Lerp(1.2f, 0.35f, (u - 0.2f) / 0.8f);
                fl.View.localScale = new Vector3(fl.ScaleX * punch, fl.ScaleY * punch, 1f);
                if (cam) fl.View.rotation = cam.transform.rotation;
                if (fl.Rend)
                {
                    _mpb.Clear();
                    _mpb.SetColor(TintId, fl.Tint);
                    _mpb.SetFloat(AlphaId, (1f - u) * 1.15f);
                    fl.Rend.SetPropertyBlock(_mpb);
                }
            }

            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                r.Age += dt;
                float u = r.Age / r.Duration;
                if (u >= 1f) { ringPool.Release(r); rings.RemoveAt(i); continue; }
                float ease = 1f - (1f - u) * (1f - u);
                r.View.localScale = Vector3.one * Mathf.Lerp(r.StartScale, r.EndScale, ease);
                if (cam) r.View.rotation = cam.transform.rotation;
                if (r.Rend)
                {
                    _mpb.Clear();
                    _mpb.SetColor(TintId, r.Tint);
                    _mpb.SetFloat(AlphaId, (1f - u) * (1f - u) * 1.45f);
                    r.Rend.SetPropertyBlock(_mpb);
                }
            }

            for (int i = beams.Count - 1; i >= 0; i--)
            {
                var b = beams[i];
                b.Age += dt;
                float u = b.Age / b.Duration;
                if (u >= 1f)
                {
                    if (b.IsArc) arcPool.Release(b); else beamPool.Release(b);
                    beams.RemoveAt(i);
                    continue;
                }
                OrientBeam(b);
                if (b.Rend)
                {
                    _mpb.Clear();
                    _mpb.SetColor(TintId, b.Tint);
                    _mpb.SetFloat(AlphaId, (1f - u) * 1.65f);
                    b.Rend.SetPropertyBlock(_mpb);
                }
            }

            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var d = debris[i];
                d.Age += dt;
                if (d.Age >= d.Duration) { debrisPool.Release(d); debris.RemoveAt(i); continue; }
                d.Velocity.y -= 24f * dt;
                d.View.position += d.Velocity * dt;
                d.View.Rotate(d.AngularVel * dt, Space.Self);
                d.View.localScale *= (1f - dt * 0.75f * (d.Age / d.Duration));
            }

            if (cam && streaks.Count > 0)
            {
                bool boost = mission.Pilot && (mission.Pilot.IsUltimateActive || mission.IsRolling);
                float speedMult = boost ? 1.95f : 0.95f;
                float lenMult = boost ? 1.65f : 0.95f;
                Transform ct = cam.transform;
                for (int i = 0; i < streaks.Count; i++)
                {
                    var st = streaks[i];
                    st.LocalPos.z -= st.Speed * speedMult * dt;
                    if (st.LocalPos.z < -8f) st.LocalPos.z += 183f;
                    st.View.SetPositionAndRotation(ct.TransformPoint(st.LocalPos), ct.rotation);
                    st.View.localScale = new Vector3(boost ? 0.10f : 0.055f, boost ? 0.10f : 0.055f, st.Length * lenMult);
                }
            }
        }

        public void Burst(Vector3 p, int count, Color? accent = null, float scale = 1f)
        {
            if (!impact) return;
            Color mid = accent ?? new Color(1f, 0.45f, 0.12f);
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.39996f;
                float elev = ((i % 7) - 3) * 0.34f;
                float speed = (5f + (i % 9) * 3.0f) * Mathf.Sqrt(scale);
                bool coreFlash = i < 3;
                var emit = new ParticleSystem.EmitParams
                {
                    position = p,
                    velocity = new Vector3(Mathf.Sin(a), Mathf.Cos(a) + elev, ((i % 5) - 2) * 0.5f).normalized * (coreFlash ? speed * 0.15f : speed),
                    startSize = coreFlash ? (5.2f * scale) : ((0.85f + (i % 4) * 0.42f) * scale),
                    startColor = coreFlash ? new Color(1f, 0.98f, 0.88f) : (i % 3 == 0 ? new Color(1f, 0.80f, 0.28f) : mid),
                    startLifetime = coreFlash ? 0.14f : (0.24f + 0.055f * (i % 8))
                };
                impact.Emit(emit, 1);
            }
        }
    }
}
