using Assets.Scripts.Audio;

using SteamAudio;

using System;
using System.Collections;
using System.Collections.Generic;

using UnityEngine;
using UnityEngine.Audio;

using Vector3 = UnityEngine.Vector3;

namespace Game.Audio
{
	public class SoundManager : MonoBehaviour
	{
		private MixerManager _mixer;

		public float GetLinearRolloffAttenuation(AudioSource source, float defaultVolume) => GetLinearRolloffAttenuation(source.transform.position, source.minDistance, source.maxDistance, defaultVolume);
		public float GetLinearRolloffAttenuation(Vector3 position, float minDistance, float maxDistance, float defaultVolume)
		{
			float distance = Vector3.Distance(position, World.Player.transform.position);

			float t = (distance - minDistance) / (maxDistance - minDistance);
			float attenuation = 1f - Mathf.Clamp01(t);
			return defaultVolume * attenuation;
		}


		private Dictionary<AudioSource, Coroutine> _lowPassCoroutines = new();
		public void SlideLowPass(AudioSource source, float duration, float targetFrequency, bool disableLowPassAfterwards = false)
		{
			_soundPool.EnableLowPass(source);

			Coroutine coroutine;
			if (_lowPassCoroutines.TryGetValue(source, out coroutine))
			{
				StopCoroutine(coroutine);
				_lowPassCoroutines.Remove(source);
			}

			float startFrequency = GetLowPassFrequency(source);
			if (targetFrequency == startFrequency)
				return;

			Coroutine newCoroutine = StartCoroutine(SlideLowPassStep(
				source,
				duration,
				GetLowPassFrequency(source),
				targetFrequency,
				disableLowPassAfterwards));
			_lowPassCoroutines[source] = newCoroutine;
		}

		public float GetLowPassFrequency(AudioSource source)
		{
			AudioLowPassFilter lowPass = _soundPool.GetLowPass(source);
			return lowPass.cutoffFrequency;
		}

		private IEnumerator SlideLowPassStep(
			AudioSource source,
			float duration,
			float startFrequency,
			float targetFrequency,
			bool disableLowPassAfterwards = false)
		{
			if (!source.isActiveAndEnabled && !source.isPlaying)
				DestroyCoroutine();

			for (float t = 0; t < duration; t += Time.deltaTime)
			{
				float value = Mathf.Lerp(startFrequency, targetFrequency, t / duration);
				SetLowPass(source, value);
				yield return null;
			}
			SetLowPass(source, targetFrequency);

			if (disableLowPassAfterwards)
				_soundPool.DisableLowPass(source);

			DestroyCoroutine();

			void DestroyCoroutine()
			{
				Coroutine coroutine;
				if (_lowPassCoroutines.TryGetValue(source, out coroutine))
				{
					_lowPassCoroutines.Remove(source);
					StopCoroutine(coroutine);
				}
			}
		}

		public void Mute(float duration = _fadingDuration)
		{
			if (_muted)
				return;

			_muted = true;
			SlideMasterVolume(duration, 0.2f);
		}

		private const float _fullMasterVolume = 1;
		private const int _fadingDuration = 2;
		private bool _muted;
		public void Unmute(float duration = _fadingDuration)
		{
			if (!_muted)
				return;

			_muted = false;
			SlideMasterVolume(duration, _fullMasterVolume);
		}

		public AudioSource ConvertTo3d(AudioSource source, Vector3 position, int? lowPassFrequency = null)
		{
			source.spatialize = true;
			source.outputAudioMixerGroup = SpatializedGroup;
			source.spatialBlend = 1;
			source.transform.position = position;

			if (lowPassFrequency != null)
				SetLowPass(source, lowPassFrequency.Value);

			SimulateReflections(source);

			return source;
		}

		/// <summary>
		/// Simulates reflections of a source that has just become 3D; sources outside the pool keep their own settings.
		/// </summary>
		public void Resimulate(AudioSource source)
			=> SimulateReflections(source);

		private void SimulateReflections(AudioSource source)
		{
			if (!source.TryGetComponent(out SteamAudioSource steam) || SpatialAudio.IsPlacedByGame(steam))
				return;

			steam.reflections = true;
			steam.reflectionsMixLevel = SpatialAudio.GetReflectionsMixLevel(source.transform.position);
			if (_soundPool.Owns(source))
				_soundPool.Simulate(source);
			else SpatialAudio.Simulate(steam);
		}

		public AudioSource SwitchTo2d(AudioSource source, bool disableLowPass, float lowPasSlidingDuration)
		{
			if (disableLowPass)
				SlideLowPass(source, lowPasSlidingDuration, 22000, true);

			source.spatialize = false;
			source.spatializePostEffects = false;
			source.outputAudioMixerGroup = null;
			SlideSpatialBlend(source, Settings.PortalBlendSlidingDuration, 0);
			return source;
		}

		/// <summary>
		/// Lets the game place and muffle the sound itself, as it does with portals; Steam Audio only gives it direction.
		/// </summary>
		public void LeaveAcousticsToGame(AudioSource source)
		{
			if (source.TryGetComponent(out SteamAudioSource steam))
				SpatialAudio.LeaveAcousticsToGame(steam);
		}

		/// <summary>
		/// Lets Steam Audio occlude the sound and simulate its reflections again, e.g. when a portal becomes the loop of an object.
		/// </summary>
		public void UseGeometricAcoustics(AudioSource source)
		{
			if (!source.TryGetComponent(out SteamAudioSource steam))
				return;

			SpatialAudio.UseGeometricAcoustics(steam);
			SimulateReflections(source);
		}

		public void DisableSpatializer(AudioSource source)
		{
			source.spatialize = false;
			source.outputAudioMixerGroup = null;
		}

		public void EnableSpatializer(AudioSource source)
		{
			source.spatialize = true;
			source.outputAudioMixerGroup = SpatializedGroup;
			SimulateReflections(source);
		}

		public void SlideVolume(AudioSource source, float duration, float targetVolume, bool stopWhenDone = true, bool pauseWhenDone = false, Action actionWhenDone = null)
		{
			Coroutine coroutine;
			if (_volumeCoroutines.TryGetValue(source, out coroutine))
			{
				StopCoroutine(coroutine);
				_volumeCoroutines.Remove(source);
			}

			if (targetVolume == (float)source.volume)
				return;

			Coroutine newCoroutine = StartCoroutine(SlideVolumeStep(
						source,
						duration,
						source.volume,
						targetVolume,
						stopWhenDone,
						pauseWhenDone,
						actionWhenDone));
			_volumeCoroutines[source] = newCoroutine;
		}

		private Dictionary<AudioSource, Coroutine> _blendCoroutines = new();

		public void SlideSpatialBlend(AudioSource source, float duration, float targetBlend, Action finalAction = null)
		{
			if (_blendCoroutines.TryGetValue(source, out Coroutine coroutine))
			{
				StopCoroutine(coroutine);
				_blendCoroutines.Remove(source);
			}

			if (targetBlend == source.spatialBlend)
				return;

			_blendCoroutines[source] = StartCoroutine(SlideSpatialBlendStep(source, duration, source.spatialBlend, targetBlend, finalAction));
		}

		private IEnumerator SlideVolumeStep(
			AudioSource source,
			float duration,
			float startVolume,
			float targetVolume,
			bool stopWhenDone = true,
			bool pauseWhenDone = false,
			Action actionWhenDone = null)
		{
			if (!source.isActiveAndEnabled && !source.isPlaying)
				DestroyCoroutine();

			for (float t = 0; t < duration; t += Time.deltaTime)
			{
				source.volume = Mathf.Lerp(startVolume, targetVolume, t / duration);
				yield return null;
			}
			source.volume = targetVolume;

			if (targetVolume <= 0)
			{
				if (stopWhenDone)
					source.Stop();
				else if (pauseWhenDone)
					source.Pause();
				actionWhenDone?.Invoke();
			}

			void DestroyCoroutine()
			{
				Coroutine coroutine;
				if (_volumeCoroutines.TryGetValue(source, out coroutine))
				{
					_volumeCoroutines.Remove(source);
					StopCoroutine(coroutine);
				}
			}
		}

		private IEnumerator SlideSpatialBlendStep(AudioSource source, float duration, float startBlend, float targetBlend, Action finalAction)
		{

			for (float t = 0; t < duration; t += Time.deltaTime)
			{
				source.spatialBlend = Mathf.Lerp(startBlend, targetBlend, t / duration);
				yield return null;
			}

			source.spatialBlend = targetBlend;
			finalAction?.Invoke();
		}

		public AudioSource Play2d(string soundName, float volume = 1, bool loop = false, bool fadeIn = false, float fadingDuration = .5f, string description = null)
		{
			AudioSource source = _soundPool.GetSource();
			if (_lowPassCoroutines.Remove(source, out Coroutine slide))
				StopCoroutine(slide);
			_soundPool.DisableLowPass(source);
			source.name = description ?? "sound";
			source.clip = Sounds.GetClip(soundName);
			source.spatialize = false;
			source.spatialBlend = 0;
			source.loop = loop;
			source.outputAudioMixerGroup = null;
			_soundPool.DisableLowPass(source);
			_soundPool.SoundStartedPlaying(source);

			if (fadeIn)
			{
				source.volume = 0;
				source.Play();
				SlideVolume(source, fadingDuration, volume);
			}
			else
			{
				source.volume = volume;
				source.Play();
			}

			return source;
		}

		private SoundPool _soundPool;

		public void DisableLowPass(AudioSource source) => _soundPool.DisableLowPass(source);

		public void EnableLowPass(AudioSource source)
			=> _soundPool.EnableLowPass(source);

		public int GetGeneration(AudioSource source) => _soundPool.GetGeneration(source);

		public void SetReverbLevel(AudioSource source, float level) => _soundPool.SetReverbLevel(source, level);


		public void SetLowPass(AudioSource source, float cutOffFrequency)
		{
			AudioLowPassFilter lowPass = _soundPool.GetLowPass(source);
			lowPass.cutoffFrequency = cutOffFrequency;
		}

		public AudioSource Play(string soundName, Vector3 position, float volume = 1, bool loop = false, bool fadeIn = false, float fadingDuration = .5f, string description = null)
		{
			AudioSource source = _soundPool.GetSource();
			if (_lowPassCoroutines.Remove(source, out Coroutine slide))
				StopCoroutine(slide);
			_soundPool.DisableLowPass(source);
			source.name = description ?? "sound";
			source.transform.position = position;
			AudioClip clip = Sounds.GetClip(soundName);
			source.clip = loop ? SpatialAudio.MakeSeamless(clip) : SpatialAudio.AddReflectionTail(clip);
			source.spatialBlend = 1; // Full surround sound
			source.spatialize = true;
			// Filters on the source, such as the door transmission, then act on its reflections too.
			source.spatializePostEffects = true;
			source.outputAudioMixerGroup = SpatializedGroup;
			source.loop = loop;
			source.dopplerLevel = 0;
			source.pitch = 1;

			SteamAudioSource steam = _soundPool.GetSteamAudio(source);
			steam.reflections = true;
			steam.reflectionsMixLevel = SpatialAudio.GetReflectionsMixLevel(position);
			_soundPool.SoundStartedPlaying(source);
			source.volume = fadeIn ? 0 : volume;

			if (loop)
			{
				StartPlaying(source, volume, fadeIn, fadingDuration);
				_soundPool.Simulate(source);
				return source;
			}

			_soundPool.PlayWhenSimulated(source, () => StartPlaying(source, volume, fadeIn, fadingDuration));
			return source;
		}

		private void StartPlaying(AudioSource source, float volume, bool fadeIn, float fadingDuration)
		{
			source.Play();
			if (fadeIn)
				SlideVolume(source, fadingDuration, volume);
		}

		private void Awake()
		{
			LoadMixer();
			CreateSoundPool();
		}

		private void CreateSoundPool()
		{
			_soundPool = (new GameObject("Sound pool")).AddComponent<SoundPool>();
		}

		private void LoadMixer()
		{
			GameObject obj = new("Audio mixer");
			_mixer = obj.AddComponent<MixerManager>();
		}

		public AudioMixerGroup SpatializedGroup { get => _mixer.SpatializedGroup; }

		public float MasterVolume
		{
			get => AudioListener.volume;
			set => AudioListener.volume = value;
		}

		private float _masterVolumeStepSize;
		private float _masterVolumeTargetVolume;
		private Dictionary<AudioSource, Coroutine> _volumeCoroutines = new();

		/// <summary>
		/// Adjusts the volume of an audio source over a specified duration to a target volume.
		/// </summary>
		/// <param name="source">An audio source to be adjusted</param>
		/// <param name="duration">Duration of the adjustment</param>
		/// <param name="targetVolume">Target volume</param>
		public void SlideMasterVolume(float duration, float newTargetVolume)
		{
			if (newTargetVolume == AudioListener.volume)
				return;

			_masterVolumeTargetVolume = newTargetVolume;
			float startVolume = AudioListener.volume;
			int steps = Mathf.RoundToInt(duration * 100); // 100 kroků za sekundu
			_masterVolumeStepSize = (_masterVolumeTargetVolume - startVolume) / steps;
			float stepInterval = duration / steps;

			CancelInvoke(nameof(MasterVolumeSlideStep));
			InvokeRepeating(nameof(MasterVolumeSlideStep), 0, stepInterval);

		}

		private void MasterVolumeSlideStep()
		{
			if (Mathf.Abs(AudioListener.volume - _masterVolumeTargetVolume) < Mathf.Abs(_masterVolumeStepSize))
			{
				AudioListener.volume = _masterVolumeTargetVolume;
				CancelInvoke(nameof(MasterVolumeSlideStep));
				return;
			}

			AudioListener.volume += _masterVolumeStepSize;
		}

		private IEnumerator StopAllSoundsCoroutine(float duration, Action onDone)
		{
			AudioSource[] sounds = _soundPool.GetPlayingSounds().sounds;
			foreach (AudioSource source in sounds)
			{
				if (duration > 0)
					SlideVolume(source, duration, 0, true);
				else source.Stop();
			}

			if (onDone != null)
			{
				yield return new WaitForSeconds(duration);
				onDone.Invoke();
			}
		}

		public void StopAllSounds(float duration = .5f, Action onDone = null)
		{
			StartCoroutine(StopAllSoundsCoroutine(duration, onDone));
		}

		public void MuteSpeech()
		{
			ScreenReader.Silence();
		}
	}
}
