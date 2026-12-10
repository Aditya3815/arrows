using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class AudioDirectorTests
    {
        sealed class FakeRandom : IRandom
        {
            public double Value; public int Calls;
            public double NextDouble() { Calls++; return Value; }
        }

        static readonly SoundEvent[] All =
        {
            SoundEvent.TapAccepted, SoundEvent.Slide, SoundEvent.Exit, SoundEvent.Blocked,
            SoundEvent.HeartLoss, SoundEvent.Hint, SoundEvent.Win, SoundEvent.UiTap,
        };

        static AudioDirector Make(double r = 0.5) => new AudioDirector(new FakeRandom { Value = r });

        // ---------- variations ----------

        [Test]
        public void Every_event_has_three_or_four_variations()
        {
            foreach (var e in All)
            {
                int n = AudioDirector.VariationCount(e);
                Assert.That(n, Is.InRange(3, 4), e.ToString());
            }
        }

        [Test]
        public void Variations_go_round_robin_per_event_independently()
        {
            var d = Make();
            foreach (var e in All)
            {
                int n = AudioDirector.VariationCount(e);
                for (int i = 0; i < n * 2 + 1; i++)
                {
                    var v = d.Play(e, i * 1000.0);          // spaced out so the pool never fills
                    Assert.AreEqual(i % n, v.Variation, e + " play " + i);
                    Assert.AreEqual(e, v.Event);
                }
            }
        }

        [Test]
        public void One_events_cycle_does_not_move_another_events_cycle()
        {
            var d = Make();
            d.Play(SoundEvent.Blocked, 0); d.Play(SoundEvent.Blocked, 1); d.Play(SoundEvent.Blocked, 2);
            Assert.AreEqual(0, d.Play(SoundEvent.UiTap, 3).Variation);
        }

        // ---------- pitch ----------

        [Test]
        public void Pitch_is_one_plus_or_minus_three_percent_from_the_injected_random()
        {
            var rng = new FakeRandom();
            var d = new AudioDirector(rng);
            rng.Value = 0.0; Assert.AreEqual(0.97f, d.Play(SoundEvent.UiTap, 0).Pitch, 1e-6f);
            rng.Value = 0.5; Assert.AreEqual(1.00f, d.Play(SoundEvent.UiTap, 1000).Pitch, 1e-6f);
            rng.Value = 0.999999; Assert.AreEqual(1.03f, d.Play(SoundEvent.UiTap, 2000).Pitch, 1e-4f);
        }

        [Test]
        public void Each_play_consumes_exactly_one_random_number()
        {
            var rng = new FakeRandom { Value = 0.3 };
            var d = new AudioDirector(rng);
            d.Play(SoundEvent.Hint, 0); d.Play(SoundEvent.Hint, 1000);
            Assert.AreEqual(2, rng.Calls);
        }

        [Test]
        public void Seeded_random_stays_inside_the_band_spreads_across_it_and_repeats_with_the_same_seed()
        {
            var a = new AudioDirector(new SeededRandom(1234));
            var b = new AudioDirector(new SeededRandom(1234));
            var c = new AudioDirector(new SeededRandom(99));
            float min = 9, max = 0; bool differs = false;
            for (int i = 0; i < 2000; i++)
            {
                float pa = a.Play(SoundEvent.TapAccepted, i * 1000.0).Pitch;
                float pb = b.Play(SoundEvent.TapAccepted, i * 1000.0).Pitch;
                float pc = c.Play(SoundEvent.TapAccepted, i * 1000.0).Pitch;
                Assert.AreEqual(pa, pb);
                if (pa != pc) differs = true;
                Assert.That(pa, Is.InRange(0.97f, 1.03f));
                min = Math.Min(min, pa); max = Math.Max(max, pa);
            }
            Assert.Less(min, 0.975f); Assert.Greater(max, 1.025f);
            Assert.IsTrue(differs, "a different seed gives a different sequence");
        }

        // ---------- voice pool ----------

        [Test]
        public void At_most_eight_voices_and_the_oldest_is_dropped_when_full()
        {
            var d = Make();
            var stopped = new List<Voice>();
            d.VoiceStopped += stopped.Add;
            var voices = new List<Voice>();
            for (int i = 0; i < 10; i++) voices.Add(d.Play(SoundEvent.Win, i));   // Win lasts ~1 s, all still sounding

            Assert.AreEqual(8, d.ActiveCount(10));
            Assert.IsFalse(voices[0].IsActive); Assert.IsFalse(voices[1].IsActive);
            Assert.AreEqual(VoiceEnd.Dropped, voices[0].EndReason);
            for (int i = 2; i < 10; i++) Assert.IsTrue(voices[i].IsActive, "voice " + i);
            CollectionAssert.AreEqual(new[] { voices[0], voices[1] }, stopped, "the drops were announced, oldest first");
            Assert.AreEqual(8, d.Active(10).Count);
            Assert.AreSame(voices[2], d.Active(10)[0], "listed oldest first");
        }

        [Test]
        public void Voices_that_finished_free_their_slot_without_a_drop()
        {
            var d = Make();
            var stopped = new List<Voice>();
            d.VoiceStopped += stopped.Add;
            var first = new List<Voice>();
            for (int i = 0; i < 8; i++) first.Add(d.Play(SoundEvent.UiTap, 0));
            Assert.AreEqual(8, d.ActiveCount(1));
            var late = d.Play(SoundEvent.UiTap, 5000);            // UiTap is long over by now
            Assert.AreEqual(1, d.ActiveCount(5000));
            Assert.IsTrue(late.IsActive);
            foreach (var v in first) { Assert.IsFalse(v.IsActive); Assert.AreEqual(VoiceEnd.Finished, v.EndReason); }
            Assert.AreEqual(8, stopped.Count, "each finished voice is announced once");
        }

        // ---------- friction loop ----------

        [Test]
        public void Friction_loop_is_silent_at_rest_and_one_voice_while_moving()
        {
            var d = Make();
            Assert.IsNull(d.UpdateFriction(0, 0f));
            Assert.AreEqual(0, d.ActiveCount(0));
            var loop = d.UpdateFriction(10, 10f);
            Assert.IsNotNull(loop);
            Assert.IsTrue(loop.IsLoop);
            Assert.AreEqual(SoundEvent.Slide, loop.Event);
            Assert.AreSame(loop, d.UpdateFriction(20, 12f), "same loop voice keeps playing");
            d.UpdateFriction(30, 14f);
            Assert.AreEqual(1, d.ActiveCount(30));
            Assert.IsTrue(loop.IsActive, "a loop has no end time of its own");
            Assert.IsTrue(d.ActiveCount(1_000_000) == 1 && loop.IsActive);
        }

        [Test]
        public void Friction_volume_and_pitch_follow_speed_linearly_and_clamp()
        {
            var t = new AudioTuning();                                   // speed range 0..MaxSpeedCellsPerSec
            var d = new AudioDirector(new FakeRandom { Value = 0.5 }, t);
            var loop = d.UpdateFriction(0, t.FrictionMaxSpeedCellsPerSec / 2);
            Assert.AreEqual((t.FrictionVolumeMin + t.FrictionVolumeMax) / 2, loop.Volume, 1e-6f);
            Assert.AreEqual((t.FrictionPitchMin + t.FrictionPitchMax) / 2, loop.Pitch, 1e-6f);

            d.UpdateFriction(10, t.FrictionMaxSpeedCellsPerSec);
            Assert.AreEqual(t.FrictionVolumeMax, loop.Volume, 1e-6f);
            Assert.AreEqual(t.FrictionPitchMax, loop.Pitch, 1e-6f);
            d.UpdateFriction(20, t.FrictionMaxSpeedCellsPerSec * 3);     // above the range
            Assert.AreEqual(t.FrictionVolumeMax, loop.Volume, 1e-6f);
            Assert.AreEqual(t.FrictionPitchMax, loop.Pitch, 1e-6f);

            float lastV = -1, lastP = -1;
            for (float s = 0.5f; s <= 20f; s += 0.5f)
            {
                d.UpdateFriction(30, s);
                Assert.GreaterOrEqual(loop.Volume, lastV); Assert.GreaterOrEqual(loop.Pitch, lastP);
                lastV = loop.Volume; lastP = loop.Pitch;
            }
            Assert.Greater(t.FrictionVolumeMin, 0f, "slow sliding is still audible");
        }

        [Test]
        public void Friction_loop_stops_when_the_cable_stops_and_starts_a_new_voice_next_time()
        {
            var d = Make();
            var stopped = new List<Voice>();
            d.VoiceStopped += stopped.Add;
            var first = d.UpdateFriction(0, 8f);
            Assert.IsNull(d.UpdateFriction(100, 0f));
            Assert.IsFalse(first.IsActive);
            Assert.AreEqual(VoiceEnd.Stopped, first.EndReason);
            CollectionAssert.AreEqual(new[] { first }, stopped);
            var second = d.UpdateFriction(200, 8f);
            Assert.AreNotSame(first, second);
            Assert.IsTrue(second.IsActive);
        }

        [Test]
        public void Filling_the_pool_with_short_sounds_steals_the_oldest_one_shot_and_the_friction_loop_survives()
        {
            var d = Make();
            var loop = d.UpdateFriction(0, 8f);                          // the loop is the oldest voice
            var shots = new List<Voice>();
            for (int i = 0; i < 8; i++) shots.Add(d.Play(SoundEvent.UiTap, 1 + i * 5));   // 8 short sounds, all still sounding at t=45

            Assert.IsTrue(loop.IsActive, "the loop is never stolen while a one-shot can be");
            Assert.AreEqual(8, d.ActiveCount(45));
            Assert.IsFalse(shots[0].IsActive, "the oldest one-shot went instead");
            Assert.AreEqual(VoiceEnd.Dropped, shots[0].EndReason);
            for (int i = 1; i < 8; i++) Assert.IsTrue(shots[i].IsActive, "shot " + i);
            Assert.AreSame(loop, d.UpdateFriction(46, 9f), "and it keeps being the same loop voice");
        }

        [Test]
        public void The_friction_loop_is_only_stolen_when_nothing_but_loops_are_left()
        {
            var d = new AudioDirector(new FakeRandom { Value = 0.5 }, new AudioTuning { MaxVoices = 1 });
            var loop = d.UpdateFriction(0, 8f);
            var shot = d.Play(SoundEvent.UiTap, 1);
            Assert.IsFalse(loop.IsActive);
            Assert.AreEqual(VoiceEnd.Dropped, loop.EndReason);
            Assert.IsTrue(shot.IsActive);
        }

        // ---------- mapping from engine events ----------

        [Test]
        public void An_accepted_tap_plays_tap_accepted_then_slide()
        {
            var d = Make();
            var started = d.Handle(new[] { GameEvent.Slide(3) }, 0);
            CollectionAssert.AreEqual(new[] { SoundEvent.TapAccepted, SoundEvent.Slide }, Events(started));
        }

        [Test]
        public void A_blocked_tap_plays_blocked_then_heart_loss_and_a_fail_adds_nothing()
        {
            var d = Make();
            var started = d.Handle(new[] { GameEvent.Blocked(0, new[] { 1 }, 2), GameEvent.Heart(2), GameEvent.Fail("hearts") }, 0);
            CollectionAssert.AreEqual(new[] { SoundEvent.Blocked, SoundEvent.HeartLoss }, Events(started));
        }

        [Test]
        public void Win_is_one_single_voice_not_a_fanfare()
        {
            var d = Make();
            var started = d.Handle(new[] { GameEvent.Slide(5), GameEvent.Win() }, 0);
            int wins = 0; foreach (var v in started) if (v.Event == SoundEvent.Win) wins++;
            Assert.AreEqual(1, wins);

            var d2 = Make();
            var win = d2.Play(SoundEvent.Win, 0);
            Assert.AreEqual(1, d2.ActiveCount(0), "no layers or follow-up notes were queued");
            Assert.IsFalse(win.IsLoop);
            Assert.Greater(win.DurationMs, 0);
            Assert.AreEqual(0, d2.ActiveCount(win.DurationMs + 1), "it resolves and ends by itself");
        }

        [Test]
        public void Exit_hint_and_ui_tap_are_played_directly()
        {
            var d = Make();
            Assert.AreEqual(SoundEvent.Exit, d.Play(SoundEvent.Exit, 0).Event);
            Assert.AreEqual(SoundEvent.Hint, d.Play(SoundEvent.Hint, 1).Event);
            Assert.AreEqual(SoundEvent.UiTap, d.Play(SoundEvent.UiTap, 2).Event);
        }

        static List<SoundEvent> Events(IReadOnlyList<Voice> voices)
        {
            var l = new List<SoundEvent>(); foreach (var v in voices) l.Add(v.Event); return l;
        }
    }
}
