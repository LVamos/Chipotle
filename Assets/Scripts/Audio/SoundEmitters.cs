using Game.Models;
using Game.Serialization;
using Game.Terrain;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

using UnityEngine;

using Object = UnityEngine.Object;

namespace Game.Audio
{
	/// <summary>
	/// Loads sound emitter definitions and keeps the emitters of the current world.
	/// </summary>
	public static class SoundEmitters
	{
		private static string EmittersPath => Path.Combine(MainScript.SoundPath, "emitters").Replace("\\", "/");

		private static List<YamlEmitterModel> _definitions = new();
		private static readonly Dictionary<string, SoundEmitter> _emitters = new(StringComparer.OrdinalIgnoreCase);

		public static IEnumerable<SoundEmitter> All => _emitters.Values;

		public static SoundEmitter Get(string name) => _emitters.TryGetValue(name, out SoundEmitter emitter) ? emitter : null;

		public static void Load()
		{
			YamlHelper.LoadFromResources(EmittersPath, out YamlEmittersModel model);
			_definitions = model?.Emitters ?? new();

			foreach (YamlEmitterModel definition in _definitions)
				Validate(definition);

			string duplicate = _definitions.GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1)?.Key;
			if (duplicate != null)
				throw new InvalidOperationException($"Duplicate sound emitter: {duplicate}.");
		}

		/// <summary>
		/// Creates the emitters of a new or loaded world; the zones must already exist.
		/// </summary>
		public static void CreateAll()
		{
			DestroyAll();

			foreach (YamlEmitterModel definition in _definitions)
			{
				GameObject obj = new($"Sound emitter {definition.Name}");
				SoundEmitter emitter = obj.AddComponent<SoundEmitter>();
				Bounds space = definition.Mode == EmitterMode.Fixed ? default : GetSpace(definition);
				Vector3 position = definition.Mode == EmitterMode.Fixed ? ParsePosition(definition) : default;
				emitter.Initialize(definition, space, position);
				_emitters.Add(definition.Name, emitter);
			}
		}

		public static void DestroyAll()
		{
			foreach (SoundEmitter emitter in _emitters.Values)
			{
				if (emitter != null)
					Object.Destroy(emitter.gameObject);
			}
			_emitters.Clear();
		}

		private static void Validate(YamlEmitterModel d)
		{
			if (string.IsNullOrWhiteSpace(d.Name))
				throw new InvalidOperationException("Sound emitter without a name.");
			if (string.IsNullOrWhiteSpace(d.Sound))
				throw Error(d, "missing Sound");
			if (d.MinInterval < 0 || d.MaxInterval < d.MinInterval)
				throw Error(d, "invalid MinInterval or MaxInterval");
			if (d.HearingDistance is <= 0)
				throw Error(d, "HearingDistance must be positive");

			if (d.MinPlayerDistance is < 0 || d.MaxPlayerDistance < (d.MinPlayerDistance ?? 0))
				throw Error(d, "invalid MinPlayerDistance or MaxPlayerDistance");

			if (d.Mode == EmitterMode.Fixed)
			{
				if (d.MinPlayerDistance != null || d.MaxPlayerDistance != null)
					throw Error(d, "Fixed mode can't use MinPlayerDistance or MaxPlayerDistance");
				if (string.IsNullOrWhiteSpace(d.Position))
					throw Error(d, "Fixed mode requires Position");
				ParsePosition(d);
				return;
			}

			if (string.IsNullOrWhiteSpace(d.Area) == string.IsNullOrWhiteSpace(d.Zone))
				throw Error(d, "exactly one of Area and Zone is required");
			if (d.MaxHeight < d.MinHeight)
				throw Error(d, "MaxHeight is lower than MinHeight");

			if (d.Mode == EmitterMode.Jumping && d.Loop && d.MaxInterval <= 0)
				throw Error(d, "a jumping loop requires MaxInterval");

			if (d.Mode == EmitterMode.Flying)
			{
				bool constant = d.Speed is > 0;
				bool range = d.MinSpeed is > 0 && d.MaxSpeed >= d.MinSpeed;
				if (!constant && !range)
					throw Error(d, "Flying mode requires Speed or MinSpeed and MaxSpeed");
			}
		}

		private static Exception Error(YamlEmitterModel d, string problem)
			=> new InvalidOperationException($"Sound emitter {d.Name}: {problem}.");

		private static Vector3 ParsePosition(YamlEmitterModel d)
		{
			float[] values = d.Position
				.Split(',')
				.Select(v => float.Parse(v.Trim(), CultureInfo.InvariantCulture))
				.ToArray();
			if (values.Length != 3)
				throw Error(d, "Position must be \"x, y, height\"");

			return new(values[0], values[2], values[1]);
		}

		private static Bounds GetSpace(YamlEmitterModel d)
		{
			Rectangle area;
			if (!string.IsNullOrWhiteSpace(d.Zone))
			{
				Zone zone = World.GetZone(d.Zone) ?? throw Error(d, $"unknown zone {d.Zone}");
				area = zone.Area.Value;
			}
			else area = new Rectangle(d.Area);

			Bounds space = new();
			space.SetMinMax(
				new(area.MinX, d.MinHeight, area.MinY),
				new(area.MaxX, d.MaxHeight, area.MaxY));
			return space;
		}
	}
}
