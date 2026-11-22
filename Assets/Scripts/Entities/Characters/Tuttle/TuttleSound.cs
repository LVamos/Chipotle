using Game.Entities.Characters.Components;
using Game.Messaging.Commands.Characters;

using Message = Game.Messaging.Message;

namespace Game.Entities.Characters.Tuttle
{
	/// <summary>
	/// Controls the sound output of the Tuttle NPC
	/// </summary>
	public class TuttleSound : Sound
	{
		/// <summary>
		/// A sound played when Tuttle gets pinched in a door by another NPC.
		/// </summary>
		protected const string _doorPinchSound = "TuttleHitByDoor";

		/// <summary>
		/// Constructor
		/// </summary>
		public override void Initialize()
		{
			base.Initialize();
			_walkVolume = .2f;
		}

		/// <summary>
		/// Runs a message handler for the specified message.
		/// </summary>
		/// <param name="message">The message to be handled</param>
		protected override void HandleMessage(Message message)
		{
			switch (message)
			{
				case ReactToPinchingInDoor r: OnReactToPinchingInDoor(r); break;
				default: base.HandleMessage(message); break;
			}
		}

		/// <summary>
		/// Handles the ReactOnPinchingInDoor message.
		/// </summary>
		/// <param name="message">The message to be processed</param>
		protected void OnReactToPinchingInDoor(ReactToPinchingInDoor message)
			=> PlayVoice(_doorPinchSound);
	}
}
