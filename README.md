<p align="center">
  <a>
    <img alt="Made With Unity" src="https://img.shields.io/badge/made%20with-Unity-57b9d3.svg?logo=Unity">
  </a>
  <a>
    <img alt="License" src="https://img.shields.io/github/license/lazycoder71/LazyCoder.Audio?logo=github">
  </a>
  <a>
    <img alt="Last Commit" src="https://img.shields.io/github/last-commit/lazycoder71/LazyCoder.Audio?logo=Mapbox&color=orange">
  </a>
  <a>
    <img alt="Repo Size" src="https://img.shields.io/github/repo-size/lazycoder71/LazyCoder.Audio?logo=VirtualBox">
  </a>
  <a>
    <img alt="Last Release" src="https://img.shields.io/github/v/release/lazycoder71/LazyCoder.Audio?include_prereleases&logo=Dropbox&color=yellow">
  </a>
</p>

# Installation

1. Open the Package Manager from Window > Package Manager.
2. Click the "+" button > Add package from git URL.
3. Enter the following URL:

```
https://github.com/lazycoder71/LazyCoder.Audio.git
```

Requires [LazyCoder.Core](https://github.com/lazycoder71/LazyCoder.Core), which also provides its inspector attributes. Add it the same way, before this package:

```
https://github.com/lazycoder71/LazyCoder.Core.git
```

# Usage

Create an `AudioConfig` from clips (select them, then `LazyCoder/Audio/Create config from audio file`), then:

```csharp
// One-shot sound; several clips in the config are picked at random, never the same one twice in a row
AudioManager.Play(config);

// 3D sound following a transform, stopped when the transform is destroyed
AudioManager.Play(config).BindTo(transform);

// Loop kept as a handle
AudioPlayer loop = AudioManager.Play(config, isLoop: true).FadeIn(0.3f);
loop.FadeOut(0.3f); // stops when the fade ends

// Single music channel with crossfade
AudioManager.PlayMusic(musicConfig, fadeDuration: 1f);
AudioManager.StopMusic();

// Global control
AudioManager.VolumeSound.Value = 0.5f;
AudioManager.PauseAll(AudioCategory.Sound);
AudioManager.StopAll(AudioCategory.Sound);
```

- `Play` never returns null: when nothing plays (no clip, or skipped by the config's **Min Interval**) it returns `AudioPlayer.None`, and every call on a stopped handle does nothing. Check `IsValid` if it matters.
- **Max Instances** stops the oldest instance of the config to make room for a new one; **Min Interval** skips plays closer together than it. Both are off at 0.
- 3D configs default to a Linear rolloff, silent at max distance (Unity's Logarithmic never reaches silence).
- Fades run on unscaled time, so they keep going while `Time.timeScale` is 0.
- `Stop()` and `Dispose()` both stop playback and return the `AudioSource` to the pool; don't keep using `Source` afterwards.
