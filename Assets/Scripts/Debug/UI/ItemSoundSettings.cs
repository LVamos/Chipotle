using Game.Audio;
using Game.Controls;
using Game.Entities.Items;
using Game.UI;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using UnityEngine;

namespace Game.Debug.UI
{
	/// <summary>
	/// Debug menus for the collision sound, the collision cutscene and the volume of an item type, available in the editor only.
	/// Changes apply to all items of the type at once and are written to the items YAML file.
	/// </summary>
	public class ItemSoundSettings : MonoBehaviour
	{
		/// <summary>
		/// Lets the player choose an object before him and opens its sound settings.
		/// </summary>
		public static void Open(List<Item> items)
		{
			if (!Application.isEditor)
				return;

			if (items.Count == 0)
			{
				ScreenReader.Speak("Před tebou není žádný objekt", true);
				return;
			}

			if (items.Count == 1)
			{
				ShowMain(items[0]);
				return;
			}

			List<List<string>> names = items.Select(i => new List<string> { $"{i.Name.Friendly} {i.Name.Inner}" }).ToList();
			WindowHandler.Menu(CreateMenu(names, "Který objekt?", 0, option =>
			{
				if (option >= 0)
					Later(() => ShowMain(items[option]));
			}));
		}

		private static void ShowMain(Item item, int index = 0)
		{
			if (ItemFactory.HasOwnClass(item.Type))
			{
				ScreenReader.Speak($"Typ {item.Type} má zvuky nastavené v kódu, tady je změnit nejde", true);
				return;
			}

			List<List<string>> options = new()
			{
				new() { "Zvuk: " + (item.CollisionSound ?? "žádný") },
				new() { "Scéna: " + (item.CollisionCutscene ?? "žádná") },
				new() { "Hlasitost: " + FormatVolume(item.Volume) }
			};
			WindowHandler.Menu(CreateMenu(options, $"Zvukové nastavení typu {item.Type}", index, option =>
			{
				switch (option)
				{
					case 0: Later(() => ShowSoundList(item, false)); break;
					case 1: Later(() => ShowSoundList(item, true)); break;
					case 2: Later(() => ShowVolume(item)); break;
				}
			}));
		}

		/// <summary>
		/// Lists the sounds or the cutscenes; each plays when the cursor moves to it, Enter assigns it.
		/// </summary>
		private static void ShowSoundList(Item item, bool cutscenes)
		{
			int added = Sounds.LoadClips(true);
			if (added > 0)
				Logger.LogInfo("Načteny nové zvuky", added.ToString());

			string none = cutscenes ? "žádná" : "výchozí";
			List<string> names = Sounds.GetSoundNames(cutscenes);
			names.Insert(0, none);
			string current = cutscenes ? item.CollisionCutscene : item.CollisionSound;
			int index = Math.Max(0, names.FindIndex(n => string.Equals(n, current, StringComparison.OrdinalIgnoreCase)));

			MenuParameters parameters = CreateMenu(
				names.Select(n => new List<string> { n }).ToList(),
				cutscenes ? "Vyber scénu" : "Vyber zvuk",
				index,
				option =>
				{
					StopPreview();
					if (option >= 0)
					{
						string chosen = option == 0 ? null : names[option];
						if (cutscenes)
							Apply(item, item.CollisionSound, chosen, item.Volume);
						else
							Apply(item, chosen, item.CollisionCutscene, item.Volume);
					}
					Later(() => ShowMain(item, cutscenes ? 1 : 0));
				},
				option =>
				{
					StopPreview();
					if (option > 0)
						_preview = cutscenes ? Sounds.Play2d(names[option], item.Volume) : item.PlayAtPlayerSide(names[option], item.Volume);
				});
			WindowHandler.Menu(parameters);
		}

		private static void ShowVolume(Item item)
		{
			GameObject obj = new("Item volume window");
			VolumeWindow window = obj.AddComponent<VolumeWindow>();
			window.Setup(item);
			WindowHandler.OpenModalWindow(window);
		}

		/// <summary>
		/// Changes the volume of an item type with the up and down arrows while its collision sound or cutscene plays in a loop.
		/// Enter keeps the volume, Escape returns the previous one.
		/// </summary>
		private class VolumeWindow : VirtualWindow
		{
			private Item _item;
			private float _volume, _original;
			private AudioSource _loop;
			private bool _done;

			public void Setup(Item item)
			{
				_item = item;
				_volume = _original = item.Volume;
				Initialize();
			}

			protected override void AddShortcuts()
			{
				base.AddShortcuts();
				AddShortcut(CommandId.MenuPreviousItem, () => Change(.01f));
				AddShortcut(CommandId.MenuNextItem, () => Change(-.01f));
				AddShortcut(CommandId.MenuActivateItem, () => Finish(true));
				AddShortcut(CommandId.MenuQuit, () => Finish(false));
			}

			public override void OnActivate()
			{
				base.OnActivate();
				ScreenReader.Speak($"Hlasitost {FormatVolume(_volume)}, šipkami nahoru a dolů měníš, Enter uloží, Escape vrátí", true);

				string cutscene = _item.CollisionCutscene;
				string sound = _item.CollisionSound;
				if (!string.IsNullOrEmpty(cutscene))
					_loop = Sounds.Play2d(cutscene, _volume, true);
				else if (!string.IsNullOrEmpty(sound))
					_loop = _item.PlayAtPlayerSide(sound, _volume, true);
				else
					ScreenReader.Speak("Objekt nemá zvuk ani scénu", false);
			}

			private void Change(float step)
			{
				_volume = Mathf.Clamp01((float)Math.Round(_volume + step, 2));
				if (_loop != null)
					_loop.volume = _volume;
				ScreenReader.Speak(FormatVolume(_volume), true);
			}

			private void Finish(bool keep)
			{
				if (_done)
					return;

				_done = true;
				if (_loop != null)
					_loop.Stop();
				if (keep && !Mathf.Approximately(_volume, _original))
					Apply(_item, _item.CollisionSound, _item.CollisionCutscene, _volume);
				Close();
				Item item = _item;
				Later(() => ShowMain(item, 2));
			}
		}

		/// <summary>
		/// Changes the settings of all items of the type, of the items created later, and in the items YAML file.
		/// </summary>
		private static void Apply(Item item, string sound, string cutscene, float volume)
		{
			string type = item.Type;
			string yamlSound = string.Equals(sound, Settings.DefaultCollisionSound, StringComparison.OrdinalIgnoreCase) && !item.Passable ? null : sound;
			foreach (Item i in World.GetItems().Where(i => i.Type == type))
				i.SetCollisionSettings(yamlSound, cutscene, volume);
			ItemFactory.SetCollisionSettings(type, yamlSound, cutscene, volume);

			try
			{
				WriteYaml(type, yamlSound, cutscene, volume);
				ScreenReader.Speak("Uloženo", true);
			}
			catch (Exception e)
			{
				Logger.LogError("Zvukové nastavení objektu se nepodařilo uložit", e.ToString());
				ScreenReader.Speak("Uložení se nepovedlo", true);
			}
		}

		/// <summary>
		/// Rewrites only the lines of the collision sound, collision cutscene and volume in the block of the type; the rest of the file stays as it is.
		/// </summary>
		private static void WriteYaml(string type, string sound, string cutscene, float volume)
		{
			string expected = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", MainScript.ItemsPath + ".yaml"));
			string path = Directory.EnumerateFiles(Path.GetDirectoryName(expected))
				.FirstOrDefault(f => string.Equals(Path.GetFullPath(f), expected, StringComparison.OrdinalIgnoreCase)) ?? expected;
			string text = File.ReadAllText(path);
			string newline = text.Contains("\r\n") ? "\r\n" : "\n";
			List<string> lines = text.Replace("\r\n", "\n").Split('\n').ToList();

			Regex typeLine = new(@"^\s*-\s*Type:\s*""?(.*?)""?\s*$");
			int start = lines.FindIndex(l => typeLine.Match(l) is { Success: true } m && m.Groups[1].Value == type);
			if (start < 0)
			{
				while (lines.Count > 0 && lines[^1].Trim().Length == 0)
					lines.RemoveAt(lines.Count - 1);
				lines.Add(string.Empty);
				lines.Add($"  - Type: \"{type}\"");
				start = lines.Count - 1;
			}

			int end = start + 1;
			while (end < lines.Count && !typeLine.IsMatch(lines[end]))
				end++;

			SetLine("CollisionSound", sound == null ? null : $"\"{sound}\"");
			SetLine("CollisionCutscene", cutscene == null ? null : $"\"{cutscene}\"");
			SetLine("Volume", Mathf.Approximately(volume, 1) ? null : FormatVolume(volume));

			File.WriteAllText(path, string.Join(newline, lines));
#if UNITY_EDITOR
			// Unity does not notice files changed during play mode; a cold start would read the old asset.
			UnityEditor.AssetDatabase.ImportAsset("Assets" + path.Substring(Application.dataPath.Length).Replace('\\', '/'), UnityEditor.ImportAssetOptions.ForceSynchronousImport);
#endif

			void SetLine(string key, string value)
			{
				Regex keyLine = new($@"^\s*{key}:");
				int index = lines.FindIndex(start + 1, end - start - 1, l => keyLine.IsMatch(l));
				if (index >= 0)
				{
					if (value == null)
					{
						lines.RemoveAt(index);
						end--;
					}
					else
						lines[index] = $"    {key}: {value}";
					return;
				}

				if (value == null)
					return;

				int insertAt = end;
				while (insertAt > start + 1 && lines[insertAt - 1].Trim().Length == 0)
					insertAt--;
				lines.Insert(insertAt, $"    {key}: {value}");
				end++;
			}
		}

		private static string FormatVolume(float volume) => volume.ToString("0.0#", CultureInfo.InvariantCulture);

		private static AudioSource _preview;

		private static void StopPreview()
		{
			if (_preview != null && _preview.isPlaying)
				_preview.Stop();
			_preview = null;
		}

		private static MenuParameters CreateMenu(List<List<string>> items, string intro, int index, Action<int> closed, Action<int> selected = null)
			=> new(
				items,
				intro,
				wrappingAllowed: false,
				menuClosed: closed,
				defaultIndex: index,
				itemSelected: selected);

		/// <summary>
		/// Runs the action in the next frame, after the closing menu has given the focus back to the game window.
		/// </summary>
		private static void Later(Action action)
		{
			if (_runner == null)
				_runner = new GameObject(nameof(ItemSoundSettings)).AddComponent<ItemSoundSettings>();
			_runner.StartCoroutine(NextFrame(action));
		}

		private static ItemSoundSettings _runner;

		private static IEnumerator NextFrame(Action action)
		{
			yield return null;
			action();
		}
	}
}
