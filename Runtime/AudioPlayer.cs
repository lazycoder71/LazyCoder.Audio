using System;
using DG.Tweening;
using DG.Tweening.Core;
using UnityEngine;

namespace LazyCoder.Audio
{
    /// <summary>
    /// Represents an active audio playback instance with fluent API for control.
    /// Once stopped the handle stays safe to call: every method does nothing.
    /// </summary>
    public class AudioPlayer : IDisposable
    {
        /// <summary>
        /// Returned by <see cref="AudioManager.Play"/> when nothing was played (no clip, or skipped by the config's
        /// limits), so a fluent chain after Play needs no null check.
        /// </summary>
        public static readonly AudioPlayer None = new();

        private bool _isDisposed;

        // Bind target tracking
        private bool _isBinding;
        private Transform _bindTarget;

        // Internal volume (0-1), independent of config/global volume
        private float _volume = 1.0f;

        private Tween _fadeTween;
        private DOGetter<float> _volumeGetter;
        private DOSetter<float> _volumeSetter;

        // Slot in AudioManager's active list, and play sequence number for "oldest instance" checks
        internal int Index = -1;
        internal long PlayOrder;

        public AudioConfig Config { get; private set; }

        public AudioSource Source { get; private set; }

        public float PlayTime { get; private set; }

        public bool IsPaused { get; private set; }

        /// <summary>
        /// False once stopped, and for <see cref="None"/>.
        /// </summary>
        public bool IsValid => !_isDisposed;

        private AudioPlayer()
        {
            _isDisposed = true;
        }

        public AudioPlayer(AudioSource source, AudioConfig config, bool isLoop)
            : this(source, config, config.GetClip(), isLoop)
        {
        }

        internal AudioPlayer(AudioSource source, AudioConfig config, AudioClip clip, bool isLoop)
        {
            Source = source;
            Config = config;

            // Pooled sources are shared, so everything a previous user may have changed through Source is set again
            Source.clip = clip;
            Source.time = 0f;
            Source.loop = isLoop || config.Loop;
            Source.mute = false;
            Source.priority = 128;
            Source.panStereo = 0f;
            Source.outputAudioMixerGroup = null;
            Source.ignoreListenerPause = false;
            Source.spatialBlend = config.Is3D ? 1.0f : 0f;
            Source.rolloffMode = config.RolloffMode;
            Source.dopplerLevel = config.DopplerLevel;
            Source.spread = 0f;
            Source.minDistance = config.Distance.x;
            Source.maxDistance = config.Distance.y;
            Source.pitch = config.GetPitch();

            PlayTime = Time.time;

            UpdateVolume();

            Source.Play();

            AudioManager.Register(this);
        }

        /// <summary>
        /// Set the world position of the audio source.
        /// </summary>
        public AudioPlayer SetPosition(Vector3 position)
        {
            if (Source)
                Source.transform.position = position;

            return this;
        }

        /// <summary>
        /// Bind the audio source to follow a transform every frame.
        /// Automatically stops if the target is destroyed.
        /// </summary>
        public AudioPlayer BindTo(Transform target)
        {
            if (_isDisposed)
                return this;

            _isBinding = true;
            _bindTarget = target;

            // Placed now rather than at the next LateUpdate, which may come after this frame's audio update
            if (_bindTarget && Source)
                Source.transform.position = _bindTarget.position;

            return this;
        }

        /// <summary>
        /// Set the local volume multiplier (0-1). Does not affect config or global volume.
        /// </summary>
        public AudioPlayer SetVolume(float volume)
        {
            if (_isDisposed)
                return this;

            _volume = Mathf.Clamp01(volume);

            UpdateVolume();

            return this;
        }

        /// <summary>
        /// Override the pitch of the audio source.
        /// </summary>
        public AudioPlayer SetPitch(float pitch)
        {
            if (Source)
                Source.pitch = pitch;

            return this;
        }

        /// <summary>
        /// Pause playback. Can be resumed with <see cref="Resume"/>.
        /// </summary>
        public AudioPlayer Pause()
        {
            if (_isDisposed || !Source || IsPaused)
                return this;

            IsPaused = true;
            Source.Pause();

            return this;
        }

        /// <summary>
        /// Resume playback after <see cref="Pause"/>.
        /// </summary>
        public AudioPlayer Resume()
        {
            if (_isDisposed || !Source || !IsPaused)
                return this;

            IsPaused = false;
            Source.UnPause();

            return this;
        }

        /// <summary>
        /// Fade in from silence to the target volume over the specified duration (unscaled time).
        /// </summary>
        public AudioPlayer FadeIn(float duration, float targetVolume = 1.0f)
        {
            if (_isDisposed || !Source)
                return this;

            KillFadeTween();

            _volume = 0f;
            UpdateVolume();

            AnimateVolume(targetVolume, duration, false);

            return this;
        }

        /// <summary>
        /// Fade out to silence over the specified duration (unscaled time). Optionally stops playback on complete.
        /// </summary>
        public AudioPlayer FadeOut(float duration, bool stopOnComplete = true)
        {
            if (_isDisposed || !Source)
                return this;

            AnimateVolume(0f, duration, stopOnComplete);

            return this;
        }

        /// <summary>
        /// Stop playback and release the audio source back to the pool.
        /// </summary>
        public void Stop()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;

            KillFadeTween();

            AudioManager.Unregister(this);

            if (Source)
            {
                Source.Stop();
                AudioManager.Pool.Release(Source);
            }

            Source = null;
            _bindTarget = null;
        }

        /// <summary>
        /// Same as <see cref="Stop"/>.
        /// </summary>
        public void Dispose() => Stop();

        internal void UpdateVolume()
        {
            if (!Source)
                return;

            float categoryVolume = AudioManager.GetCategoryVolume(Config.Category).Value;
            Source.volume = _volume * Config.VolumeScale * categoryVolume * AudioManager.VolumeMaster.Value;
        }

        /// <summary>
        /// Called by <see cref="AudioManager"/> once per LateUpdate: follows the bind target and releases the
        /// player once its clip has ended.
        /// </summary>
        internal void Tick()
        {
            // Destroyed from outside, e.g. parented under a scene object that got unloaded
            if (!Source)
            {
                Stop();
                return;
            }

            if (_isBinding)
            {
                if (!_bindTarget)
                {
                    Stop();
                    return;
                }

                Source.transform.position = _bindTarget.position;
            }

            if (Source.loop || IsPaused)
                return;

            AudioClip clip = Source.clip;

            if (!clip)
            {
                Stop();
                return;
            }

            // Not ended while its data is still loading, nor while the whole listener is paused
            if (clip.loadState == AudioDataLoadState.Loading)
                return;

            if (AudioListener.pause && !Source.ignoreListenerPause)
                return;

            if (!Source.isPlaying)
                Stop();
        }

        private void AnimateVolume(float targetVolume, float duration, bool stopOnComplete)
        {
            KillFadeTween();

            targetVolume = Mathf.Clamp01(targetVolume);

            if (duration <= 0f)
            {
                _volume = targetVolume;
                UpdateVolume();

                if (stopOnComplete)
                    Stop();

                return;
            }

            _volumeGetter ??= () => _volume;
            _volumeSetter ??= x =>
            {
                _volume = x;
                UpdateVolume();
            };

            // Unscaled, so a fade still runs while the game is paused through Time.timeScale
            _fadeTween = DOTween.To(_volumeGetter, _volumeSetter, targetVolume, duration)
                .SetUpdate(true);

            if (stopOnComplete)
                _fadeTween.OnComplete(Stop);
        }

        private void KillFadeTween()
        {
            if (_fadeTween != null && _fadeTween.IsActive())
                _fadeTween.Kill();

            _fadeTween = null;
        }
    }
}
