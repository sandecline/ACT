using UnityEngine;

namespace UnityARPG.Combat
{
    internal enum ContactCue { Swing, Cut, Guard, Parry, Counter, GuardBreak, PostureBreak, Slam, HeavyCut, Hurt }

    // 用短促噪声、冲击及非谐共振合成打击声。随机源独立，不影响首领选招。
    internal static class CombatSounds
    {
        private static readonly AudioClip[] Clips = new AudioClip[(int)ContactCue.Hurt + 1];

        internal static AudioClip Get(ContactCue cue)
        {
            var index = (int)cue;
            if (Clips[index] != null) return Clips[index];
            (float duration, float resonance, float body, float noise) = cue switch
            {
                ContactCue.Swing => (0.15f, 0f, 0f, 0.7f),
                ContactCue.Cut => (0.21f, 810f, 0.68f, 0.86f),
                ContactCue.HeavyCut => (0.31f, 460f, 0.78f, 0.91f),
                ContactCue.Hurt => (0.27f, 238f, 0.8f, 0.79f),
                ContactCue.Guard => (0.23f, 760f, 0.3f, 0.44f),
                ContactCue.Parry => (0.44f, 1480f, 0.2f, 0.55f),
                ContactCue.Counter => (0.49f, 1920f, 0.35f, 0.42f),
                ContactCue.GuardBreak => (0.31f, 375f, 0.49f, 0.9f),
                ContactCue.PostureBreak => (0.47f, 480f, 0.68f, 0.82f),
                _ => (0.32f, 0f, 0.74f, 0.56f)
            };
            const int rate = 24000;
            var samples = new float[Mathf.CeilToInt(rate * duration)];
            var random = new System.Random(901 + index);
            var filtered = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var time = (float)i / rate;
                var phase = time * Mathf.PI * 2;
                var t = time / duration;
                var white = (float)random.NextDouble() * 2 - 1;
                filtered += (white - filtered) * 0.27f;
                var envelope = Mathf.Clamp01(time * 1400) * (1 - t);
                if (cue == ContactCue.Swing)
                {
                    samples[i] = filtered * Mathf.Sin(Mathf.PI * t) * envelope * noise;
                    continue;
                }
                var weight = cue is ContactCue.Hurt or ContactCue.HeavyCut or ContactCue.Slam;
                var hit = body * Mathf.Sin(phase * (weight ? 93 - 34 * t : 122 - 49 * t)) * Mathf.Exp((weight ? -6 : -10) * t);
                var scrape = noise * (white - filtered * 0.7f) * Mathf.Exp(-22 * t);
                if (cue is ContactCue.Cut or ContactCue.HeavyCut or ContactCue.Hurt)
                    scrape += filtered * 0.72f * Mathf.Exp(-9 * t);
                var ring = resonance > 0
                    ? (Mathf.Sin(phase * resonance) + 0.46f * Mathf.Sin(phase * resonance * 1.725f)
                        + 0.26f * Mathf.Sin(phase * resonance * 2.62f)) * Mathf.Exp(-4.8f * t) : 0;
                // 低频下坠与略迟到的撞击分开，给薄扬声器保留能听清的中频瞬态。
                if (cue is ContactCue.Cut or ContactCue.HeavyCut)
                {
                    var tail = Mathf.Max(0, time - 0.014f);
                    hit += 0.37f * Mathf.Sin(2 * Mathf.PI * tail * (weight ? 186 : 242)) * Mathf.Exp(-28 * tail);
                    scrape += 0.23f * filtered * Mathf.Exp(-32 * tail);
                    ring *= 0.64f;
                }
                samples[i] = Mathf.Clamp((hit + scrape + ring * 0.3f) * envelope, -1, 1);
            }
            var clip = AudioClip.Create("Combat" + cue, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return Clips[index] = clip;
        }
    }
}
