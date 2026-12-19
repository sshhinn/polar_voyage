using System;
using Godot;

namespace PolarRun;

internal sealed class FlightSound
{
    private const int Rate = 24000;
    private readonly AudioStreamPlayer motor;
    private readonly AudioStreamPlayer radio;
    private readonly AudioStreamWav launch = Tone(0.13f, 330, 495, 660);
    private readonly AudioStreamWav cleared = Tone(0.1f, 580, 870);
    private readonly AudioStreamWav missed = Tone(0.14f, 235, 165);
    private readonly AudioStreamWav warning = Tone(0.12f, 420, 420);
    private readonly AudioStreamWav impact = Impact();
    private readonly AudioStreamWav charge = Tone(0.105f, 600, 805, 1020);
    private readonly AudioStreamWav shield = Tone(0.08f, 440, 660);
    private readonly AudioStreamWav delivered = Tone(0.20f, 330, 415, 495, 660);
    private readonly AudioStreamWav failed = Tone(0.20f, 300, 225, 150);
    private float engineLevel;

    public FlightSound(Node parent)
    {
        var engine = Make(Rate * 2, i =>
        {
            float phase = Mathf.Tau * i / Rate;
            return (0.8f + 0.2f * Mathf.Sin(phase * 2.5f)) * (0.27f * Mathf.Sin(41 * phase) +
                0.11f * Mathf.Sin(82 * phase) + 0.045f * Mathf.Sin(126 * phase));
        });
        engine.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        engine.LoopEnd = Rate * 2;
        motor = new AudioStreamPlayer { Stream = engine, VolumeDb = -80f };
        radio = new AudioStreamPlayer { VolumeDb = -10f };
        parent.AddChild(motor);
        parent.AddChild(radio);
        motor.Play();
    }

    public void Update(FlightModel flight, bool muted, float delta)
    {
        engineLevel = Mathf.MoveToward(engineLevel, flight.Phase == FlightPhase.Flying ? 0.28f : 0f, delta * 1.8f);
        motor.VolumeDb = muted ? -80f : Mathf.LinearToDb(Mathf.Max(0.0001f, engineLevel));
        motor.PitchScale = 0.72f + flight.Speed / 35f;
        radio.VolumeDb = muted ? -80f : -10f;
    }

    public void Launch() => Play(launch);
    public void Gate(bool accepted) => Play(accepted ? cleared : missed);
    public void Warning() => Play(warning);
    public void Encounter(FlightFeedback feedback)
    {
        AudioStreamWav clip = feedback switch
        {
            FlightFeedback.Impact => impact,
            FlightFeedback.CellCollected or FlightFeedback.Boost => charge,
            FlightFeedback.ShieldActivated or FlightFeedback.ShieldBlocked => shield,
            FlightFeedback.Ice => warning,
            _ => null
        };
        if (clip != null)
            Play(clip);
    }

    public void Complete(bool success) => Play(success ? delivered : failed);

    private void Play(AudioStreamWav clip)
    {
        radio.Stream = clip;
        radio.Play();
    }

    private static AudioStreamWav Impact()
    {
        var noise = new Random(1717);
        return Make((int)(Rate * 0.33f), i =>
        {
            float t = i / (float)Rate;
            float bass = Mathf.Sin(Mathf.Tau * (66f * t - 35f * t * t)) * Mathf.Exp(-15f * t);
            float rattle = ((float)noise.NextDouble() * 2f - 1f) * Mathf.Exp(-32f * t);
            return (bass * 0.79f + rattle * 0.19f) * Mathf.Min(1f, t * 850f);
        });
    }

    private static AudioStreamWav Tone(float duration, params float[] notes)
    {
        int length = Mathf.RoundToInt(Rate * duration);
        return Make(length * notes.Length, i =>
        {
            int position = i % length;
            float progress = (float)position / length;
            float volume = Mathf.Min(1f, 14f * progress) * Mathf.Pow(1f - progress, 1.6f);
            float phase = Mathf.Tau * notes[i / length] * position / Rate;
            return volume * (0.42f * Mathf.Sin(phase) + 0.08f * Mathf.Sin(phase * 2));
        });
    }

    private static AudioStreamWav Make(int length, Func<int, float> sample)
    {
        byte[] pcm = new byte[length * 2];
        for (int i = 0; i < length; i++)
        {
            short value = (short)(sample(i) * short.MaxValue);
            pcm[i * 2] = (byte)value;
            pcm[i * 2 + 1] = (byte)(value >> 8);
        }
        return new AudioStreamWav { MixRate = Rate, Format = AudioStreamWav.FormatEnum.Format16Bits, Data = pcm };
    }
}
