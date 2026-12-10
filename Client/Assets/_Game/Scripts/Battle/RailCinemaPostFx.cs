using UnityEngine;

namespace Leidian.Battle
{
    /// <summary>
    /// Built-in RP cinematic post-processing rig providing real-time Anamorphic Bloom,
    /// impact Chromatic Aberration, Radial Speed Blur, and Filmic Tone Mapping.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class RailCinemaPostFx : MonoBehaviour
    {
        public Material postMaterial;
        public RailMission mission;

        private static readonly int BloomId = Shader.PropertyToID("_BloomIntensity");
        private static readonly int ChromaticId = Shader.PropertyToID("_Chromatic");
        private static readonly int RadialId = Shader.PropertyToID("_RadialBlur");

        private float _impactChromatic;
        private float _impactBlur;
        private float _impactBloom;

        public void Pulse(float chromatic, float radialBlur, float bloomBoost = 0.45f)
        {
            _impactChromatic = Mathf.Max(_impactChromatic, chromatic);
            _impactBlur = Mathf.Max(_impactBlur, radialBlur);
            _impactBloom = Mathf.Max(_impactBloom, bloomBoost);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _impactChromatic = Mathf.Max(0f, _impactChromatic - dt * 0.075f);
            _impactBlur = Mathf.Max(0f, _impactBlur - dt * 0.09f);
            _impactBloom = Mathf.Max(0f, _impactBloom - dt * 1.6f);
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            if (!postMaterial || (mission && !mission.Engaged))
            {
                Graphics.Blit(src, dest);
                return;
            }

            bool overdrive = mission && mission.Pilot && mission.Pilot.IsUltimateActive;
            bool lightningAim = mission && mission.LightningSelecting;
            bool rolling = mission && mission.IsRolling;

            float bloom = 0.58f + (overdrive ? 0.24f : 0f) + (lightningAim ? 0.18f : 0f) + _impactBloom * 0.55f;
            float chroma = (overdrive ? 0.0022f : 0f) + _impactChromatic * 0.42f;
            float blur = (overdrive ? 0.0065f : (rolling ? 0.0085f : 0f)) + _impactBlur * 0.42f;

            postMaterial.SetFloat(BloomId, Mathf.Clamp(bloom, 0.35f, 1.25f));
            postMaterial.SetFloat(ChromaticId, Mathf.Clamp(chroma, 0f, 0.011f));
            postMaterial.SetFloat(RadialId, Mathf.Clamp(blur, 0f, 0.016f));
            Graphics.Blit(src, dest, postMaterial);
        }
    }
}
