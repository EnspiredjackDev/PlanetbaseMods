using HarmonyLib;
using Planetbase;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(AudioSourceExtensions), "setVolume")]
    internal static class EffectGain
    {
        internal sealed class Gain
        {
            internal float Value;
        }

        internal static readonly ConditionalWeakTable<AudioSource, Gain> Sources =
            new ConditionalWeakTable<AudioSource, Gain>();

        // Let the game roll its normal random gain even for sounds started muted.
        // This runs before Play(), so the unscaled volume is never heard.
        private static void Prefix(SoundDefinition definition, ref float overallVolume, out float __state)
        {
            __state = overallVolume;
            if (!(definition is MusicDefinition)) overallVolume = 1f;
        }

        private static void Postfix(AudioSource audioSource, SoundDefinition definition, float __state)
        {
            if (definition is MusicDefinition)
            {
                Sources.Remove(audioSource);
                return;
            }
            var gain = Sources.GetOrCreateValue(audioSource);
            gain.Value = audioSource.volume;
            audioSource.volume = gain.Value * __state;
        }
    }

    [HarmonyPatch(typeof(AudioPlayer), "setSfxVolume")]
    internal static class LiveSfxVolume
    {
        private static void Prefix(float ___mSfxVolume, out float __state)
        {
            __state = ___mSfxVolume;
        }

        private static void Postfix(float sfxVolume, float __state)
        {
            if (sfxVolume == __state) return;
            // Ships and meteor effects have their own sources outside AudioPlayer's pool.
            foreach (var source in Object.FindObjectsOfType<AudioSource>())
            {
                EffectGain.Gain gain;
                if (!source.isPlaying || !EffectGain.Sources.TryGetValue(source, out gain)) continue;
                // Keep any fade or environmental attenuation through mute and unmute.
                if (__state > 0f) gain.Value = source.volume / __state;
                source.volume = gain.Value * sfxVolume;
            }
            if (GameManager.getInstance().getGameState() is GameStateGame)
                EnvironmentManager.getInstance().updateRainVolume();
        }
    }
}
