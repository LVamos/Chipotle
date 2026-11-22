namespace Game.Messaging.Events.Characters
{
	/// <summary>
	/// Tells that an NPC answered a collision with its voice.
	/// </summary>
	public class CollisionVoicePlayed : Message
	{
		/// <summary>
		/// Length of the played voice in milliseconds.
		/// </summary>
		public readonly int Duration;

		public CollisionVoicePlayed(object sender, int duration) : base(sender) => Duration = duration;
	}
}
