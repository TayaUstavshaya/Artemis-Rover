using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Периодический сейсмический шторм: усиливает вибрацию капсулы и пыльную бурю вокруг ровера.</summary>
    public class SeismicStormController : MonoBehaviour
    {
        public MissionConfigSO config;
        public RoverController rover;
        public ParticleSystem dustParticles;

        public bool Active { get; set; }
        public bool StormNow { get; private set; }

        private float _timer;

        public void ResetStorms()
        {
            SetStorm(false);
            Vector2 r = config != null ? config.stormIntervalRange : new Vector2(55f, 85f);
            _timer = Random.Range(r.x * 0.6f, r.y * 0.8f);
        }

        private void Update()
        {
            if (config == null) return;
            if (!Active)
            {
                if (StormNow) SetStorm(false);
                return;
            }

            if (dustParticles != null && rover != null && StormNow)
                dustParticles.transform.position = rover.transform.position + Vector3.up * 2f;

            _timer -= Time.deltaTime;
            if (_timer > 0f) return;

            if (!StormNow)
            {
                SetStorm(true);
                _timer = config.stormDuration;
            }
            else
            {
                SetStorm(false);
                _timer = Random.Range(config.stormIntervalRange.x, config.stormIntervalRange.y);
            }
        }

        private void SetStorm(bool on)
        {
            if (StormNow == on) return;
            StormNow = on;
            RoverEvents.RaiseSeismicStormChanged(on);
            if (dustParticles != null)
            {
                if (on) dustParticles.Play();
                else dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
