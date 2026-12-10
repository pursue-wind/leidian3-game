using UnityEngine;

namespace Leidian.Battle
{
    /// <summary>
    /// 2.5D top-down orthographic camera rig & playfield bounds (F1.1).
    /// Keeps fighter resting at 1/3 viewport height from bottom (below screen center, per design doc).
    /// Supports 9:16 through 9:21 mobile aspect ratios without cropping playfield width.
    /// </summary>
    public sealed class BattleCameraRig : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float referenceHalfWidth = 5.4f; // Fixed horizontal playfield = 10.8 world units
        [SerializeField] private float edgePadding = 0.6f;
        [SerializeField] private Transform[] parallaxLayers;
        [SerializeField] private float[] parallaxSpeeds;
        [SerializeField] private float tileHeight = 24f;

        public Rect PlayBounds { get; private set; }
        public Vector3 DefaultFighterSpawn { get; private set; }
        public float ViewHeight { get { return targetCamera.orthographicSize * 2f; } }
        public float ViewWidth { get { return ViewHeight * targetCamera.aspect; } }
        private float _lastAspect;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            ConfigureCamera();
        }

        public void ConfigureCamera()
        {
            if (targetCamera == null) return;
            targetCamera.orthographic = true;
            float aspect = targetCamera.aspect;
            _lastAspect = aspect;
            // Constant horizontal playfield width across 9:16 ~ 9:21
            float orthoHalfHeight = referenceHalfWidth / Mathf.Clamp(aspect, 0.35f, 9f / 16f);
            targetCamera.orthographicSize = orthoHalfHeight;

            float minX = -referenceHalfWidth + edgePadding;
            float maxX = referenceHalfWidth - edgePadding;
            float minY = -orthoHalfHeight + edgePadding * 1.5f;
            float maxY = orthoHalfHeight - edgePadding * 2.0f;
            PlayBounds = Rect.MinMaxRect(minX, minY, maxX, maxY);

            // Fighter rests at 1/3 height from bottom (2/3 below top / below center)
            float spawnY = Mathf.Lerp(-orthoHalfHeight, orthoHalfHeight, 1f / 3f);
            DefaultFighterSpawn = new Vector3(0f, spawnY, 0f);
        }

        private void Update()
        {
            if (targetCamera != null && !Mathf.Approximately(_lastAspect, targetCamera.aspect))
                ConfigureCamera();
        }

        // Gameplay stays in its original XY plane. Every chase-view actor and shot
        // uses the same converging lanes, so their rendered centres meet on impact.
        public float DepthScale(float y)
        {
            return Mathf.Lerp(1f, .43f, Mathf.InverseLerp(PlayBounds.yMin, PlayBounds.yMax, y));
        }

        public Vector3 Project(Vector2 point)
        {
            float t = (point.y - PlayBounds.yMin) / Mathf.Max(1f, PlayBounds.height);
            float viewportY = .08f + .72f * t / Mathf.Max(.5f, .83f + .17f * t);
            return new Vector3(point.x / referenceHalfWidth * ViewWidth * .49f * DepthScale(point.y),
                (viewportY - .5f) * ViewHeight, Mathf.Lerp(-2f, 2f, t));
        }

        public Vector3 ClampToPlayfield(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, PlayBounds.xMin, PlayBounds.xMax);
            pos.y = Mathf.Clamp(pos.y, PlayBounds.yMin, PlayBounds.yMax);
            pos.z = 0f;
            return pos;
        }

        public void TickParallax(float dt)
        {
            if (parallaxLayers == null || parallaxSpeeds == null) return;
            int n = Mathf.Min(parallaxLayers.Length, parallaxSpeeds.Length);
            for (int i = 0; i < n; i++)
            {
                Transform t = parallaxLayers[i];
                if (t == null) continue;
                Vector3 p = t.position;
                p.y -= parallaxSpeeds[i] * dt;
                if (p.y <= -tileHeight) p.y += tileHeight * 2f;
                t.position = p;
            }
        }
    }
}
