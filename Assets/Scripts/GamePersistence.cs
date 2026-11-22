using Game.Audio;
using Game.Serialization.Protobuf;
using Game.Terrain;
using Game.UI;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

using UnityEngine;

namespace Game
{
	public static class GamePersistence
	{
		public static XDocument OpenMap()
		{
			string mapPath = Path.Combine(MainScript.MapPath, Settings.MapName).Replace("\\", "/");
			TextAsset mapAsset = Resources.Load<TextAsset>(mapPath);
			return XDocument.Parse(mapAsset.text);
		}

		/// <summary>
		/// Starts the menu for selecting a predefined save and loads the selected save into memory.
		/// </summary>
		/// <remarks>for testing purposes only.</remarks>
		public static void LoadNamedSave()
		{
			List<string> saves = null;

			if (Directory.Exists(MainScript.PredefinedSavesPath))
			{
				saves =
					Directory.GetDirectories(MainScript.PredefinedSavesPath).ToList();
			}

			if (saves.IsNullOrEmpty())
			{
				ScreenReader.Speak("Žádný sejvy tady nevidim.");
				return;
			}

			List<List<string>> items =
				saves.Select(s => new List<string> { Path.GetFileName(s) })
					.ToList();

			WindowHandler.Menu(new(
				items,
				"Kterej sejv chceš načíst?",
				menuClosed: index => LoadSelectedSave(saves, index),
				deleteItem: index => DeleteSave(saves, index)));
		}

		private static bool DeleteSave(List<string> saves, int index)
		{
			try
			{
				Directory.Delete(saves[index], true);
				File.Delete(saves[index] + ".meta");
				saves.RemoveAt(index);
				return true;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				ScreenReader.Speak("Sejv se nepodařilo smazat", true);
				return false;
			}
		}

		private static void LoadSelectedSave(List<string> saves, int index)
		{
			if (index == -1)
			{
				ScreenReader.Speak("Tak nic");
				return;
			}

			Sounds.StopAllSounds(0);
			string path = Path.Combine(saves[index], "game.sav");
			LoadGame(path);
			ScreenReader.Speak("Načteno.");
		}


		/// <summary>
		/// Saves the game state to the default file.
		/// </summary>
		public static void SaveGame()
			=> SaveGame(MainScript.SerializationPath);

		/// <summary>
		/// Saves sttate of the game into a specified binary file.
		/// </summary>
		/// <param name="path">Location of the save</param>
		/// <remarks>Used for testing purposes only. Allows creation of predefined saves.</remarks>
		public static void SaveGame(string path)
		{
			GameSave save = World.CreateSave();
			FileStream stream = null;
			using (stream = File.Create(path))
			{
				ProtoBuf.Serializer.Serialize(stream, save);
			}
			stream?.Close();
		}

		public static void CreateNamedSave()
		{
			List<string> saves = Directory.Exists(MainScript.PredefinedSavesPath)
				? Directory.GetDirectories(MainScript.PredefinedSavesPath).ToList()
				: new();

			List<List<string>> items = saves.Select(s => new List<string> { Path.GetFileName(s) }).ToList();
			items.Add(new() { "Nový sejv" });

			WindowHandler.Menu(new(
				items,
				"Kam chceš uložit hru?",
				menuClosed: index => OnSaveSelected(saves, index),
				deleteItem: index => index < saves.Count && DeleteSave(saves, index)));
		}

		private static void OnSaveSelected(List<string> saves, int index)
		{
			if (index == -1)
				ScreenReader.Speak("Tak nic");
			else if (index == saves.Count)
				WindowHandler.InputBox("Název sejvu", "Uložit hru", string.Empty, SaveNamed);
			else
				SaveNamed(Path.GetFileName(saves[index]));
		}

		private static void SaveNamed(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				ScreenReader.Speak("Tak nic");
				return;
			}

			if (!Directory.Exists(MainScript.PredefinedSavesPath))
				Directory.CreateDirectory(MainScript.PredefinedSavesPath);
			string path = Path.Combine(MainScript.PredefinedSavesPath, name);
			if (!Directory.Exists(path))
				Directory.CreateDirectory(path);

			path = Path.Combine(path, "game.sav");
			SaveGame(path);
			ScreenReader.Speak("uloženo");
		}

		/// <summary>
		/// Loads a saved game state from default path.
		/// </summary>
		public static void LoadGame()
			=> LoadGame(MainScript.SerializationPath);

		/// <summary>
		/// Loads a saved game state from the specified binary file.
		/// </summary>
		/// <param name="path">Path to the saved game state</param>
		/// <remarks>Used just for testing purposes. Allows opening predefined saves.</remarks>
		public static void LoadGame(string path)
		{
			GameManager.LoadGame();
			GameSave save = null;
			TileMap map = null;

			try
			{
				if (!File.Exists(path))
					MainScript.Terminate($"Nevidím soubor {MainScript.SerializationPath}. Že ty ses v tom hrabal?");

				XDocument document = OpenMap();
				List<XElement> zoneNodes = document.Root.Element("localities").Elements("locality").ToList();
				map = TileMap.Create(zoneNodes);
				FileStream stream = null;

				using (stream = File.OpenRead(path))
				{
					save = ProtoBuf.Serializer.Deserialize<GameSave>(stream);
				}
			}
			catch (ProtoBuf.ProtoException e)
			{
				MainScript.OnError(e);
				MainScript.Terminate($"Nepodařilo se načíst hru. Soubor {MainScript.SerializationPath} je v nesprávném formátu.");
			}
			catch (Exception e)
			{
				MainScript.OnError(e);
			}

			World.ApplySave(save, map);
		}

	}
}
