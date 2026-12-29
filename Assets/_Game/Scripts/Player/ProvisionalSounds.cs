using System;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Sonidos provisionales, generados por código. Quien crea uno lo destruye.</summary>
    public static class ProvisionalSounds
    {
        const int SampleRate = 22050;

        /// <summary>Golpe del casco oído desde dentro.</summary>
        public static AudioClip CreateHit() => CreateThud("Golpe", 0.4f, 90f, 45f, 900f);

        /// <summary>El mismo, apagado por el agua.</summary>
        public static AudioClip CreateDullHit() => CreateThud("Golpe en el agua", 0.4f, 60f, 35f, 250f);

        public static AudioClip CreateExplosion() => CreateThud("Estruendo", 2f, 70f, 25f, 600f);

        /// <summary>Dos bajadas de tono.</summary>
        public static AudioClip CreateCriticalAlarm()
        {
            const float FallTime = 0.4f;
            const float HighFrequency = 440f;
            const float LowFrequency = 220f;

            var phase = 0f;
            return Create("Casco crítico", 2f * FallTime, time =>
            {
                var progress = time % FallTime / FallTime;
                phase += Mathf.Lerp(HighFrequency, LowFrequency, progress) / SampleRate;
                return Mathf.Sin(2f * Mathf.PI * phase) * Mathf.Sin(Mathf.PI * progress);
            });
        }

        /// <summary>Chasquidos irregulares. En bucle.</summary>
        public static AudioClip CreateFireLoop()
        {
            const float CracklesPerSecond = 22f;
            const float CrackleTime = 0.006f;

            var random = new System.Random(2);
            var crackle = 0f;
            return Create("Fuego", 2f, time =>
            {
                crackle *= 1f - 1f / (CrackleTime * SampleRate);
                if (random.NextDouble() < CracklesPerSecond / SampleRate)
                {
                    crackle = 0.3f + 0.7f * (float)random.NextDouble();
                }

                return crackle * Noise(random);
            });
        }

        /// <summary>Un crujido metálico grave cada 2 s. En bucle.</summary>
        public static AudioClip CreateDentLoop() => CreateCreak("Abolladura", 2f, 0.7f, 95f);

        /// <summary>El casco se queja de la presión: largo y más grave.</summary>
        public static AudioClip CreatePressureCreak() => CreateCreak("Crujido del casco", 1.8f, 1.8f, 60f);

        /// <param name="creakTime">Segundos que suena. El resto del clip, silencio.</param>
        static AudioClip CreateCreak(string clipName, float duration, float creakTime, float frequency)
        {
            var phase = 0f;
            return Create(clipName, duration, time =>
            {
                if (time >= creakTime)
                {
                    return 0f;
                }

                var progress = time / creakTime;
                phase += (frequency + 30f * Mathf.Sin(9f * progress)) / SampleRate;
                var angle = 2f * Mathf.PI * phase;
                var tone = Mathf.Sin(angle) + 0.6f * Mathf.Sin(2.76f * angle) + 0.4f * Mathf.Sin(5.4f * angle);
                return 0.5f * tone * Mathf.Sin(Mathf.PI * progress);
            });
        }

        /// <summary>Siseo agudo. En bucle.</summary>
        public static AudioClip CreateLeakLoop()
        {
            var random = new System.Random(3);
            var smoothing = Smoothing(5000f);
            var low = 0f;
            return Create("Fuga", 1f, time =>
            {
                var noise = Noise(random);
                low += smoothing * (noise - low);
                return 0.5f * (noise - low);
            });
        }

        /// <summary>Soplido, más grave que la fuga. En bucle.</summary>
        public static AudioClip CreateExtinguisherLoop()
        {
            var random = new System.Random(4);
            var smoothing = Smoothing(900f);
            var low = 0f;
            return Create("Extintor", 1f, time =>
            {
                low += smoothing * (Noise(random) - low);
                return Mathf.Clamp(2f * low, -1f, 1f);
            });
        }

        /// <summary>Zumbido áspero. En bucle.</summary>
        public static AudioClip CreateWelderLoop()
        {
            const float Frequency = 100f;

            var random = new System.Random(5);
            return Create("Soldador", 1f, time =>
            {
                var saw = 2f * Mathf.Repeat(Frequency * time, 1f) - 1f;
                return 0.4f * saw + 0.15f * Noise(random);
            });
        }

        public static AudioClip CreateHammerBlow()
        {
            const float Duration = 0.15f;

            return Create("Martillo", Duration, time =>
            {
                var angle = 2f * Mathf.PI * time;
                var tone = Mathf.Sin(820f * angle) + 0.7f * Mathf.Sin(1390f * angle) + 0.5f * Mathf.Sin(2210f * angle);
                return 0.45f * tone * (1f - time / Duration);
            });
        }

        /// <summary>«Toc» sordo: herramienta equivocada.</summary>
        public static AudioClip CreateWrongTool() => CreateThud("Golpe tonto", 0.12f, 160f, 110f, 500f);

        /// <summary>Tres notas que suben: avería reparada.</summary>
        public static AudioClip CreateRepaired()
        {
            const float NoteTime = 0.18f;

            var notes = new[] { 392f, 523f, 659f };
            return Create("Reparada", notes.Length * NoteTime, time =>
            {
                var note = Mathf.Min((int)(time / NoteTime), notes.Length - 1);
                var progress = time / NoteTime - note;
                return Mathf.Sin(2f * Mathf.PI * notes[note] * time) * Mathf.Sin(Mathf.PI * progress);
            });
        }

        /// <summary>Gruñido grave que sube hasta la embestida. Dura lo que el aviso.</summary>
        public static AudioClip CreateSharkWarning()
        {
            const float Duration = 1.2f;
            const float LowFrequency = 45f;
            const float HighFrequency = 80f;
            const float GrowlsPerSecond = 14f;

            var phase = 0f;
            return Create("Aviso del tiburón", Duration, time =>
            {
                var progress = time / Duration;
                phase += Mathf.Lerp(LowFrequency, HighFrequency, progress) / SampleRate;

                // Los armónicos, para que se oiga también en altavoces sin graves.
                var angle = 2f * Mathf.PI * phase;
                var tone = Mathf.Sin(angle) + 0.6f * Mathf.Sin(2f * angle) + 0.4f * Mathf.Sin(3f * angle);
                var growl = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * GrowlsPerSecond * time);
                return 0.5f * tone * growl * Mathf.Sin(Mathf.PI * Mathf.Sqrt(progress));
            });
        }

        /// <summary>Seco y apagado por el agua: el morro contra un cuerpo.</summary>
        public static AudioClip CreateSharkHit() => CreateThud("Golpe del tiburón", 0.25f, 140f, 60f, 1200f);

        /// <summary>Chasquido y un soplo corto.</summary>
        public static AudioClip CreateHarpoonShot() => CreateThud("Disparo del arpón", 0.3f, 320f, 90f, 3500f);

        /// <summary>El arpón se clava.</summary>
        public static AudioClip CreateHarpoonHit() => CreateThud("Impacto del arpón", 0.15f, 220f, 120f, 1800f);

        /// <summary>Clic doble y agudo: el arpón vuelve a estar listo.</summary>
        public static AudioClip CreateHarpoonReady()
        {
            const float ClickTime = 0.07f;

            return Create("Arpón listo", 2f * ClickTime, time =>
            {
                var frequency = time < ClickTime ? 700f : 1050f;
                var progress = time % ClickTime / ClickTime;
                return 0.35f * Mathf.Sin(2f * Mathf.PI * frequency * time) * Mathf.Sin(Mathf.PI * progress);
            });
        }

        // De -1 a 1.
        static float Noise(System.Random random) => (float)random.NextDouble() * 2f - 1f;

        // De un filtro que atenúa por encima de esa frecuencia, en Hz.
        static float Smoothing(float cutoff) => 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);

        // Ruido grave sobre un tono que baja. Empieza de golpe y se apaga.
        /// <param name="cutoff">Hz. Por encima, el ruido se atenúa.</param>
        static AudioClip CreateThud(string clipName, float duration, float fromFrequency, float toFrequency, float cutoff)
        {
            const float NoiseGain = 2f;
            const float ToneGain = 0.6f;

            // Siempre el mismo ruido.
            var random = new System.Random(1);
            var smoothing = Smoothing(cutoff);
            var noise = 0f;
            var phase = 0f;
            return Create(clipName, duration, time =>
            {
                var progress = time / duration;
                noise += smoothing * (Noise(random) - noise);
                phase += Mathf.Lerp(fromFrequency, toFrequency, progress) / SampleRate;
                var fade = (1f - progress) * (1f - progress);
                return Mathf.Clamp(NoiseGain * noise + ToneGain * Mathf.Sin(2f * Mathf.PI * phase), -1f, 1f) * fade;
            });
        }

        /// <param name="sampleAt">De -1 a 1 en cada segundo del clip. Se llama en orden.</param>
        static AudioClip Create(string clipName, float duration, Func<float, float> sampleAt)
        {
            var samples = new float[(int)(SampleRate * duration)];
            for (var i = 0; i < samples.Length; i++)
            {
                samples[i] = sampleAt((float)i / SampleRate);
            }

            var clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
