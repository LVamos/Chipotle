using Game.Entities.Characters.Components;

namespace Game.Entities.Characters.Tuttle
{
	/// <summary>
	/// Controls the sound output of the Tuttle NPC
	/// </summary>
	public class TuttleSound : Sound
	{
		/// <summary>
		/// Constructor
		/// </summary>
		public override void Initialize()
		{
			base.Initialize();
			_walkVolume = .2f;
		}
	}
}
