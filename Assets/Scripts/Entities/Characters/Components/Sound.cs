using Game.Audio;
using Game.Mapping.Saves;
using Game.Messaging;
using Game.Messaging.Commands.Characters;
using Game.Messaging.Events.Characters;
using Game.Messaging.Events.Movement;
using Game.Messaging.Events.Physics;
using Game.Serialization.Protobuf.Snapshots.Characters;
using Game.Terrain;

using System;
using System.Collections;

using UnityEngine;

namespace Game.Entities.Characters.Components
{
	/// <summary>
	/// Controls the sound output of an NPC.
	/// </summary>
	public class Sound : CharacterComponent
	{
		public override void Restore(ComponentSave save)
		{
			if (save is not SoundSave data)
				return;

			base.Restore(data);
			_announceWalls = data.AnnounceWalls;
			if (data.CollisionVoice != null)
				CollisionVoice = data.CollisionVoice;
			if (data.DoorPinchVoice != null)
				DoorPinchVoice = data.DoorPinchVoice;
		}

		public override ComponentSave Export()
		{
			var save = base.Export().ToSoundSave();
			save.AnnounceWalls = _announceWalls;
			save.CollisionVoice = CollisionVoice;
			save.DoorPinchVoice = DoorPinchVoice;
			return save;
		}

		/// <summary>
		/// Adjusts the volume of an audio source over a specified duration to a target volume.
		/// </summary>
		/// <param name="source">An audio source to be adjusted</param>
		/// <param name="duration">Duration of the adjustment</param>
		/// <param name="targetVolume">Target volume</param>
		protected void AdjustVolume(AudioSource source, float duration, float targetVolume)
		{
			if (targetVolume == source.volume)
				return;

			StartCoroutine(Ajust());

			IEnumerator Ajust()
			{
				float startVolume = source.volume;

				for (float t = 0; t < duration; t += Time.deltaTime)
				{
					source.volume = Mathf.Lerp(startVolume, targetVolume, t / duration);
					yield return null;
				}
				source.volume = targetVolume;

				if (targetVolume <= 0)
					source.Stop();
			}
		}

		protected bool _announceWalls;

		/// <summary>
		/// Converts a string list to a CSV string.
		/// </summary>
		/// <param name="stringList">The string list to be formatted</param>
		/// <param name="addAnd">Specifies if last two items should by separated with " a " conjunction.</param>
		/// <returns>CSV string</returns>
		protected string FormatStringList(string[] stringList, bool addAnd = false)
		{
			int count = stringList.Length;
			if (count == 1)
				return stringList[0];

			if (count > 2)
			{
				for (int i = 0; i < count - 2; i++)
					stringList[i] += ", ";
			}

			stringList[count - 2] += addAnd ? " a " : ", ";
			return string.Join(string.Empty, stringList);
		}

		private static bool TooFarFromPlayer(Vector2 position)
			=> World.Player != null && Vector2.Distance(position, World.Player.Center) > Settings.MaxStepDistance;

		protected string GetStepSoundName(Vector2 position)
		{
			TerrainType terrain = World.Map[position].Terrain;
			if (terrain == TerrainType.Wall)
				return "hitwall";

			string terrainName = Enum.GetName(terrain.GetType(), terrain);
			return "movstep" + terrainName;
		}

		/// <summary>
		/// Plays a foot step sound according to current terrain.
		/// </summary>
		/// <param name="position">A 2d vector</param>
		/// <param name="obstacle">Type of an obstacle blocking the sound</param>
		protected virtual void PlayStep(Vector2 position, ObstacleType obstacle = ObstacleType.None)
		{
			if (obstacle == ObstacleType.Far || TooFarFromPlayer(position))
				return;

			string sound = GetStepSoundName(position);
			AudioSource source = null;

			// Set attenuation parameters
			float volume = Settings.WalkVolume;
			Vector3 position3d = position.ToVector3(Settings.FootStepHeight);
			if (obstacle is not ObstacleType.None and not ObstacleType.IndirectPath)
			{
				volume = Sounds.GetVolumeByObstacle(obstacle, Settings.WalkVolume, Settings.WalkVolume * 2);
				source = Sounds.Play(sound, position3d, volume);
				Sounds.SetLowPass(source, obstacle);
			}
			else
				source = Sounds.Play(sound, position3d, volume);
			source.minDistance = 5;

			AnnounceWall(position);
		}

		/// <summary>
		/// How many step intervals without a step end the walk.
		/// </summary>
		private const float WalkEndFactor = 1.2f;

		/// <summary>
		/// Step duration used when the step message doesn't contain it.
		/// </summary>
		private const float DefaultStepDuration = .5f;

		private int _stepsInWalk;
		private float _lastStepTime = float.NegativeInfinity;
		private Coroutine _closingStep;

		/// <summary>
		/// Counts the steps of the current walk. If the walk ends after the first step, the other foot is brought alongside,
		/// so the closing step is played.
		/// </summary>
		/// <param name="stepDuration">Duration of the step in seconds; 0 if unknown</param>
		/// <param name="playClosingStep">Plays the closing step</param>
		protected void RegisterStep(float stepDuration, Action playClosingStep)
		{
			float interval = stepDuration > 0 ? stepDuration : DefaultStepDuration;
			float now = Time.time;
			_stepsInWalk = now - _lastStepTime > interval * WalkEndFactor ? 1 : _stepsInWalk + 1;
			_lastStepTime = now;

			if (_closingStep != null)
				StopCoroutine(_closingStep);
			_closingStep = _stepsInWalk == 1 ? StartCoroutine(PlayClosingStep(interval * WalkEndFactor, playClosingStep)) : null;
		}

		private IEnumerator PlayClosingStep(float delay, Action playClosingStep)
		{
			yield return new WaitForSeconds(delay);
			_closingStep = null;
			_stepsInWalk = 0;
			_lastStepTime = float.NegativeInfinity;
			playClosingStep();
		}

		/// <summary>
		/// Voice the NPC answers with when the player bumps into it; null for none.
		/// </summary>
		public string CollisionVoice { get; set; }

		/// <summary>
		/// Voice the NPC answers with when it gets pinched in a door; null for none.
		/// </summary>
		public string DoorPinchVoice { get; set; }

		/// <summary>
		/// Reacts to the player bumping into the NPC.
		/// </summary>
		protected virtual void OnObjectsCollided(ObjectsCollided message)
		{
			if (message.Sender != World.Player)
				return;

			Sounds.Play("movcrashdefault", transform.position, Settings.CharacterVolume);
		}

		protected override void HandleMessage(Message message)
		{
			switch (message)
			{
				case ObjectsCollided m: OnObjectsCollided(m); break;
				case ReactToCollision m: OnReactToCollision(m); break;
				case ReactToPinchingInDoor m: OnReactToPinchingInDoor(m); break;
				case PositionChanged m: OnPositionChanged(m); break;
				default: base.HandleMessage(message); break;
			}
		}

		/// <summary>
		/// Plays the step of the NPC and lets its voice follow it.
		/// </summary>
		protected virtual void OnPositionChanged(PositionChanged message)
		{
			SlideVoice(message);
			if (message.Silently)
				return;

			Vector2 position = message.TargetPosition.Center;
			ObstacleType obstacle = message.Obstacle;
			PlayStep(position, obstacle);
			RegisterStep(message.StepDuration, () => PlayStep(position, obstacle));
		}

		protected virtual void OnReactToPinchingInDoor(ReactToPinchingInDoor message)
		{
			if (!string.IsNullOrEmpty(DoorPinchVoice))
				PlayVoice(DoorPinchVoice);
		}

		protected virtual void OnReactToCollision(ReactToCollision message)
		{
			if (string.IsNullOrEmpty(CollisionVoice))
				return;

			PlayVoice(CollisionVoice);
			if (_voice != null && _voice.clip != null)
				InnerMessage(new CollisionVoicePlayed(this, Mathf.CeilToInt(_voice.clip.length * 1000)));
		}

		/// <summary>
		/// Speech of the NPC; it moves with the NPC when it walks.
		/// </summary>
		private AudioSource _voice;

		private Vector3 _voiceSlideSource, _voiceSlideTarget;

		/// <summary>
		/// Time elapsed since the voice slide started, in seconds; negative when no slide is running.
		/// </summary>
		private float _voiceSlideTime = -1;

		/// <summary>
		/// How long the voice takes to slide from one step to the next, in seconds.
		/// </summary>
		private const float _voiceSlideDuration = .5f;

		protected void PlayVoice(string sound)
			=> _voice = Sounds.Play(sound, transform.position, Settings.CharacterVolume);

		/// <summary>
		/// Lets the voice of the NPC follow its step.
		/// </summary>
		protected void SlideVoice(PositionChanged message)
		{
			if (_voice == null || !_voice.isPlaying || message.SourcePosition == null)
				return;

			float height = transform.localScale.y;
			_voiceSlideSource = message.SourcePosition.Value.Center.ToVector3(height);
			_voiceSlideTarget = message.TargetPosition.Center.ToVector3(height);
			_voiceSlideTime = 0;
		}

		public override void GameUpdate()
		{
			base.GameUpdate();
			if (_voiceSlideTime < 0 || _voice == null || !_voice.isPlaying)
				return;

			_voiceSlideTime += Time.deltaTime;
			_voice.transform.position = Vector3.Lerp(_voiceSlideSource, _voiceSlideTarget, _voiceSlideTime / _voiceSlideDuration);
			if (_voiceSlideTime >= _voiceSlideDuration)
				_voiceSlideTime = -1;
		}

		protected void AnnounceWall(Vector2 position)
		{
			TerrainType terrain = World.Map[position].Terrain;
			if (terrain == TerrainType.Wall && _announceWalls)
				ScreenReader.Speak("zeď");
		}
	}
}