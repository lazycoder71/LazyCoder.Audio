using System;
using System.Collections.Generic;
using LazyCoder.Core;
using UnityEngine;

namespace LazyCoder.Audio
{
    /// <summary>
    /// Central static manager for audio playback, volume control, and active player tracking.
    /// </summary>
    public static class AudioManager
    {
        public static readonly LzValue<float> VolumeMaster = new(1.0f);
        public static readonly LzValue<float> VolumeMusic = new(1.0f);
        public static readonly LzValue<float> VolumeSound = new(1.0f);

        public static readonly AudioPool Pool = new();

        private static readonly List<AudioPlayer> _activePlayers = new();
        private static readonly Dictionary<AudioConfig, float> _lastPlayTimes = new();

        // Players are ticked from one LateUpdate subscription here rather than one each, which would copy the
        // event's invocation list on every play and stop
        private static MonoCallback _callback;
        private static long _playCount;

        /// <summary>
        /// The track started by <see cref="PlayMusic"/>, or null when none is playing.
        /// </summary>
        public static AudioPlayer CurrentMusic { get; private set; }

        public static IReadOnlyList<AudioPlayer> ActivePlayers => _activePlayers;

        static AudioManager()
        {
            VolumeMaster.EventValueChanged += Volume_EventValueChanged;
            VolumeMusic.EventValueChanged += Volume_EventValueChanged;
            VolumeSound.EventValueChanged += Volume_EventValueChanged;
        }

        #region Functions -> Public

        /// <summary>
        /// Play an audio config and return the player handle. Returns <see cref="AudioPlayer.None"/> when the
        /// config has no clip or its min interval skips this play.
        /// </summary>
        public static AudioPlayer Play(AudioConfig config, bool isLoop = false)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            AudioClip clip = config.GetClip();

            if (clip == null)
            {
                LzDebug.LogWarning(nameof(AudioManager), $"{config.name} has no clip to play");
                return AudioPlayer.None;
            }

            if (!PassesInterval(config))
                return AudioPlayer.None;

            LimitInstances(config);

            return new AudioPlayer(GetSource(), config, clip, isLoop);
        }

        /// <summary>
        /// Play a looping track on the single music channel: the current track fades out while this one fades in.
        /// The track already playing is left as is.
        /// </summary>
        public static AudioPlayer PlayMusic(AudioConfig config, float fadeDuration = 0.5f)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            if (CurrentMusic != null && CurrentMusic.Config == config)
                return CurrentMusic;

            StopMusic(fadeDuration);

            AudioPlayer player = Play(config, true);

            if (!player.IsValid)
                return player;

            if (fadeDuration > 0f)
                player.FadeIn(fadeDuration);

            CurrentMusic = player;

            return player;
        }

        /// <summary>
        /// Fade out and stop the track started by <see cref="PlayMusic"/>.
        /// </summary>
        public static void StopMusic(float fadeDuration = 0.5f)
        {
            if (CurrentMusic == null)
                return;

            AudioPlayer music = CurrentMusic;
            CurrentMusic = null;

            music.FadeOut(fadeDuration);
        }

        /// <summary>
        /// Stop all active players that match the given config.
        /// </summary>
        public static void Stop(AudioConfig config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            // Backwards: a stopped player's slot is refilled from the end, which was already visited
            for (int i = _activePlayers.Count - 1; i >= 0; i--)
            {
                if (_activePlayers[i].Config == config)
                    _activePlayers[i].Stop();
            }
        }

        /// <summary>
        /// Stop all currently active audio players.
        /// </summary>
        public static void StopAll()
        {
            for (int i = _activePlayers.Count - 1; i >= 0; i--)
                _activePlayers[i].Stop();
        }

        /// <summary>
        /// Stop all active players of one category.
        /// </summary>
        public static void StopAll(AudioCategory category)
        {
            for (int i = _activePlayers.Count - 1; i >= 0; i--)
            {
                if (_activePlayers[i].Config.Category == category)
                    _activePlayers[i].Stop();
            }
        }

        public static void PauseAll()
        {
            foreach (AudioPlayer player in _activePlayers)
                player.Pause();
        }

        public static void PauseAll(AudioCategory category)
        {
            foreach (AudioPlayer player in _activePlayers)
            {
                if (player.Config.Category == category)
                    player.Pause();
            }
        }

        public static void ResumeAll()
        {
            foreach (AudioPlayer player in _activePlayers)
                player.Resume();
        }

        public static void ResumeAll(AudioCategory category)
        {
            foreach (AudioPlayer player in _activePlayers)
            {
                if (player.Config.Category == category)
                    player.Resume();
            }
        }

        /// <summary>
        /// Get the volume LzValue for the given audio category.
        /// </summary>
        public static LzValue<float> GetCategoryVolume(AudioCategory category)
        {
            return category == AudioCategory.Music ? VolumeMusic : VolumeSound;
        }

        #endregion

        #region Functions -> Internal

        internal static void Register(AudioPlayer player)
        {
            player.Index = _activePlayers.Count;
            player.PlayOrder = ++_playCount;

            _activePlayers.Add(player);

            EnsureTicking();
        }

        internal static void Unregister(AudioPlayer player)
        {
            int index = player.Index;

            if (index < 0 || index >= _activePlayers.Count || _activePlayers[index] != player)
                return;

            // Swap-remove: the order of the list means nothing, PlayOrder keeps the age
            int last = _activePlayers.Count - 1;
            AudioPlayer moved = _activePlayers[last];
            _activePlayers[index] = moved;
            moved.Index = index;
            _activePlayers.RemoveAt(last);

            player.Index = -1;

            if (CurrentMusic == player)
                CurrentMusic = null;
        }

        #endregion

        #region Functions -> Private

        private static AudioSource GetSource()
        {
            while (true)
            {
                AudioSource source = Pool.Get();

                if (source)
                    return source;
            }
        }

        private static bool PassesInterval(AudioConfig config)
        {
            if (config.MinInterval <= 0f)
                return true;

            float now = Time.unscaledTime;

            if (_lastPlayTimes.TryGetValue(config, out float lastTime) && now - lastTime < config.MinInterval)
                return false;

            _lastPlayTimes[config] = now;

            return true;
        }

        // Makes room for one more instance of the config by stopping its oldest ones
        private static void LimitInstances(AudioConfig config)
        {
            if (config.MaxInstances <= 0)
                return;

            while (true)
            {
                int count = 0;
                AudioPlayer oldest = null;

                foreach (AudioPlayer player in _activePlayers)
                {
                    if (player.Config != config)
                        continue;

                    count++;

                    if (oldest == null || player.PlayOrder < oldest.PlayOrder)
                        oldest = player;
                }

                if (count < config.MaxInstances || oldest == null)
                    return;

                oldest.Stop();
            }
        }

        private static void EnsureTicking()
        {
            if (_callback)
                return;

            // While the app quits MonoCallback is gone for good: players just stop being ticked
            if (MonoCallback.IsDestroyed)
                return;

            _callback = MonoCallback.SafeInstance;

            if (_callback)
                _callback.EventLateUpdate += MonoCallback_EventLateUpdate;
        }

        private static void MonoCallback_EventLateUpdate()
        {
            for (int i = _activePlayers.Count - 1; i >= 0; i--)
            {
                if (i < _activePlayers.Count)
                    _activePlayers[i].Tick();
            }
        }

        private static void Volume_EventValueChanged(float oldValue, float newValue)
        {
            foreach (AudioPlayer player in _activePlayers)
                player.UpdateVolume();
        }

        // Enter Play Mode without a domain reload keeps statics: drop the players and pooled sources of the last session
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _activePlayers.Clear();
            _lastPlayTimes.Clear();
            _callback = null;
            _playCount = 0;
            CurrentMusic = null;

            Pool.Clear();

            VolumeMaster.Value = 1.0f;
            VolumeMusic.Value = 1.0f;
            VolumeSound.Value = 1.0f;
        }

        #endregion
    }
}
