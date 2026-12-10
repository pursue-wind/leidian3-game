using Leidian.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace Leidian.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RailSight : MaskableGraphic
    {
        public RailMission mission;

        private static readonly Color Ice = new Color(0.45f, 0.96f, 1f, 0.92f);
        private static readonly Color ElectricCyan = new Color(0.24f, 0.94f, 1f, 1f);
        private static readonly Color ElectricViolet = new Color(0.62f, 0.48f, 1f, 1f);
        private static readonly Color Amber = new Color(1f, 0.78f, 0.24f, 1f);
        private static readonly Color Gold = new Color(1f, 0.92f, 0.45f, 1f);
        private static readonly Color Warning = new Color(1f, 0.28f, 0.14f, 1f);
        private static readonly Color DarkOutline = new Color(0.02f, 0.055f, 0.07f, 0.76f);
        private static readonly int[] Signs = { -1, 1 };

        protected override void Awake() { useLegacyMeshGeneration = false; base.Awake(); }
        private void LateUpdate() { SetVerticesDirty(); }

        private bool Position(Vector3 world, out Vector2 p)
        {
            Camera cam = mission.flightCamera;
            Vector3 s = cam.WorldToViewportPoint(world);
            Rect safe = Screen.safeArea, r = rectTransform.rect;
            float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
            p = new Vector2(
                r.xMin + r.width * (s.x * w - safe.xMin) / Mathf.Max(1f, safe.width),
                r.yMin + r.height * (s.y * h - safe.yMin) / Mathf.Max(1f, safe.height));
            return s.z > cam.nearClipPlane;
        }

        private void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, ca, Vector2.zero);
            vh.AddVert(b, cb, Vector2.zero);
            vh.AddVert(c, cc, Vector2.zero);
            vh.AddVert(d, cd, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        private void DrawEdgeGlow(VertexHelper vh, Rect r, float thickness, Color edgeCol)
        {
            Color clear = new Color(edgeCol.r, edgeCol.g, edgeCol.b, 0f);
            Quad(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + thickness, r.yMin), new Vector2(r.xMin + thickness, r.yMax), new Vector2(r.xMin, r.yMax), edgeCol, clear, clear, edgeCol);
            Quad(vh, new Vector2(r.xMax - thickness, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - thickness, r.yMax), clear, edgeCol, edgeCol, clear);
            Quad(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + thickness), new Vector2(r.xMin, r.yMin + thickness), edgeCol, edgeCol, clear, clear);
            Quad(vh, new Vector2(r.xMin, r.yMax - thickness), new Vector2(r.xMax, r.yMax - thickness), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), clear, clear, edgeCol, edgeCol);
        }

        private void Stroke(VertexHelper vh, Vector2 a, Vector2 b, Color tint, float width)
        {
            Vector2 v = b - a;
            if (v.sqrMagnitude < 0.0001f) return;
            Vector2 n = new Vector2(-v.y, v.x).normalized * width * 0.5f;
            int i = vh.currentVertCount;
            vh.AddVert(a + n, tint, Vector2.zero);
            vh.AddVert(b + n, tint, Vector2.zero);
            vh.AddVert(b - n, tint, Vector2.zero);
            vh.AddVert(a - n, tint, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        private void Line(VertexHelper vh, Vector2 a, Vector2 b, Color tint, float width = 1.6f)
        {
            Stroke(vh, a, b, DarkOutline, width + 1.6f);
            Stroke(vh, a, b, tint, width);
        }

        private void Ring(VertexHelper vh, Vector2 p, float r, Color tint, int sides, float width = 1.6f, float angleOffset = 0f)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = angleOffset + i * 2f * Mathf.PI / sides;
                float b = angleOffset + (i + 1) * 2f * Mathf.PI / sides;
                Line(vh, p + r * new Vector2(Mathf.Cos(a), Mathf.Sin(a)), p + r * new Vector2(Mathf.Cos(b), Mathf.Sin(b)), tint, width);
            }
        }

        private void JaggedLink(VertexHelper vh, Vector2 a, Vector2 b, Color tint, float width, float phase)
        {
            Vector2 dir = b - a;
            float len = dir.magnitude;
            if (len < 2f) return;
            Vector2 perp = new Vector2(-dir.y, dir.x) / len;
            Vector2 prev = a;
            int segs = 6;
            for (int s = 1; s <= segs; s++)
            {
                float u = (float)s / segs;
                Vector2 next = Vector2.Lerp(a, b, u);
                if (s < segs)
                {
                    float zig = Mathf.Sin(phase * 18f + s * 4.7f) * 8f * Mathf.Sin(u * Mathf.PI);
                    next += perp * zig;
                }
                Stroke(vh, prev, next, ElectricViolet, width + 2.2f);
                Stroke(vh, prev, next, tint, width);
                prev = next;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!mission || !mission.Engaged) return;

            Rect r = rectTransform.rect;
            bool overdrive = mission.Pilot && mission.Pilot.IsUltimateActive;
            bool lightningMode = mission.LightningSelecting;
            float tNow = Time.unscaledTime;

            // 1. Clean Cinematic Edge Feedback (Overdrive / Lightning Bullet-Time / Damage / Flash)
            if (lightningMode)
            {
                DrawEdgeGlow(vh, r, 72f, new Color(0.18f, 0.72f, 1f, 0.34f));
            }
            else if (overdrive)
            {
                float pulse = 0.24f + 0.10f * Mathf.Sin(tNow * 10f);
                DrawEdgeGlow(vh, r, 68f, new Color(0.18f, 0.88f, 1f, pulse));
            }
            if (mission.DamageFlash > 0.01f)
            {
                DrawEdgeGlow(vh, r, 96f, new Color(1f, 0.16f, 0.08f, mission.DamageFlash * 0.58f));
            }
            if (mission.WhiteFlash > 0.01f)
            {
                Color wf = new Color(1f, 0.98f, 0.94f, mission.WhiteFlash * 0.28f);
                Quad(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), wf, wf, wf, wf);
            }

            // 2. Clean Main Reticle + Hitmarker X
            Vector2 aimPos;
            Position(mission.AimPoint, out aimPos);
            Color reticleCol = overdrive ? Gold : Ice;
            Ring(vh, aimPos, overdrive ? 11f : 8.5f, reticleCol, 16, 1.7f);
            for (int i = 0; i < 4; i++)
            {
                Vector2 arm = i == 0 ? Vector2.right : i == 1 ? Vector2.left : i == 2 ? Vector2.up : Vector2.down;
                Line(vh, aimPos + arm * 13f, aimPos + arm * 21f, reticleCol, 1.7f);
            }
            if (mission.HitMarkerTimer > 0f)
            {
                Color hmCol = mission.HitMarkerKill ? Gold : Color.white;
                float spread = mission.HitMarkerKill ? 13f : 10f;
                float len = mission.HitMarkerKill ? 11f : 7.5f;
                foreach (int sx in Signs)
                {
                    foreach (int sy in Signs)
                    {
                        Vector2 dir = new Vector2(sx, sy).normalized;
                        Line(vh, aimPos + dir * spread, aimPos + dir * (spread + len), hmCol, mission.HitMarkerKill ? 2.6f : 1.9f);
                    }
                }
            }

            // 3. Missile Scan Ring (Skill 2)
            if (mission.Scanning)
            {
                float scanR = r.height * mission.LockRadius;
                Ring(vh, aimPos, scanR, overdrive ? ElectricCyan : Amber, 48, 2.0f);
            }

            // 4. Chain Lightning Preview Conductive Chain (Player -> Pick 1 -> Pick 2 -> Pick 3 -> Pick 4)
            Vector2 p;
            if (lightningMode && mission.LightningPicks.Count > 0 && mission.airframe)
            {
                Vector2 prevPt;
                bool hasPrev = Position(mission.airframe.position, out prevPt);
                for (int i = 0; i < mission.LightningPicks.Count; i++)
                {
                    var pick = mission.LightningPicks[i];
                    if (!pick || !pick.Alive || !Position(pick.transform.position, out p)) continue;
                    if (hasPrev) JaggedLink(vh, prevPt, p, ElectricCyan, 2.4f, tNow + i * 1.3f);
                    Ring(vh, p, 24f, ElectricViolet, 6, 2.4f, tNow * 3.2f + i);
                    Ring(vh, p, 17f, ElectricCyan, 4, 2.2f, -tNow * 4.5f);
                    prevPt = p;
                    hasPrev = true;
                }
            }

            // 5. Clean Target Brackets (only Locked / Lightning-Eligible / Heavy / Boss — ZERO noisy small-enemy clutter!)
            foreach (var t in mission.Targets)
            {
                if (!t || !t.Alive || !Position(t.transform.position, out p)) continue;

                if (!t.Vulnerable)
                {
                    if (t.Kind == RailTargetKind.Core)
                        Ring(vh, p, 34f, new Color(0.22f, 0.85f, 1f, 0.72f), 6, 2.2f, tNow * 0.9f);
                    continue;
                }

                bool locked = mission.Locks.Contains(t);
                bool lightningPicked = mission.LightningPicks.Contains(t);

                // In Lightning Selection Mode, pulse a clean clickable cyan circle on every selectable target!
                if (lightningMode && !lightningPicked)
                {
                    float pulseR = 17f + 3f * Mathf.Sin(tNow * 10f);
                    Ring(vh, p, pulseR, new Color(0.32f, 0.94f, 1f, 0.86f), 12, 1.8f);
                }

                bool showBracket = locked || t.IsHeavy || t.Kind == RailTargetKind.Turret;
                if (!showBracket)
                {
                    if (mission.Scanning && t.Dwell > 0f)
                        Ring(vh, p, 8f + t.Dwell * 24f, Amber, 8, 1.8f);
                    continue;
                }

                Color c = locked ? (overdrive ? Gold : Amber) :
                          (t.Kind == RailTargetKind.Dreadnought || t.Kind == RailTargetKind.AceCaptain ? Warning : Ice);
                float rad = t.Kind == RailTargetKind.Core ? 34f :
                            t.Kind == RailTargetKind.Dreadnought ? 42f :
                            t.Kind == RailTargetKind.PowerNode ? 22f :
                            t.Kind == RailTargetKind.Gunship ? 26f : 18f;
                float armLen = rad * 0.44f;

                foreach (int sx in Signs)
                {
                    foreach (int sy in Signs)
                    {
                        Vector2 corner = p + new Vector2(rad * sx, rad * sy);
                        Line(vh, corner, corner - Vector2.right * sx * armLen, c, 2.0f);
                        Line(vh, corner, corner - Vector2.up * sy * armLen, c, 2.0f);
                    }
                }

                if (locked)
                {
                    Ring(vh, p, rad * 0.72f, c, 4, 1.8f, tNow * 3.2f);
                }

                if (t.IsHeavy || t.Kind == RailTargetKind.Turret)
                {
                    float hpRatio = Mathf.Clamp01(t.Health / Mathf.Max(1f, t.MaxHealth));
                    Vector2 barStart = p + new Vector2(-rad, rad + 6f);
                    Stroke(vh, barStart, barStart + new Vector2(2f * rad, 0f), DarkOutline, 4.8f);
                    Stroke(vh, barStart, barStart + new Vector2(2f * rad * hpRatio, 0f), t.Kind == RailTargetKind.Core ? Gold : c, 3.0f);
                }
            }

            // 6. Clean Threat Warning: at most 2 nearest incoming projectiles (zero screen clutter!)
            var threats = mission.weapons.ActiveThreats;
            int shown = 0;
            for (int i = 0; i < threats.Count && shown < 2; i++)
            {
                var threat = threats[i];
                if (!threat || !threat.gameObject.activeSelf) continue;
                bool front = Position(threat.position, out p);
                if (!front) p = -p;
                p.x = Mathf.Clamp(p.x, r.xMin + 34f, r.xMax - 34f);
                p.y = Mathf.Clamp(p.y, r.yMin + 58f, r.yMax - 48f);
                Line(vh, p + new Vector2(-9f, 8f), p + Vector2.down * 3f, Warning, 2.6f);
                Line(vh, p + Vector2.down * 3f, p + new Vector2(9f, 8f), Warning, 2.6f);
                shown++;
            }
        }
    }
}
