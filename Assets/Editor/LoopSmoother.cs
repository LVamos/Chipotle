using Game;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using UnityEditor;

using UnityEngine;

namespace Assets.Editor
{
	/// <summary>
	/// Makes the loops continue in phase where they wrap and stores them so; the game plays them as they are.
	/// A hum whose phase jumps there cancels against its own reverb tail and flutters.
	/// </summary>
	public static class LoopSmoother
	{
		private static void Log(string message)
		{
			ScreenReader.Speak(message, false);
			FileLogger.LogMessage(message);
		}

		private static string _loopFolder => "Assets/Resources/" + MainScript.SoundPath + "/Loops";

		/// <summary>
		/// Fingerprints of the smoothed files; a file smoothed twice would lose a bit of its end each time.
		/// </summary>
		/// <remarks>Unity skips files starting with a dot.</remarks>
		private static string _manifestPath => _loopFolder + "/.smoothed";

		private const float _crossfade = .02f;

		/// <summary>
		/// How far before the end a loop may be cut so that its tone continues in phase, in seconds; covers one period down to 40 Hz.
		/// </summary>
		private const float _cutSearch = .025f;

		[MenuItem("Tools/Uhlaď smyčky")]
		public static void SmoothLoops()
		{
			Log("Uhlazuji smyčky");

			Dictionary<string, string> manifest = ReadManifest();
			HashSet<string> oneShots = GetOneShotEmitterSounds();
			int smoothed = 0, kept = 0, skipped = 0;

			List<string> files = Directory.EnumerateFiles(_loopFolder, "*.*", SearchOption.AllDirectories)
				.Where(f => f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".flac", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
				.Select(f => f.Replace('\\', '/'))
				.ToList();

			try
			{
				for (int i = 0; i < files.Count; i++)
				{
					string path = files[i];
					EditorUtility.DisplayProgressBar("Uhlazení smyček", Path.GetFileName(path), (float)i / files.Count);
					string key = WithoutExtension(path);
					if (oneShots.Contains(ShortName(path)) || manifest.TryGetValue(key, out string hash) && hash == Fingerprint(path))
					{
						skipped++;
						continue;
					}

					string result = Smooth(path);
					if (result == null)
						kept++;
					else
						smoothed++;
					manifest[key] = Fingerprint(result ?? path);
				}
			}
			finally
			{
				EditorUtility.ClearProgressBar();
				WriteManifest(manifest);
			}

			Log($"Hotovo: {smoothed}, beze změny {kept}, přeskočeno {skipped}");
		}

		/// <summary>
		/// Smooths one loop and returns the path of the rewritten file, or null when the loop needs no change.
		/// A WAV file keeps its own sample format; another format is decoded by Unity and stored as a 24-bit WAV next to it.
		/// </summary>
		private static string Smooth(string path)
		{
			bool wav = path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
			Wave wave = wav ? Wave.Read(path) : DecodeWithUnity(path);
			if (wave == null)
			{
				Debug.LogWarning("Smyčku nejde přečíst: " + path);
				return null;
			}

			float[] result = MakeSeamless(wave.Samples, wave.Channels, wave.SampleRate);
			if (result == null)
				return null;

			wave.Samples = result;
			string target = path;
			if (!wav)
			{
				target = WithoutExtension(path) + ".wav";
				string error = AssetDatabase.MoveAsset(path, target);
				if (!string.IsNullOrEmpty(error))
					throw new Exception($"{path}: {error}");
			}

			wave.Write(target);
			AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
			return target;
		}

		/// <summary>
		/// Returns the samples of the loop shortened and crossfaded so that it wraps seamlessly, or null when it already does.
		/// </summary>
		private static float[] MakeSeamless(float[] samples, int channels, int sampleRate)
		{
			int frames = samples.Length / channels;
			int fade = Mathf.RoundToInt(_crossfade * sampleRate);
			int search = Mathf.RoundToInt(_cutSearch * sampleRate);
			if (frames < (fade + search) * 4)
				return null;

			(int length, float similarity) = FindLoopCut(samples, channels, fade, search);
			bool tonal = similarity >= .5f;
			if (!tonal)
			{
				if (!HasSeam(samples, channels))
					return null;
				length = frames - fade;
			}

			float[] result = new float[length * channels];
			Array.Copy(samples, result, result.Length);
			for (int i = 0; i < fade; i++)
			{
				float t = (i + .5f) / fade;
				float fadeIn = tonal ? t : Mathf.Sin(t * Mathf.PI / 2);
				float fadeOut = tonal ? 1 - t : Mathf.Cos(t * Mathf.PI / 2);
				for (int c = 0; c < channels; c++)
					result[i * channels + c] = samples[i * channels + c] * fadeIn + samples[(length + i) * channels + c] * fadeOut;
			}
			return result;
		}

		/// <summary>
		/// Finds the length near the end of a clip after which its beginning follows most smoothly, with the correlation of the two.
		/// </summary>
		private static (int Length, float Similarity) FindLoopCut(float[] samples, int channels, int window, int search)
		{
			int frames = samples.Length / channels;
			float[] mono = new float[frames];
			for (int i = 0; i < frames; i++)
				for (int c = 0; c < channels; c++)
					mono[i] += samples[i * channels + c];

			double startEnergy = 0;
			for (int i = 0; i < window; i++)
				startEnergy += mono[i] * mono[i];

			(int Length, float Similarity) best = (frames - window, -1);
			for (int length = frames - window - search; length <= frames - window; length++)
			{
				double product = 0, energy = 0;
				for (int i = 0; i < window; i++)
				{
					product += mono[i] * mono[length + i];
					energy += mono[length + i] * mono[length + i];
				}

				float similarity = (float)(product / Math.Sqrt(startEnergy * energy + 1e-20));
				if (similarity > best.Similarity)
					best = (length, similarity);
			}
			return best;
		}

		/// <summary>
		/// Whether the jump from the last sample to the first is bigger than 99 % of the steps inside the clip.
		/// </summary>
		private static bool HasSeam(float[] samples, int channels)
		{
			int frames = samples.Length / channels;
			float seam = 0;
			for (int c = 0; c < channels; c++)
				seam = Mathf.Max(seam, Mathf.Abs(samples[c] - samples[(frames - 1) * channels + c]));

			int smaller = 0;
			for (int i = 1; i < frames; i++)
			{
				float step = 0;
				for (int c = 0; c < channels; c++)
					step = Mathf.Max(step, Mathf.Abs(samples[i * channels + c] - samples[(i - 1) * channels + c]));
				if (step < seam)
					smaller++;
			}
			return smaller > (int)((frames - 1) * .99f);
		}

		/// <summary>
		/// Lets Unity decode a FLAC or MP3 file without normalizing it; its import settings are restored afterwards.
		/// </summary>
		private static Wave DecodeWithUnity(string path)
		{
			AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
			AudioImporterSampleSettings original = importer.defaultSampleSettings;
			bool normalize = GetNormalize(importer);
			try
			{
				AudioImporterSampleSettings settings = original;
				settings.loadType = AudioClipLoadType.DecompressOnLoad;
				settings.compressionFormat = AudioCompressionFormat.PCM;
				importer.defaultSampleSettings = settings;
				SetNormalize(importer, false);
				importer.SaveAndReimport();

				AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
				if (clip == null || !clip.LoadAudioData())
					return null;
				float[] samples = new float[clip.samples * clip.channels];
				if (!clip.GetData(samples, 0))
					return null;
				return Wave.Create(samples, clip.channels, clip.frequency, 24);
			}
			finally
			{
				importer = (AudioImporter)AssetImporter.GetAtPath(path);
				importer.defaultSampleSettings = original;
				SetNormalize(importer, normalize);
				importer.SaveAndReimport();
			}
		}

		private static bool GetNormalize(AudioImporter importer)
			=> new SerializedObject(importer).FindProperty("normalize")?.boolValue ?? false;

		private static void SetNormalize(AudioImporter importer, bool value)
		{
			SerializedObject so = new(importer);
			SerializedProperty property = so.FindProperty("normalize");
			if (property == null)
				return;
			property.boolValue = value;
			so.ApplyModifiedPropertiesWithoutUndo();
		}

		/// <summary>
		/// Sounds of emitters that play once and wait, not in a loop.
		/// </summary>
		private static HashSet<string> GetOneShotEmitterSounds()
		{
			HashSet<string> result = new();
			string path = "Assets/Resources/" + MainScript.SoundPath + "/emitters.yaml";
			if (!File.Exists(path))
				return result;

			foreach (string block in Regex.Split(File.ReadAllText(path), @"\n\s*-\s"))
			{
				Match sound = Regex.Match(block, @"^\s*Sound:\s*""?([^""\r\n]+?)""?\s*$", RegexOptions.Multiline);
				if (sound.Success && Regex.IsMatch(block, @"^\s*Loop:\s*false", RegexOptions.Multiline | RegexOptions.IgnoreCase))
					result.Add(sound.Groups[1].Value.Trim().ToLowerInvariant());
			}
			return result;
		}

		private static string ShortName(string path) => Path.GetFileNameWithoutExtension(path).Split(' ')[0].ToLowerInvariant();

		private static string WithoutExtension(string path) => Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path)).Replace('\\', '/');

		private static string Fingerprint(string path)
		{
			using SHA1 sha = SHA1.Create();
			using FileStream stream = File.OpenRead(path);
			return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
		}

		private static Dictionary<string, string> ReadManifest()
		{
			Dictionary<string, string> manifest = new();
			if (!File.Exists(_manifestPath))
				return manifest;

			foreach (string line in File.ReadAllLines(_manifestPath))
			{
				string[] parts = line.Split('\t');
				if (parts.Length == 2)
					manifest[parts[0]] = parts[1];
			}
			return manifest;
		}

		private static void WriteManifest(Dictionary<string, string> manifest)
			=> File.WriteAllLines(_manifestPath, manifest.OrderBy(m => m.Key).Select(m => $"{m.Key}\t{m.Value}"), new UTF8Encoding(false));

		/// <summary>
		/// PCM samples of a WAV file with its format.
		/// </summary>
		private class Wave
		{
			public float[] Samples;
			public int Channels, SampleRate, Bits;
			public bool Float;
			private byte[] _format;

			public static Wave Create(float[] samples, int channels, int sampleRate, int bits)
				=> new() { Samples = samples, Channels = channels, SampleRate = sampleRate, Bits = bits };

			public static Wave Read(string path)
			{
				byte[] bytes = File.ReadAllBytes(path);
				if (bytes.Length < 12 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
					return null;

				Wave wave = new();
				int dataOffset = -1, dataLength = 0;
				for (int pos = 12; pos + 8 <= bytes.Length;)
				{
					string id = Encoding.ASCII.GetString(bytes, pos, 4);
					int size = BitConverter.ToInt32(bytes, pos + 4);
					int body = pos + 8;
					if (id == "fmt ")
					{
						wave._format = bytes.Skip(body).Take(size).ToArray();
						int tag = BitConverter.ToUInt16(bytes, body);
						wave.Channels = BitConverter.ToUInt16(bytes, body + 2);
						wave.SampleRate = BitConverter.ToInt32(bytes, body + 4);
						wave.Bits = BitConverter.ToUInt16(bytes, body + 14);
						if (tag == 0xFFFE && size >= 26)
							tag = BitConverter.ToUInt16(bytes, body + 24);
						if (tag != 1 && tag != 3)
							return null;
						wave.Float = tag == 3;
					}
					else if (id == "data")
					{
						dataOffset = body;
						dataLength = Math.Min(size, bytes.Length - body);
					}
					pos = body + size + (size & 1);
				}

				if (wave._format == null || dataOffset < 0 || wave.Channels == 0)
					return null;
				if (wave.Float ? wave.Bits != 32 : wave.Bits is not (16 or 24 or 32))
					return null;

				int bytesPerSample = wave.Bits / 8;
				int count = dataLength / bytesPerSample / wave.Channels * wave.Channels;
				wave.Samples = new float[count];
				for (int i = 0; i < count; i++)
				{
					int p = dataOffset + i * bytesPerSample;
					wave.Samples[i] = wave.Float ? BitConverter.ToSingle(bytes, p)
						: wave.Bits == 16 ? BitConverter.ToInt16(bytes, p) / 32768f
						: wave.Bits == 24 ? ((bytes[p] | bytes[p + 1] << 8 | (sbyte)bytes[p + 2] << 16)) / 8388608f
						: BitConverter.ToInt32(bytes, p) / 2147483648f;
				}
				return wave;
			}

			public void Write(string path)
			{
				int bytesPerSample = Bits / 8;
				byte[] format = _format ?? CreateFormat();
				int dataLength = Samples.Length * bytesPerSample;

				using FileStream stream = File.Create(path);
				using BinaryWriter writer = new(stream);
				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(4 + 8 + format.Length + (format.Length & 1) + 8 + dataLength + (dataLength & 1));
				writer.Write(Encoding.ASCII.GetBytes("WAVE"));
				writer.Write(Encoding.ASCII.GetBytes("fmt "));
				writer.Write(format.Length);
				writer.Write(format);
				if ((format.Length & 1) == 1)
					writer.Write((byte)0);
				writer.Write(Encoding.ASCII.GetBytes("data"));
				writer.Write(dataLength);
				foreach (float sample in Samples)
				{
					if (Float)
						writer.Write(sample);
					else
					{
						double max = Math.Pow(2, Bits - 1);
						long value = (long)Math.Round(Math.Clamp(sample, -1f, 1f) * max);
						value = Math.Clamp(value, (long)-max, (long)max - 1);
						if (Bits == 16)
							writer.Write((short)value);
						else if (Bits == 24)
						{
							writer.Write((byte)(value & 0xFF));
							writer.Write((byte)((value >> 8) & 0xFF));
							writer.Write((byte)((value >> 16) & 0xFF));
						}
						else
							writer.Write((int)value);
					}
				}
				if ((dataLength & 1) == 1)
					writer.Write((byte)0);
			}

			private byte[] CreateFormat()
			{
				using MemoryStream stream = new();
				using BinaryWriter writer = new(stream);
				int blockAlign = Channels * Bits / 8;
				writer.Write((ushort)1);
				writer.Write((ushort)Channels);
				writer.Write(SampleRate);
				writer.Write(SampleRate * blockAlign);
				writer.Write((ushort)blockAlign);
				writer.Write((ushort)Bits);
				return stream.ToArray();
			}
		}
	}
}
