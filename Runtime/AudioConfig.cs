using System;
using System.Collections.Generic;
using LazyCoder.Core;
using LazyCoder.Inspector;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LazyCoder.Audio
{
    /// <summary>
    /// ScriptableObject that defines audio playback settings for one sound: one clip, or several picked at random.
    /// </summary>
    public class AudioConfig : ScriptableObject, ISerializationCallbackReceiver
    {
        [Title("Clip")]
        [Tooltip("One is picked at random on each play, never the same one twice in a row")]
        [SerializeField] private AudioClip[] _clips = Array.Empty<AudioClip>();

        // Single-clip field of configs saved before 1.3.0, moved into _clips when loaded
        [HideInInspector]
        [SerializeField] private AudioClip _clip;

        [SerializeField] private AudioCategory _category;

        [Range(0f, 1f)]
        [SerializeField] private float _volumeScale = 1f;

        [Tooltip("Always loop, whatever the isLoop argument of AudioManager.Play says")]
        [SerializeField] private bool _loop;

        [Title("3D Settings")]
        [SerializeField] private bool _is3D;

        [ShowIf(nameof(_is3D))]
        [MinMaxSlider(0f, 500f, ShowFields = true)]
        [SerializeField] private Vector2 _distance = new(1f, 10f);

        // Logarithmic never reaches silence: past max distance it stays at min / max volume, heard map-wide
        [ShowIf(nameof(_is3D))]
        [SerializeField] private AudioRolloffMode _rolloffMode = AudioRolloffMode.Linear;

        [ShowIf(nameof(_is3D))]
        [Range(0f, 5f)]
        [SerializeField] private float _dopplerLevel;

        [Title("Pitch Settings")]
        [SerializeField] private bool _pitchVariation;

        [ShowIf(nameof(_pitchVariation))]
        [MinMaxSlider(0.1f, 3f, ShowFields = true)]
        [SerializeField] private Vector2 _pitchVariationRange = new(1.0f, 1.0f);

        [Title("Limit")]
        [Tooltip("Most instances of this config playing at once, 0 = no limit. One more stops the oldest.")]
        [Min(0)]
        [SerializeField] private int _maxInstances;

        [Tooltip("A play closer than this (unscaled seconds) to the previous one is skipped, 0 = no limit")]
        [Min(0f)]
        [SerializeField] private float _minInterval;

        [NonSerialized] private int _lastClipIndex = -1;

        /// <summary>
        /// The first clip, or null when there is none.
        /// </summary>
        public AudioClip Clip => _clips is { Length: > 0 } ? _clips[0] : null;

        public IReadOnlyList<AudioClip> Clips => _clips ?? Array.Empty<AudioClip>();

        public AudioCategory Category => _category;

        public float VolumeScale => _volumeScale;

        public bool Loop => _loop;

        public bool Is3D => _is3D;

        public Vector2 Distance => _distance;

        public AudioRolloffMode RolloffMode => _rolloffMode;

        public float DopplerLevel => _dopplerLevel;

        public bool PitchVariation => _pitchVariation;

        public Vector2 PitchVariationRange => _pitchVariationRange;

        public int MaxInstances => _maxInstances;

        public float MinInterval => _minInterval;

        /// <summary>
        /// Pick the clip for one play: at random among several, never the previous pick again.
        /// </summary>
        public AudioClip GetClip()
        {
            if (_clips == null || _clips.Length == 0)
                return null;

            if (_clips.Length == 1)
                return _clips[0];

            int index;

            if (_lastClipIndex < 0)
            {
                index = Random.Range(0, _clips.Length);
            }
            else
            {
                // Draw among the others, then step over the previous pick
                index = Random.Range(0, _clips.Length - 1);

                if (index >= _lastClipIndex)
                    index++;
            }

            _lastClipIndex = index;

            return _clips[index];
        }

        /// <summary>
        /// Pitch for one play: random within the range when pitch variation is on, else 1.
        /// </summary>
        public float GetPitch()
        {
            return _pitchVariation ? _pitchVariationRange.RandomWithin() : 1.0f;
        }

        /// <summary>
        /// Replace the clips with this single one.
        /// </summary>
        public void SetClip(AudioClip clip)
        {
            _clips = clip != null ? new[] { clip } : Array.Empty<AudioClip>();
        }

        public void SetClips(AudioClip[] clips)
        {
            _clips = clips ?? Array.Empty<AudioClip>();
            _lastClipIndex = -1;
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            // May run off the main thread, so a plain reference check rather than Unity's null
            if (_clip is null)
                return;

            if (_clips == null || _clips.Length == 0)
                _clips = new[] { _clip };

            _clip = null;
        }
    }
}
