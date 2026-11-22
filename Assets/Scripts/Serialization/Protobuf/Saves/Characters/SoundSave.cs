using ProtoBuf;

namespace Game.Serialization.Protobuf.Snapshots.Characters
{
	[ProtoContract(SkipConstructor = true, ImplicitFields = ImplicitFields.AllFields)]
	public class SoundSave : ComponentSave
	{
		public bool AnnounceWalls { get; set; }
		public float WalkVolume { get; set; }

		[ProtoMember(100)]
		public string CollisionVoice { get; set; }

		[ProtoMember(101)]
		public string DoorPinchVoice { get; set; }
	}
}
