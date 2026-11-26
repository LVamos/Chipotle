using Game.Audio;

using System.Collections.Generic;

namespace Game.Models
{
	/// <summary>
	/// Definition of a sound emitter loaded from emitters.yaml.
	/// </summary>
	public class YamlEmitterModel
	{
		public string Name { get; set; }
		public string Sound { get; set; }
		public float Volume { get; set; } = 1;
		public bool Loop { get; set; } = true;
		public EmitterMode Mode { get; set; }

		/// <summary>
		/// Position for the Fixed mode: "x, y, height".
		/// </summary>
		public string Position { get; set; }

		/// <summary>
		/// Base of the movement space: "x1, y1, x2, y2". Alternative to <see cref="Zone"/>.
		/// </summary>
		public string Area { get; set; }

		/// <summary>
		/// Zone whose rectangle is the base of the movement space. Alternative to <see cref="Area"/>.
		/// </summary>
		public string Zone { get; set; }

		public float MinHeight { get; set; }
		public float MaxHeight { get; set; }

		/// <summary>
		/// Constant flying speed in m/s; when missing, each flight gets a random speed between <see cref="MinSpeed"/> and <see cref="MaxSpeed"/>.
		/// </summary>
		public float? Speed { get; set; }
		public float? MinSpeed { get; set; }
		public float? MaxSpeed { get; set; }

		/// <summary>
		/// Pause between one-shot plays, or time between jumps of a looping sound, in seconds.
		/// </summary>
		public float MinInterval { get; set; }
		public float MaxInterval { get; set; }

		/// <summary>
		/// Horizontal distance from the player that the Jumping and Flying positions keep, in meters.
		/// </summary>
		public float? MinPlayerDistance { get; set; }
		public float? MaxPlayerDistance { get; set; }

		/// <summary>
		/// Farthest distance at which the emitter plays, in meters.
		/// </summary>
		public float? HearingDistance { get; set; }
	}

	public class YamlEmittersModel
	{
		public List<YamlEmitterModel> Emitters { get; set; }
	}
}
