using UnityEngine;

namespace PolarRun
{
    public sealed class FlightAudio
    {
        private const int SampleRate = 24000;
        private readonly AudioSource motor;
        private readonly AudioSource radio;
        private readonly AudioSource contact;
        private readonly AudioClip launch;
        private readonly AudioClip cleared;
        private readonly AudioClip missed;
        private readonly AudioClip warning;
        private readonly AudioClip impact;
        private readonly AudioClip charge;
        private readonly AudioClip shield;
        private readonly AudioClip delivered;
        private readonly AudioClip failed;

        public FlightAudio(GameObject owner)
        {
            motor = owner.AddComponent<AudioSource>();
            motor.playOnAwake = false;
            motor.loop = true;
            motor.volume = 0f;
            motor.clip = MakeMotor();
            motor.Play();
            radio = owner.AddComponent<AudioSource>();
            radio.playOnAwake = false;
            contact = owner.AddComponent<AudioSource>();
            contact.playOnAwake = false;
            launch = MakeTones("Launch clearance", 0.13f, 330, 495, 660);
            cleared = MakeTones("Gate accepted", 0.10f, 580, 870);
            missed = MakeTones("Gate missed", 0.14f, 235, 165);
            warning = MakeTones("Airlock alert", 0.12f, 420, 420);
            impact = MakeImpact();
            charge = MakeTones("Energy cell", 0.105f, 600, 805, 1020);
            shield = MakeTones("Shield", 0.08f, 440, 660);
            delivered = MakeTones("Sample received", 0.20f, 330, 415, 495, 660);
            failed = MakeTones("Flight incomplete", 0.20f, 300, 225, 150);
        }

        public void Update(FlightModel flight, bool muted)
        {
            motor.mute = radio.mute = contact.mute = muted;
            bool flying = flight.Phase == FlightPhase.Flying;
            motor.volume = Mathf.MoveTowards(motor.volume, flying ? 0.28f : 0f, Time.unscaledDeltaTime * 1.8f);
            motor.pitch = 0.72f + flight.Speed / 35f;
        }

        public void Launch() => radio.PlayOneShot(launch, 0.48f);
        public void Gate(bool clearedGate) => radio.PlayOneShot(clearedGate ? cleared : missed, 0.45f);
        public void Warning() => radio.PlayOneShot(warning, 0.32f);
        public void Encounter(FlightFeedback feedback, float impactStrength, float impactSide)
        {
            if (feedback == FlightFeedback.Impact)
            {
                contact.panStereo = impactSide * 0.68f;
                contact.PlayOneShot(impact, 0.42f + impactStrength * 0.50f);
                return;
            }

            AudioClip clip = feedback switch
            {
                FlightFeedback.CellCollected or FlightFeedback.Boost => charge,
                FlightFeedback.ShieldActivated or FlightFeedback.ShieldBlocked => shield,
                FlightFeedback.Ice => warning,
                _ => null
            };
            if (clip != null)
                radio.PlayOneShot(clip, 0.47f);
        }

        public void Complete(bool success) => radio.PlayOneShot(success ? delivered : failed, 0.55f);

        public void Release()
        {
            motor.Stop();
            contact.Stop();
            radio.Stop();
            foreach (AudioClip clip in new[] { motor.clip, launch, cleared, missed, warning, impact, charge, shield, delivered, failed })
                Object.Destroy(clip);
        }

        private static AudioClip MakeImpact()
        {
            var samples = new float[(int)(SampleRate * 0.33f)];
            var noise = new System.Random(1717);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SampleRate;
                float bass = Mathf.Sin(2f * Mathf.PI * (66f * t - 35f * t * t)) * Mathf.Exp(-15f * t);
                float rattle = ((float)noise.NextDouble() * 2f - 1f) * Mathf.Exp(-32f * t);
                samples[i] = (bass * 0.79f + rattle * 0.19f) * Mathf.Min(1f, t * 850f);
            }
            return MakeClip("Столкновение с корпусом", samples);
        }

        private static AudioClip MakeMotor()
        {
            var samples = new float[SampleRate * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float phase = 2f * Mathf.PI * i / SampleRate;
                float modulation = 0.8f + 0.2f * Mathf.Sin(phase * 2.5f);
                samples[i] = modulation * (0.27f * Mathf.Sin(phase * 41f) + 0.11f * Mathf.Sin(phase * 82f) +
                    0.045f * Mathf.Sin(phase * 126f) + 0.025f * Mathf.Sin(phase * 193f));
            }
            return MakeClip("Capsule motor", samples);
        }

        private static AudioClip MakeTones(string name, float duration, params float[] frequencies)
        {
            int noteSamples = Mathf.RoundToInt(duration * SampleRate);
            var samples = new float[noteSamples * frequencies.Length];
            for (int note = 0; note < frequencies.Length; note++)
            {
                for (int i = 0; i < noteSamples; i++)
                {
                    float progress = (float)i / noteSamples;
                    float envelope = Mathf.Min(1f, 14f * progress) * Mathf.Pow(1f - progress, 1.6f);
                    float phase = 2f * Mathf.PI * frequencies[note] * i / SampleRate;
                    samples[note * noteSamples + i] = envelope * (0.42f * Mathf.Sin(phase) + 0.08f * Mathf.Sin(phase * 2f));
                }
            }
            return MakeClip(name, samples);
        }

        private static AudioClip MakeClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
