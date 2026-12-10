using UnityEngine;

namespace Leidian.Battle
{
    /// <summary>
    /// Audio volume controller + camera trauma shake for hit feedback & explosions (F0.5, F1.10, F9.10).
    /// </summary>
    public sealed class AudioAndVfxManager : MonoBehaviour
    {
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private Transform shakeTarget;
        [SerializeField] private float maxShakeOffset = 0.25f;

        private float _trauma;
        private Vector3 _baseTargetPos;

        private void Awake()
        {
            if (shakeTarget != null) _baseTargetPos = shakeTarget.localPosition;
        }

        public void SetVolumes(float musicVol, float sfxVol)
        {
            if (bgmSource != null) bgmSource.volume = Mathf.Clamp01(musicVol);
            if (sfxSource != null) sfxSource.volume = Mathf.Clamp01(sfxVol);
        }

        public void PlaySfx(AudioClip clip, float pitchScale = 1.0f)
        {
            if (sfxSource == null || clip == null) return;
            sfxSource.pitch = pitchScale;
            sfxSource.PlayOneShot(clip);
        }

        public void AddScreenShake(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        private void LateUpdate()
        {
            if (shakeTarget == null) return;
            if (_trauma > 0.001f)
            {
                float mag = _trauma * _trauma * maxShakeOffset;
                float ox = (Random.value * 2f - 1f) * mag;
                float oy = (Random.value * 2f - 1f) * mag;
                shakeTarget.localPosition = _baseTargetPos + new Vector3(ox, oy, 0f);
                _trauma = Mathf.Max(0f, _trauma - Time.unscaledDeltaTime * 2.4f);
            }
            else
            {
                shakeTarget.localPosition = _baseTargetPos;
            }
        }
    }
}
