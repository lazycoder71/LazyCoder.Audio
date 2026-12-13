using UnityEngine;

namespace LazyCoder.Audio
{
    /// <summary>
    /// Plays configs from UnityEvents (buttons, animation events, timelines).
    /// </summary>
    public class AudioScript : MonoBehaviour
    {
        public void PlayOneShot(AudioConfig config)
        {
            AudioManager.Play(config, false);
        }

        public void PlayMusic(AudioConfig config)
        {
            AudioManager.PlayMusic(config);
        }

        public void StopMusic()
        {
            AudioManager.StopMusic();
        }
    }
}
