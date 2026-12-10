using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>Plays what <see cref="AudioDirector"/> decides: one AudioSource per voice slot, clips from <see cref="PlaceholderSynth"/>. Sound off = listener volume 0.</summary>
    public sealed class AudioPlayer
    {
        const int Slots = 8;
        readonly AudioSource[] _src = new AudioSource[Slots];
        readonly Voice[] _voice = new Voice[Slots];
        readonly AudioClip[][] _clips;
        readonly AudioClip _friction;
        readonly AudioDirector _director;

        public AudioPlayer(Transform parent, AudioDirector director)
        {
            _director = director;
            _clips = PlaceholderSynth.BuildAll(out _friction);
            var root = new GameObject("Audio");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < Slots; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(root.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0f;
                _src[i] = s;
            }
            director.VoiceStopped += OnStopped;
            ApplySettings();
        }

        public void ApplySettings() { AudioListener.volume = GameSettings.Sound ? 1f : 0f; }

        /// <summary>Starts sounding a voice the director just created (or the friction loop the first time it appears).</summary>
        public void Begin(Voice v)
        {
            if (v == null || !v.IsActive) return;
            for (int i = 0; i < Slots; i++) if (_voice[i] == v) return;
            int slot = -1;
            for (int i = 0; i < Slots; i++) if (_voice[i] == null || !_voice[i].IsActive) { slot = i; break; }
            if (slot < 0) return;
            _voice[slot] = v;
            var s = _src[slot];
            s.Stop();
            s.clip = v.IsLoop ? _friction : _clips[(int)v.Event][v.Variation];
            s.loop = v.IsLoop; s.volume = v.Volume; s.pitch = v.Pitch;
            s.Play();
        }

        public void Begin(System.Collections.Generic.IReadOnlyList<Voice> voices) { for (int i = 0; i < voices.Count; i++) Begin(voices[i]); }

        void OnStopped(Voice v)
        {
            for (int i = 0; i < Slots; i++)
                if (_voice[i] == v) { if (v.EndReason != VoiceEnd.Finished) _src[i].Stop(); _voice[i] = null; }
        }

        /// <summary>Per frame: loop voices follow the director's volume and pitch.</summary>
        public void Update()
        {
            for (int i = 0; i < Slots; i++)
            {
                var v = _voice[i];
                if (v != null && v.IsLoop && v.IsActive) { _src[i].volume = v.Volume; _src[i].pitch = v.Pitch; }
            }
        }
    }
}
