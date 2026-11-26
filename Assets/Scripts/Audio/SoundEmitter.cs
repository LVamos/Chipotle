using Game.Models;

using System.Collections;

using UnityEngine;

namespace Game.Audio
{
	/// <summary>
	/// Plays a sound at a point of the world that the player can't find or touch. The point can stay, jump or fly.
	/// </summary>
	public class SoundEmitter : MonoBehaviour
	{
		private const float DefaultHearingDistance = 100;
		private const float SpeedOfSound = 343;
		private const float ResimulationDistance = .5f;
		private const float FadeDuration = .5f;
		private const float JumpFadeDuration = .15f;
		private const float FlightSmoothTime = 1;
		private const float TargetReachedDistance = .3f;
		private const float PitchSmoothing = 8;
		private const int PlacementAttempts = 30;

		private YamlEmitterModel _definition;
		private Bounds _space;
		private float _hearingDistance;

		private AudioSource _source;
		private int _generation;
		private Vector3 _lastSimulatedPosition;
		private float _nextPlayTime;
		private Coroutine _jump;

		private Vector3 _target;
		private float _speed;
		private Vector3 _velocity;
		private float _pitch = 1;

		public string Name => _definition.Name;

		public void
			Initialize(YamlEmitterModel definition, Bounds space, Vector3 position)
		{
			_definition = definition;
			_space = space;
			_hearingDistance = definition.HearingDistance ?? DefaultHearingDistance;
			transform.position = definition.Mode == EmitterMode.Fixed ? position : RandomPoint();
			if (definition.Mode == EmitterMode.Flying)
				PickTarget();
		}

		private void Update()
		{
			if (_definition == null || !World.WorldActive || Camera.main == null)
				return;

			if (_definition.Mode == EmitterMode.Flying)
				Fly();

			Vector3 listener = Camera.main.transform.position;
			bool audible = Vector3.Distance(listener, transform.position) <= _hearingDistance;

			if (!audible)
			{
				Stop(FadeDuration);
				return;
			}

			if (_definition.Loop)
				UpdateLoop();
			else UpdateOneShot();

			if (!Playing)
				return;

			_source.transform.position = transform.position;
			UpdateDoppler(listener);
			ResimulateIfMoved();
		}

		private bool Playing => _source != null && Sounds.GetGeneration(_source) == _generation;

		private void UpdateLoop()
		{
			if (!Playing)
				Play(true);

			if (_definition.Mode == EmitterMode.Jumping && _jump == null && Time.time >= _nextPlayTime)
				_jump = StartCoroutine(JumpLoop());
		}

		private void UpdateOneShot()
		{
			if ((Playing && _source.isPlaying) || Time.time < _nextPlayTime)
				return;

			if (_definition.Mode == EmitterMode.Jumping)
				transform.position = RandomPoint();
			Play(false);
		}

		private void Play(bool loop)
		{
			_source = Sounds.Play(_definition.Sound, transform.position, _definition.Volume, loop, loop, FadeDuration, $"emitter {_definition.Name}");
			_generation = Sounds.GetGeneration(_source);
			_lastSimulatedPosition = transform.position;
			_pitch = 1;

			float clipLength = !loop && _source.clip != null ? _source.clip.length : 0;
			_nextPlayTime = Time.time + clipLength + NextInterval();
		}

		private float NextInterval() => Random.Range(_definition.MinInterval, _definition.MaxInterval);

		private IEnumerator JumpLoop()
		{
			Sounds.SlideVolume(_source, JumpFadeDuration, 0, false);
			yield return new WaitForSeconds(JumpFadeDuration);

			if (Playing)
			{
				transform.position = RandomPoint();
				_source.transform.position = transform.position;
				Sounds.Resimulate(_source);
				_lastSimulatedPosition = transform.position;
				Sounds.SlideVolume(_source, JumpFadeDuration, _definition.Volume, false);
			}

			_nextPlayTime = Time.time + NextInterval();
			_jump = null;
		}

		private void Fly()
		{
			if (Vector3.Distance(transform.position, _target) < TargetReachedDistance || !RespectsPlayerDistance(_target))
				PickTarget();

			transform.position = Vector3.SmoothDamp(transform.position, _target, ref _velocity, FlightSmoothTime, _speed);
		}

		private void PickTarget()
		{
			_target = RandomPoint();
			_speed = _definition.Speed ?? Random.Range(_definition.MinSpeed.Value, _definition.MaxSpeed.Value);
		}

		/// <summary>
		/// Returns a random point of the space that keeps the distance from the player; if none is found, the point that misses it the least.
		/// </summary>
		private Vector3 RandomPoint()
		{
			Vector3 best = AnyPoint();
			float bestMiss = PlayerDistanceMiss(best);

			for (int i = 1; i < PlacementAttempts && bestMiss > 0; i++)
			{
				Vector3 point = AnyPoint();
				float miss = PlayerDistanceMiss(point);
				if (miss < bestMiss)
				{
					best = point;
					bestMiss = miss;
				}
			}
			return best;
		}

		private Vector3 AnyPoint()
			=> new(
				Random.Range(_space.min.x, _space.max.x),
				Random.Range(_space.min.y, _space.max.y),
				Random.Range(_space.min.z, _space.max.z));

		private bool RespectsPlayerDistance(Vector3 point) => PlayerDistanceMiss(point) <= 0;

		/// <summary>
		/// How far the point is out of the allowed distance range from the player, in meters; 0 inside it.
		/// </summary>
		private float PlayerDistanceMiss(Vector3 point)
		{
			if (World.Player == null)
				return 0;

			float distance = Vector2.Distance(new(point.x, point.z), World.Player.Center);
			float min = _definition.MinPlayerDistance ?? 0;
			float max = _definition.MaxPlayerDistance ?? float.PositiveInfinity;
			return distance < min ? min - distance : distance > max ? distance - max : 0;
		}

		private void UpdateDoppler(Vector3 listener)
		{
			Vector3 toListener = listener - transform.position;
			float approachSpeed = toListener.sqrMagnitude > .0001f ? Vector3.Dot(_velocity, toListener.normalized) : 0;
			float targetPitch = SpeedOfSound / (SpeedOfSound - Mathf.Clamp(approachSpeed, -100, 100));
			_pitch = Mathf.Lerp(_pitch, targetPitch, 1 - Mathf.Exp(-PitchSmoothing * Time.deltaTime));
			_source.pitch = _pitch;
		}

		private void ResimulateIfMoved()
		{
			if (Vector3.Distance(_lastSimulatedPosition, transform.position) < ResimulationDistance)
				return;

			Sounds.Resimulate(_source);
			_lastSimulatedPosition = transform.position;
		}

		private void Stop(float duration)
		{
			if (_jump != null)
			{
				StopCoroutine(_jump);
				_jump = null;
			}

			if (Playing)
			{
				_source.pitch = 1;
				Sounds.SlideVolume(_source, duration, 0);
			}
			_source = null;
		}

		private void OnDestroy() => Stop(JumpFadeDuration);

		private void OnDrawGizmosSelected()
		{
			Gizmos.DrawWireCube(_space.center, _space.size);
			Gizmos.DrawLine(transform.position, _target);
		}
	}
}
