using System;
using System.Collections.Generic;
using UnityEngine;

namespace Meowzooka
{
    [Serializable]
    public struct SoundEntry
    {
        public int key;
        public AudioClip draw, fire;
    }

    [Serializable]
    public struct IconEntry
    {
        public int id;
        public Sprite sprite;
    }

    public sealed class ImageManager
    {
        readonly Dictionary<int, Sprite> icons = new Dictionary<int, Sprite>();
        public ImageManager(IconEntry[] entries)
        {
            foreach (var entry in entries) icons.Add(entry.id, entry.sprite);
        }
        public Sprite Get(int id) => icons.TryGetValue(id, out var sprite) ? sprite : null;
    }

    public sealed class SoundManager : IDisposable
    {
        sealed class Voice
        {
            public AudioSource source;
            public double available;
        }

        readonly List<Voice> pool = new List<Voice>();
        readonly Dictionary<int, SoundEntry> sounds = new Dictionary<int, SoundEntry>();
        readonly List<AudioClip> generated = new List<AudioClip>();
        readonly GameObject owner;

        public SoundManager(GameObject owner, SoundEntry[] entries)
        {
            this.owner = owner;
            foreach (var entry in entries) sounds.Add(entry.key, entry);
        }

        public void Prepare(Fighter fighter)
        {
            foreach (var card in fighter.Cards)
            {
                int key = card.SoundKey(fighter.Bazooka);
                if (!sounds.TryGetValue(key, out var entry))
                    sounds.TryGetValue(fighter.Bazooka * 1000 + (int)card.Type, out entry);
                if (!entry.draw) entry.draw = Tone(key, false);
                if (!entry.fire) entry.fire = Tone(key, true);
                sounds[key] = entry;
                entry.draw.LoadAudioData();
                entry.fire.LoadAudioData();
            }
        }

        public bool Ready()
        {
            foreach (var pair in sounds.Values)
                foreach (var clip in new[] { pair.draw, pair.fire })
                {
                    if (!clip) continue;
                    if (clip.loadState == AudioDataLoadState.Failed)
                        throw new InvalidOperationException(clip.name);
                    if (clip.loadState == AudioDataLoadState.Loading) return false;
                }
            return true;
        }

        AudioClip Tone(int key, bool fire)
        {
            const int rate = 24000;
            var samples = new float[fire ? 2160 : 960];
            float frequency = (fire ? 150 : 620) + key % 1000 % 12 * 35 + key / 1000 % 4 * 60;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / samples.Length;
                samples[i] = 0.22f * Mathf.Sin(2 * Mathf.PI * frequency * i / rate) * (1 - t) * (1 - t);
            }
            var clip = AudioClip.Create("Alpha " + key, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            generated.Add(clip);
            return clip;
        }

        public void Schedule(TurnPlan plan)
        {
            for (int i = 0; i < plan.Cards.Count; ++i)
            {
                var cmd = new CardCommand(plan, i);
                var entry = sounds[cmd.Card.SoundKey(plan.Actor.Stats.Bazooka)];
                Play(entry.draw, cmd.DrawTime);
                Play(entry.fire, cmd.FireTime);
            }
        }

        void Play(AudioClip clip, double time)
        {
            double now = AudioSettings.dspTime;
            if (time + clip.length < now) return;
            var voice = pool.Find(v => v.available <= now && !v.source.isPlaying);
            if (voice == null)
            {
                voice = new Voice { source = owner.AddComponent<AudioSource>() };
                voice.source.playOnAwake = false;
                pool.Add(voice);
            }
            voice.source.clip = clip;
            voice.available = Math.Max(time, now) + clip.length;
            if (time <= now) voice.source.Play();
            else voice.source.PlayScheduled(time);
        }

        public void Dispose()
        {
            foreach (var voice in pool)
            {
                voice.source.Stop();
                UnityEngine.Object.Destroy(voice.source);
            }
            foreach (var clip in generated) UnityEngine.Object.Destroy(clip);
        }
    }
}
