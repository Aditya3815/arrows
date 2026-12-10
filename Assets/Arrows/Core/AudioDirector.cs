using System;
using System.Collections.Generic;

namespace Arrows.Core
{
    /// <summary>Injected randomness so audio is reproducible in tests.</summary>
    public interface IRandom
    {
        /// <summary>Uniform in [0, 1).</summary>
        double NextDouble();
    }

    /// <summary>Small deterministic xorshift32 generator.</summary>
    public sealed class SeededRandom : IRandom
    {
        uint _s;
        public SeededRandom(int seed) { _s = unchecked((uint)seed * 2654435761u) ^ 0x9E3779B9u; if (_s == 0) _s = 1; }
        public double NextDouble()
        {
            _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
            return (_s >> 8) / 16777216.0;
        }
    }

    public enum SoundEvent { TapAccepted, Slide, Exit, Blocked, HeartLoss, Hint, Win, UiTap }

    public enum VoiceEnd { None, Finished, Dropped, Stopped }

    /// <summary>One sounding instance. The Game layer plays clip <c>Event/Variation</c> at <c>Pitch</c>/<c>Volume</c> while <c>IsActive</c>.</summary>
    public sealed class Voice
    {
        public int Id { get; }
        public SoundEvent Event { get; }
        public int Variation { get; }
        public float Pitch { get; internal set; }
        public float Volume { get; internal set; }
        public double StartMs { get; }
        /// <summary>How long the one-shot sounds; 0 for a loop.</summary>
        public double DurationMs { get; }
        public bool IsLoop { get; }
        public bool IsActive { get; internal set; } = true;
        public VoiceEnd EndReason { get; internal set; } = VoiceEnd.None;

        internal Voice(int id, SoundEvent e, int variation, float pitch, float volume, double startMs, double durationMs, bool loop)
        {
            Id = id; Event = e; Variation = variation; Pitch = pitch; Volume = volume;
            StartMs = startMs; DurationMs = durationMs; IsLoop = loop;
        }
    }

    /// <summary>Starting guesses, to be tuned by ear on a device. No clips exist yet, so durations are placeholders for pool bookkeeping.</summary>
    [Serializable]
    public sealed class AudioTuning
    {
        public int MaxVoices = 8;
        /// <summary>Pitch is 1 +/- this fraction (random per play).</summary>
        public float PitchJitter = 0.03f;

        public float FrictionMaxSpeedCellsPerSec = 20f;
        public float FrictionVolumeMin = 0.15f, FrictionVolumeMax = 0.8f;
        public float FrictionPitchMin = 0.85f, FrictionPitchMax = 1.35f;
        /// <summary>At or below this speed the friction loop is off.</summary>
        public float FrictionStopSpeed = 0.01f;

        public double DurationMs(SoundEvent e)
        {
            switch (e)
            {
                case SoundEvent.TapAccepted: return 120;
                case SoundEvent.Slide: return 400;
                case SoundEvent.Exit: return 300;
                case SoundEvent.Blocked: return 350;
                case SoundEvent.HeartLoss: return 600;
                case SoundEvent.Hint: return 800;
                case SoundEvent.Win: return 1200;
                default: return 100;       // UiTap
            }
        }
    }

    /// <summary>
    /// Decides what sounds when; owns no clips. Round-robin variation per event, +/-3 % seeded pitch, a pool of at most
    /// <see cref="AudioTuning.MaxVoices"/> voices (oldest one-shot dropped when full; a loop only if nothing else is left) and one speed-driven friction loop for sliding.
    /// Times are the caller's clock in ms and must not go backwards.
    /// </summary>
    public sealed class AudioDirector
    {
        static readonly int[] Variations = { 4, 3, 4, 4, 3, 3, 3, 4 };      // indexed by SoundEvent

        readonly IRandom _rng;
        readonly AudioTuning _tuning;
        readonly int[] _next = new int[Variations.Length];
        readonly List<Voice> _active = new List<Voice>();
        Voice _friction;
        int _nextId = 1;

        /// <summary>Raised once per voice when it finishes, is dropped or is stopped.</summary>
        public event Action<Voice> VoiceStopped;

        public AudioDirector(IRandom rng, AudioTuning tuning = null)
        {
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _tuning = tuning ?? new AudioTuning();
        }

        public static int VariationCount(SoundEvent e) => Variations[(int)e];

        public IReadOnlyList<Voice> Active(double nowMs) { Purge(nowMs); return _active; }
        public int ActiveCount(double nowMs) { Purge(nowMs); return _active.Count; }

        public Voice Play(SoundEvent e, double nowMs, float volume = 1f)
        {
            Purge(nowMs);
            MakeRoom();

            int i = (int)e;
            int variation = _next[i];
            _next[i] = (variation + 1) % Variations[i];
            float pitch = 1f + (float)((_rng.NextDouble() * 2.0 - 1.0) * _tuning.PitchJitter);
            var v = new Voice(_nextId++, e, variation, pitch, volume, nowMs, _tuning.DurationMs(e), false);
            _active.Add(v);
            return v;
        }

        /// <summary>
        /// Call every frame a cable moves with its current speed (cells/s); 0 when nothing slides. Keeps a single loop voice whose
        /// volume and pitch follow speed linearly (clamped to the tuned range). Returns the loop, or null when silent.
        /// </summary>
        public Voice UpdateFriction(double nowMs, float speedCellsPerSec)
        {
            Purge(nowMs);
            if (speedCellsPerSec <= _tuning.FrictionStopSpeed)
            {
                if (_friction != null && _friction.IsActive) End(_friction, VoiceEnd.Stopped);
                _friction = null;
                return null;
            }
            if (_friction == null || !_friction.IsActive)
            {
                MakeRoom();
                _friction = new Voice(_nextId++, SoundEvent.Slide, 0, 1f, 0f, nowMs, 0, true);
                _active.Add(_friction);
            }
            float n = Math.Min(1f, Math.Max(0f, speedCellsPerSec / _tuning.FrictionMaxSpeedCellsPerSec));
            _friction.Volume = _tuning.FrictionVolumeMin + (_tuning.FrictionVolumeMax - _tuning.FrictionVolumeMin) * n;
            _friction.Pitch = _tuning.FrictionPitchMin + (_tuning.FrictionPitchMax - _tuning.FrictionPitchMin) * n;
            return _friction;
        }

        /// <summary>
        /// Maps engine events to sounds: Slide (an accepted tap) -> TapAccepted + Slide, Blocked -> Blocked, Heart -> HeartLoss,
        /// Win -> one Win voice. Fail adds nothing (the heart loss already sounded). Returns the voices started.
        /// </summary>
        public IReadOnlyList<Voice> Handle(IEnumerable<GameEvent> events, double nowMs)
        {
            var started = new List<Voice>();
            foreach (var ev in events)
            {
                switch (ev.Kind)
                {
                    case EventKind.Slide: started.Add(Play(SoundEvent.TapAccepted, nowMs)); started.Add(Play(SoundEvent.Slide, nowMs)); break;
                    case EventKind.Blocked: started.Add(Play(SoundEvent.Blocked, nowMs)); break;
                    case EventKind.Heart: started.Add(Play(SoundEvent.HeartLoss, nowMs)); break;
                    case EventKind.Win: started.Add(Play(SoundEvent.Win, nowMs)); break;
                }
            }
            return started;
        }

        // Steal the oldest one-shot; a loop only goes when nothing but loops are left.
        void MakeRoom()
        {
            while (_active.Count >= _tuning.MaxVoices)
            {
                Voice victim = _active[0];
                foreach (var v in _active) if (!v.IsLoop) { victim = v; break; }
                End(victim, VoiceEnd.Dropped);
            }
        }

        void Purge(double nowMs)
        {
            for (int i = 0; i < _active.Count; )
            {
                var v = _active[i];
                if (!v.IsLoop && nowMs >= v.StartMs + v.DurationMs) End(v, VoiceEnd.Finished);
                else i++;
            }
        }

        void End(Voice v, VoiceEnd reason)
        {
            _active.Remove(v);
            v.IsActive = false;
            v.EndReason = reason;
            VoiceStopped?.Invoke(v);
        }
    }
}
