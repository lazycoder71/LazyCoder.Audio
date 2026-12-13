using UnityEngine;
using UnityEngine.Pool;
using Object = UnityEngine.Object;

namespace LazyCoder.Audio
{
    /// <summary>
    /// Object pool for reusing AudioSource GameObjects to avoid runtime allocations.
    /// </summary>
    public class AudioPool : ObjectPool<AudioSource>
    {
        private const int DefaultCapacity = 10;
        private const int MaxSize = 100;

        public AudioPool() : base(Create, OnGet, OnRelease, OnDestroy, true, DefaultCapacity, MaxSize)
        {
        }

        private static AudioSource Create()
        {
            var obj = new GameObject(nameof(AudioPlayer));
            Object.DontDestroyOnLoad(obj);

            var source = obj.AddComponent<AudioSource>();
            source.playOnAwake = false;

            return source;
        }

        // A source destroyed from outside is handed out as is: AudioManager drops it and takes another
        private static void OnGet(AudioSource source)
        {
            if (source)
                source.gameObject.SetActive(true);
        }

        private static void OnRelease(AudioSource source)
        {
            // A pooled source must not keep its last clip's audio data alive
            source.clip = null;
            source.gameObject.SetActive(false);
        }

        // Sources left from an earlier Play session (no domain reload) are already destroyed
        private static void OnDestroy(AudioSource source)
        {
            if (source)
                Object.Destroy(source.gameObject);
        }
    }
}
