using Game.Terrain;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
	public static class Sounds
	{
		public static void SlideSpatialBlend(AudioSource source, float duration, float targetBlend, Action finalAction = null)
			=> _soundManager.SlideSpatialBlend(source, duration, targetBlend, finalAction);

		public static float GetLowPass(AudioSource source) => _soundManager.GetLowPassFrequency(source);
		public static void SetLowPassFrequency(AudioSource source, float frequency) => _soundManager.SetLowPass(source, frequency);

		public static void MuteSpeech() => _soundManager.MuteSpeech();
		public static float GetLinearRolloffAttenuation(AudioSource source, float defaultVolume) => _soundManager.GetLinearRolloffAttenuation(source, defaultVolume);
		public static float GetLinearRolloffAttenuation(Vector3 position, float minDistance, float maxDistance, float defaultVolume) => _soundManager.GetLinearRolloffAttenuation(position, minDistance, maxDistance, defaultVolume);

		public static void SlideLowPass(AudioSource source, float duration, float targetFrequency, bool disableLowPassAfterwards = false) => _soundManager.SlideLowPass(source, duration, targetFrequency, disableLowPassAfterwards);

		/// <summary>
		/// Calculates low pass filter cut off frequency.
		/// </summary>
		/// <param name="obstacle">Type of an obstacle blocking the sound</param>
		/// <returns>int</returns>
		private static int GetLowPassFrequency(ObstacleType obstacle)
		{
			return obstacle switch
			{
				ObstacleType.Wall => Settings.OverWallLowPass,
				ObstacleType.ClosedDoor => Settings.OverClosedDoorLowPass,
				ObstacleType.ItemOrCharacter => Settings.OverObjectLowPass,
				_ => 22000
			};
		}

		/// <summary>
		/// Calculate volume based on obstacle type.
		/// </summary>
		/// <param name="defaultVolume">Default volume for calculation</param>
		/// <param name="fullVolume">Volume used when nothing blocks the sound</param>
		/// <param name="obstacle">Type of an obstacle blocking the sound</param>
		/// <returns>float</returns>
		public static float GetVolumeByObstacle(ObstacleType obstacle, float defaultVolume, float fullVolume)
		{
			return obstacle switch
			{
				ObstacleType.Wall => GetOverWallVolume(defaultVolume),
				ObstacleType.ClosedDoor => GetOverClosedDoorVolume(defaultVolume),
				ObstacleType.ItemOrCharacter => GetOverObjectVolume(defaultVolume),
				_ => fullVolume
			};
		}

		public static void SlideVolume(AudioSource sound, float duration, float targetVolume, bool stopWhenDone = true, bool pauseWhenDone = false, Action actionWhenDone = null)
		{
			_soundManager.SlideVolume(sound, duration, targetVolume, stopWhenDone, pauseWhenDone, actionWhenDone);
		}

		public static void DisableLowpass(AudioSource source) => _soundManager.DisableLowPass(source);

		public static int GetGeneration(AudioSource source) => _soundManager.GetGeneration(source);

		public static void SetLowPass(AudioSource source, float cutOffFrequency) => _soundManager.SetLowPass(source, cutOffFrequency);

		/// <summary>
		/// Scales the simulated reverb of a sound; 1 is the natural level.
		/// </summary>
		public static void SetReverbLevel(AudioSource source, float level) => _soundManager.SetReverbLevel(source, level);

		/// <summary>
		/// Muffles the sound according to the obstacle. Without an obstacle the low pass filter is switched off.
		/// </summary>
		public static void SetLowPass(AudioSource source, ObstacleType obstacle)
		{
			int frequency = GetLowPassFrequency(obstacle);
			if (frequency >= 22000)
			{
				_soundManager.DisableLowPass(source);
				return;
			}

			_soundManager.EnableLowPass(source);
			_soundManager.SetLowPass(source, frequency);
		}

		public static AudioSource Play(string soundName, Vector3 position, float volume = 1, bool loop = false, bool fadeIn = false, float fadingDuration = .5f, string description = null)
			=> _soundManager.Play(soundName, position, volume, loop, fadeIn, fadingDuration, description);

		public static AudioSource Play2d(string soundName, float volume = 1, bool loop = false, bool fadeIn = false, float fadingDuration = .5f, string description = null)
			=> _soundManager.Play2d(soundName, volume, loop, fadeIn, fadingDuration, description);

		public static AudioMixerGroup SpatializedGroup => _soundManager.SpatializedGroup;
		public static float MasterVolume { get => _soundManager.MasterVolume; set => _soundManager.MasterVolume = value; }
		public static void SlideMasterVolume(float duration, float targetVolume) => _soundManager.SlideMasterVolume(duration, targetVolume);

		public static void StopAllSounds(float duration = .5f, Action onDone = null) => _soundManager.StopAllSounds(duration, onDone);

		public static void Initialize()
		{
			GameObject obj = new("Sound manager");
			_soundManager = obj.AddComponent<SoundManager>();
		}

		private static SoundManager _soundManager;

		/// <summary>
		/// Volume used with sound attenuation.
		/// </summary>
		public static float GetOverClosedDoorVolume(float defaultVolume) => defaultVolume * .6f;
		public static float GetOverOpenDoorVolume(float defaultVolume) => defaultVolume * .7f;

		/// <summary>
		/// Volume used with sound attenuation.
		/// </summary>
		public static float GetOverObjectVolume(float defaultVolume) => defaultVolume;

		/// <summary>             /// <summary>
		/// Volume used with sound attenuation.
		/// </summary>
		public static float GetOverWallVolume(float defaultVolume) => defaultVolume * .4f;

		public static AudioClip GetClip(string name, int? variant = null)
		{
			return !_clips.TryGetValue(name, out ClipInfo info)
				? throw new($"Sound not found: {name}.")
				: variant != null ? info[variant.Value] : info.GetRandomClip();
		}

		/// <summary>
		/// Loads sound files into memory; sounds loaded before are kept.
		/// </summary>
		/// <param name="fromDisk">In the editor, finds the sound files in Assets and imports the new ones, so they play without a new sound list</param>
		/// <returns>Number of newly loaded sounds</returns>
		public static int LoadClips(bool fromDisk = false)
		{
			List<string> files;
#if UNITY_EDITOR
			if (fromDisk)
				files = FindAndImportSoundFiles();
			else
#endif
			{
				string soundListPath = Path.Combine(MainScript.SoundPath, "soundList").Replace("\\", "/");
				files = Resources.Load<TextAsset>(soundListPath).text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
					.ToList();
			}
			int loaded = 0;
			HashSet<string> usedNames = new();
			HashSet<string> doneNames = new();

			foreach (string path in files)
			{
				string fileName = Path.GetFileNameWithoutExtension(path);
				if (!usedNames.Add(fileName))
					throw new($"Duplicate file name: {path}.");

				string[] nameParts = fileName.Split(' ');
				if (nameParts.Length < 2 || !int.TryParse(nameParts[1], out int variant) || variant < 0)
					throw new($"Invalid file name: {path}.");

				string shortName = nameParts[0].ToLower();
				if (!doneNames.Add(shortName))
					continue;

				if (!_clips.TryGetValue(shortName, out ClipInfo info))
				{
					info = new ClipInfo(shortName);
					_clips[shortName] = info;
				}

				string[] sounds = files
					.Where(f => Path.GetFileNameWithoutExtension(f).ToLower().StartsWith(shortName + " "))
					.ToArray();
				loaded += info.LoadClips(sounds);
				_soundNames[shortName] = (nameParts[0], path.Replace('\\', '/').Contains("/Cut scenes/", StringComparison.OrdinalIgnoreCase));
			}
			return loaded;
		}

		/// <summary>
		/// Names of the loaded sounds as written in the files, without variant numbers, and whether they are cutscenes.
		/// </summary>
		private static readonly Dictionary<string, (string Name, bool Cutscene)> _soundNames = new();

		/// <summary>
		/// Returns the names of the loaded sounds without variant numbers, sorted alphabetically.
		/// </summary>
		/// <param name="cutscenes">True for the sounds in the cutscene folder, false for the others</param>
		public static List<string> GetSoundNames(bool cutscenes)
			=> _soundNames.Values
				.Where(s => s.Cutscene == cutscenes)
				.Select(s => s.Name)
				.OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
				.ToList();

#if UNITY_EDITOR
		private static readonly HashSet<string> _soundExtensions = new(StringComparer.OrdinalIgnoreCase) { ".wav", ".flac", ".mp3", ".ogg" };

		/// <summary>
		/// Returns the sound files in the sound folder as paths in Resources without extension.
		/// Files Unity has not imported yet are imported uncompressed and loaded whole, like the other sounds.
		/// </summary>
		private static List<string> FindAndImportSoundFiles()
		{
			string folder = "Assets/Resources/" + MainScript.SoundPath;
			List<string> result = new();
			foreach (string file in Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
			{
				if (!_soundExtensions.Contains(Path.GetExtension(file)))
					continue;

				string assetPath = file.Replace('\\', '/');
				if (UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath) == null)
					UnityEditor.AssetDatabase.ImportAsset(assetPath, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
				if (UnityEditor.AssetImporter.GetAtPath(assetPath) is UnityEditor.AudioImporter importer
					&& importer.defaultSampleSettings.compressionFormat != AudioCompressionFormat.PCM)
				{
					UnityEditor.AudioImporterSampleSettings settings = importer.defaultSampleSettings;
					settings.compressionFormat = AudioCompressionFormat.PCM;
					settings.loadType = AudioClipLoadType.DecompressOnLoad;
					importer.defaultSampleSettings = settings;
					importer.SaveAndReimport();
				}

				string relative = assetPath.Substring("Assets/Resources/".Length);
				result.Add(Path.ChangeExtension(relative, null).Replace('\\', '/'));
			}
			return result;
		}
#endif

		private static float? _volumeBackup;
		public static void Mute(float duration = .5f) => _soundManager?.Mute(duration);

		public static void Unmute(float duration = .5f)
			=> _soundManager?.Unmute();

		public static void SwitchTo2d(AudioSource audioSource, bool disableLowPass, float lowPasSlidingDuration)
			=> _soundManager.SwitchTo2d(audioSource, disableLowPass, lowPasSlidingDuration);

		/// <summary>
		/// Lets Steam Audio simulate a moved source again at its new position.
		/// </summary>
		public static void Resimulate(AudioSource source)
			=> _soundManager.Resimulate(source);

		public static void DisableSpatializer(AudioSource source) => _soundManager.DisableSpatializer(source);

		public static void EnableSpatializer(AudioSource source) => _soundManager.EnableSpatializer(source);

		public static void LeaveAcousticsToGame(AudioSource source)
			=> _soundManager.LeaveAcousticsToGame(source);

		public static void UseGeometricAcoustics(AudioSource source) => _soundManager.UseGeometricAcoustics(source);
		/// <summary>
		/// All sounds used in the game
		/// </summary>
		private static Dictionary<string, ClipInfo> _clips = new(StringComparer.OrdinalIgnoreCase);

	}
}
