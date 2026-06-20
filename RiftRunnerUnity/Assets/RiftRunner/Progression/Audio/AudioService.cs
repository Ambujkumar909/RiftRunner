// ============================================================================
// RiftRunner — Progression / Audio / AudioService.cs
// Audio facade. Two AudioSources (music + sfx). Maps Constants.Sfx* ids to clips.
// Morphs the music pitch / low-pass cutoff per dimension. Never throws on missing
// clips. Owner: Dev 4 (Progression/Audio). Namespace: RiftRunner.Audio.
// ============================================================================
using System;
using System.Collections.Generic;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Audio
{
    public sealed class AudioService : MonoBehaviour, IAudioService
    {
        [Serializable]
        public struct SfxEntry
        {
            public string Id;
            public AudioClip Clip;
        }

        [Header("Sources")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("Clips")]
        [SerializeField] private AudioClip musicClip;
        [SerializeField] private List<SfxEntry> sfxClips = new List<SfxEntry>();

        [Header("Dimension morph")]
        [Tooltip("Music pitch in the bright Lumen dimension.")]
        [SerializeField] private float lumenPitch = 1.0f;
        [Tooltip("Music pitch in the dark Umbra dimension (lower = darker).")]
        [SerializeField] private float umbraPitch = 0.85f;
        [Tooltip("Low-pass cutoff (Hz) in Lumen — bright/open.")]
        [SerializeField] private float lumenCutoff = 22000f;
        [Tooltip("Low-pass cutoff (Hz) in Umbra — muffled/shadowed.")]
        [SerializeField] private float umbraCutoff = 1200f;

        private readonly Dictionary<string, AudioClip> _sfxLookup = new Dictionary<string, AudioClip>();
        private AudioLowPassFilter _musicLowPass;

        private float _masterVolume = 0.8f;
        private bool _initialVolumeApplied;

        public float MasterVolume
        {
            get => _masterVolume;
            set
            {
                _masterVolume = Mathf.Clamp01(value);
                AudioListener.volume = _masterVolume;
            }
        }

        private bool _subscribed;

        private void Awake()
        {
            BuildLookup();
            if (musicSource != null)
                _musicLowPass = musicSource.GetComponent<AudioLowPassFilter>();
        }

        private void OnEnable()
        {
            if (_subscribed) return; // never double-subscribe
            var bus = Game.Bus;
            if (bus == null) return;
            bus.Subscribe<DimensionChangedEvent>(OnDimensionChanged);
            bus.Subscribe<JumpedEvent>(OnJumped);
            bus.Subscribe<SlidEvent>(OnSlid);
            bus.Subscribe<ObstacleDodgedEvent>(OnObstacleDodged);
            _subscribed = true;
        }

        private void OnDisable()
        {
            if (!_subscribed) return;
            var bus = Game.Bus;
            if (bus != null)
            {
                bus.Unsubscribe<DimensionChangedEvent>(OnDimensionChanged);
                bus.Unsubscribe<JumpedEvent>(OnJumped);
                bus.Unsubscribe<SlidEvent>(OnSlid);
                bus.Unsubscribe<ObstacleDodgedEvent>(OnObstacleDodged);
            }
            _subscribed = false;
        }

        private void OnDimensionChanged(DimensionChangedEvent e)
        {
            SetDimension(e.To);
            PlaySfx(Constants.SfxRift);
        }

        private void OnJumped(JumpedEvent e) => PlaySfx(Constants.SfxJump);
        private void OnSlid(SlidEvent e) => PlaySfx(Constants.SfxSlide);
        private void OnObstacleDodged(ObstacleDodgedEvent e) => PlaySfx(Constants.SfxDodge);

        private void BuildLookup()
        {
            _sfxLookup.Clear();
            if (sfxClips == null) return;
            foreach (var e in sfxClips)
            {
                if (string.IsNullOrEmpty(e.Id) || e.Clip == null) continue;
                _sfxLookup[e.Id] = e.Clip;
            }
        }

        private void EnsureInitialVolume()
        {
            if (_initialVolumeApplied) return;
            _initialVolumeApplied = true;

            // Read initial master volume from the save profile, lazily.
            var save = Game.Get<ISaveService>();
            if (save != null && save.Data != null)
                MasterVolume = save.Data.MasterVolume;
            else
                MasterVolume = _masterVolume;
        }

        public void PlaySfx(string id)
        {
            if (sfxSource == null || string.IsNullOrEmpty(id)) return;
            EnsureInitialVolume();
            if (_sfxLookup.TryGetValue(id, out var clip) && clip != null)
                sfxSource.PlayOneShot(clip);
            // Missing mapping is a silent no-op by design.
        }

        public void StartMusic()
        {
            if (musicSource == null) return;
            EnsureInitialVolume();
            if (musicClip != null) musicSource.clip = musicClip;
            if (musicSource.clip == null) return;
            musicSource.loop = true;
            if (!musicSource.isPlaying) musicSource.Play();
        }

        public void StopMusic()
        {
            if (musicSource == null) return;
            if (musicSource.isPlaying) musicSource.Stop();
        }

        public void SetDimension(Dimension dim)
        {
            if (musicSource == null) return;

            bool umbra = dim == Dimension.Umbra;
            musicSource.pitch = umbra ? umbraPitch : lumenPitch;

            if (_musicLowPass != null)
                _musicLowPass.cutoffFrequency = umbra ? umbraCutoff : lumenCutoff;
        }
    }
}
