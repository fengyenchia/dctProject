using UnityEngine;

namespace AudioBugs.Tutorial
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class RainRoofAudio : MonoBehaviour
    {
        public DesktopLab lab;
        [Range(0f, 1f)] public float roofVolume = .35f;
        [Min(.05f)] public float fadeSeconds = 1f;
        private AudioSource source;
        private bool started;
        private float fadeGain;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0f;
        }

        private void Update()
        {
            if (lab == null || source.clip == null) return;
            if (!lab.CanInteract) {
                if (started) source.Pause();
                return;
            }
            if (started) source.UnPause();
            bool raining = lab.Rules.IsRaining;
            if (raining && !started) {
                source.Play();
                started = true;
            }
            fadeGain = Mathf.MoveTowards(fadeGain, raining ? 1f : 0f, Time.deltaTime / fadeSeconds);
            source.volume = roofVolume * fadeGain;
            if (!raining && started && fadeGain <= 0f) {
                source.Stop();
                started = false;
            }
        }

        private void OnDisable()
        {
            if (source != null) { source.Stop(); source.volume = 0f; }
            started = false;
            fadeGain = 0f;
        }
    }
}
