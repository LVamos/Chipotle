using Game.Audio;
using Game.Entities.Characters;
using Game.Mapping.Saves;
using Game.Messaging.Commands.Physics;
using Game.Messaging.Events.Movement;
using Game.Messaging.Events.Physics;
using Game.Serialization.Protobuf.Snapshots.Entities.Items;
using Game.Serialization.Protobuf.Snapshots.Entities.Items.Items;
using Game.Terrain;
using Game.UI;



using System;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;

using Message = Game.Messaging.Message;
using Rectangle = Game.Terrain.Rectangle;

namespace Game.Entities.Items
{
	/// <summary>
	/// Represents the car of the Detective Chipotle NPC.
	/// </summary>

	public class ChipotlesCar : Item
	{
		public override void Restore(ItemSave save)
		{
			base.Restore(save);
			if (save is not ChipotlesCarSave data)
				return;

			// Collect visited zones
			_visitedZones = data.VisitedZones?
				.Select(World.GetZone)
				.ToHashSet() ?? new();

			_allowedDestinations = data.AllowedDestinations ?? new();
			_descriptionID = data.DescriptionID;
			Moved = data.Moved;
		}

		public override ItemSave Export()
		{
			var save = base.Export().ToChipotlesCarSave();

			// Save visited zones
			if (_visitedZones.IsNullOrEmpty())
				save.VisitedZones = null;
			else save.VisitedZones = _visitedZones
				.Select(z => z.Name.Inner)
				.ToHashSet();

			save.AllowedDestinations = !_allowedDestinations.IsNullOrEmpty() ? new(_allowedDestinations) : null;
			save.Moved = Moved;

			return save;
		}

		/// <summary>
		/// Indicates if the object has moved at least once.
		/// </summary>
		public bool Moved;

		/// <summary>
		/// Returns enumeration of zones where the car can ride.
		/// </summary>
		public IEnumerable<Zone> AllowedDestinations
		{
			get
			{
				_allowedDestinations ??= new();

				return _allowedDestinations.Select(World.GetZone);
			}
		}

		/// <summary>
		/// Backing field for AllowedDestinations.
		/// </summary>
		protected HashSet<string> _allowedDestinations;

		/// <summary>
		/// List of all zones visited by the object.
		/// </summary>
		protected HashSet<Zone> _visitedZones = new();

		/// <summary>
		/// Maps all possible movements among zones.
		/// </summary>
		private readonly Dictionary<string, Vector2> _destinations = new(
StringComparer.InvariantCultureIgnoreCase) // zone inner name/rectangle coordinates
		{
			["ulice p1"] = new(1787.1f, 1102), // at Christine's
			["ulice h1"] = new(1543.4f, 1058.9f), // At the pub
			["ulice s1"] = new(1350.1f, 962), // In safe distance from Sweeney's house
			["příjezdová cesta w1"] = new(1032.7f, 1031.1f), // At a fence
			["ulice v1"] = new(2006, 1097), // On park place next to Vanilla crunch
			["asfaltka c1"] = new(1208, 986) // At the edge of "cesta c1"
		};

		/// <summary>
		/// constructor
		/// </summary>
		/// <param name="name">Inner and public name of the object</param>
		/// <param name="area">Coordinates of the area that the object occupies</param>

		public override void Initialize(
			Name name,
			Rectangle? area,
			string type,
			bool decorative,
			bool pickable,
			bool usable,
			bool passable = false,
			string collisionSound = null,
			string actionSound = null,
			string loopSound = null,
			string cutscene = null,
			bool usableOnce = false,
			bool audibleOverWalls = true,
			float volume = 1,
			bool stopWhenPlayerMoves = false,
			bool quickActionsAllowed = false,
			string pickingSound = null,
			string placingSound = null,
			List<string> usableWith = null,
			bool acousticObstacle = false,
			string collisionCutscene = null
			)
		{
			base.Initialize(
				name: name,
				area: area,
				type: type,
				decorative: decorative,
				pickable: pickable,
				usable,
				passable,
				stopWhenPlayerMoves: true,
				acousticObstacle: acousticObstacle);

			_allowedDestinations = new();
		}

		/// <summary>
		/// Reference to the Detective Chipotle NPC
		/// </summary>

		private Character Player => World.Player;

		/// <summary>
		/// List of all zones visited by the object
		/// </summary>
		public IReadOnlyCollection<Zone> VisitedZones => _visitedZones;

		/// <summary>
		/// Reference to the Tuttle NPC
		/// </summary>

		private Character _tuttle
			=> World.GetCharacter("tuttle");

		/// <summary>
		/// List of all crutial object in the Walsch's area
		/// </summary>
		private readonly string[] _walshItems =
				{"louže w1", "tělo w1", "hadice w1", "popelnice w1", "prkno w1", "lavička w1"};

		/// <summary>
		/// Runs a message handler for the specified message.
		/// </summary>
		/// <param name="message">The message to be handled</param>
		protected override void HandleMessage(Message message)
		{
			switch (message)
			{
				case MoveChipotlesCar m: OnMoveChipotlesCar(m); break;
				case UnblockZone ul: OnUnblockZone(ul); break;
				default: base.HandleMessage(message); break;
			}
		}

		/// <summary>
		/// Moves the object to the specified position.
		/// </summary>
		/// <param name="target">Coordinates of the target location</param>
		protected override void Move(Rectangle target)
		{
			foreach (Zone zone in Zones)
				zone.TakeMessage(new ItemLeftZone(this, this, zone));

			base.Move(target);

			_zones = new();
			foreach (Zone zone in World.GetZones(_area.Value))
			{
				zone.TakeMessage(new ItemAppearedInZone(this, this, zone));
				_zones.Add(zone.Name.Inner);
			}

			ChipotlesCarMoved message = new(this, target);
			Player.TakeMessage(message);
			_tuttle.TakeMessage(message);
		}

		/// <summary>
		/// Processes the UseObject message.
		/// </summary>
		/// <param name="message">The message to be processed</param>
		protected override void OnUseObjects(UseObjects message)
		{
			base.OnUseObjects(message);

			// When it's not allowed to use the car, play a knocking sound.
			bool onDriveWay = _zones.Contains("příjezdová cesta w1");
			bool walschAreaDone = WalshItemsUsed() && WalshAreaExplored();
			bool onAsphaltRoad = Zones.Any(l => l.Name.Inner == "asfaltka c1");

			if (onDriveWay && !Moved && !walschAreaDone
				|| onAsphaltRoad && !CarsonsBenchesUsed())
			{
				Cutscene.Play(this, "DrumOnCar");
				return;
			}

			// If player didn't leave Walsh area but used required objects and went through all area
			if (!Moved && WalshItemsUsed() && WalshAreaExplored())
			{
				AllowDestination(World.GetZone("ulice p1"));
				DestinationMenu("cs20");
				AllowDestination(World.GetZone("příjezdová cesta w1"));
				return;
			}

			DestinationMenu(); // Let player seldct destination.
		}

		/// <summary>
		/// Makes the specified zone accessible.
		/// </summary>
		/// <param name="destination">The zone to be allowed</param>
		private void AllowDestination(Zone destination)
		{
			if (!AllowedDestinations.Any(d => d == destination))
				_allowedDestinations.Add(destination.Name.Inner);
		}

		/// <summary>
		/// Checks if some of the Carsons's bench (lavička c1 or lavička c2) objects was used.
		/// </summary>
		/// <returns>
		/// True if some of the Carsons's bench (lavička c1 or lavička c2) objects was used
		/// </returns>
		private bool CarsonsBenchesUsed()
			=> World.GetItemsByType("lavice u carsona")
				.Any(o => o.Used);

		/// <summary>
		/// Launches a menu from which the player selects the location he wants to go to. Then a
		/// cutscene is played.
		/// </summary>
		/// <param name="preferredCutscene">Name of a cutscene to be played.</param>
		/// <remarks>If the preferredCutscene is'n.t defined a default one is played.</remarks>
		private void DestinationMenu(string preferredCutscene = null)
		{
			if (_allowedDestinations.IsNullOrEmpty())
				throw new InvalidOperationException("No allowed destinations.");

			string cutscene;
			if (string.IsNullOrEmpty(preferredCutscene))
				cutscene = IsChipotleAlone() ? "cs37" : "cs36";
			else
				cutscene = preferredCutscene;

			Dictionary<string, Zone> destinations = new();
			foreach (string indexedName in _allowedDestinations.Where(d => !_zones.Contains(d)))
			{
				Zone l = World.GetZone(indexedName);
				destinations[l.Name.Friendly] = l;
			}

			if (destinations.Count == 0)
			{
				Cutscene.Play(this, "DrumOnCar");
				return;
			}

			if (destinations.Count == 1)
			{
				Move(destinations.First().Value, cutscene);
				return;
			}

			List<List<string>> items =
				destinations.Keys.ToArray()
					.Select(k => new List<string>() { k })
					.ToList();
			WindowHandler.Menu(new(items, "Kam chceš jet?", menuClosed: (item) =>
			{
				if (item >= 0)
					Move(destinations[items[item][0]], cutscene);
			}));
		}

		/// <summary>
		/// Checks if the Detective Chipotle and Tuttle NPC are in the same zone.
		/// </summary>
		/// <returns>True if the Detective Chipotle and Tuttle NPC are in the same zone</returns>
		private bool IsChipotleAlone()
			=> !SameZone(_tuttle);

		/// <summary>
		/// Moves the object to the specified position and plays a cutscene.
		/// </summary>
		/// <param name="target">Coordinate sof the target location</param>
		/// <param name="cutscene">Name of the cutscene to be played</param>
		private void Move(Rectangle target, string cutscene)
		{
			Cutscene.Play(this, cutscene);
			Move(target);
			Moved = true;
		}

		/// <summary>
		/// Moves the object to the specified zone.
		/// </summary>
		/// <param name="zone">Inner name of the target zone</param>
		/// <remarks>
		/// The exact target location is taken from the _destinations dictionary. The movement is
		/// allowed only if the specified zone is in the _allowedDestinations hash set.
		/// </remarks>
		/// <completionlist cref="_destinations"/>
		private void Move(Zone zone)
		{
			Vector2 point = _destinations[zone.Name.Inner];
			Rectangle area = Rectangle.FromCenter(point, _area.Value.Height, _area.Value.Width);
			Move(area);
		}

		/// <summary>
		/// Moves the object to the specified zone.
		/// </summary>
		/// <param name="zone">Inner name of the target zone</param>
		/// <param name="cutscene">Name of a cutscene to be played</param>
		/// <remarks>
		/// The exact target location is taken from the _destinations dictionary. The movement is
		/// allowed only if the specified zone is in the _allowedDestinations hash set. If no
		/// cutscene is defined then a predefined alternative is played.
		/// </remarks>
		private void Move(Zone zone, string cutscene)
			=> Move(Rectangle.FromCenter(_destinations[zone.Name.Inner], _area.Value.Height, _area.Value.Width), cutscene);

		/// <summary>
		/// Processes the MoveChipotlesCar message.
		/// </summary>
		/// <param name="message">The message to be processed</param>
		private void OnMoveChipotlesCar(MoveChipotlesCar message)
			=> Move(message.Destination);

		/// <summary>
		/// Processes the UnblockZone message.
		/// </summary>
		/// <param name="message">The message to be processed</param>
		private void OnUnblockZone(UnblockZone message)
		{
			if (!_allowedDestinations.Contains(message.Zone.Name.Inner))
				_allowedDestinations.Add(message.Zone.Name.Inner);
		}

		/// <summary>
		/// Checks if all the Walsch's area was explored.
		/// </summary>
		/// <returns>True if all the Walsch's area was explored</returns>
		private bool WalshAreaExplored()
			=>
				Player.VisitedZones.Where(l => l.Name.Inner.ToLower().Contains("w1"))
				.Count() == 15;

		/// <summary>
		/// Checks if all crutial objects in Walsch's area were used.
		/// </summary>
		/// <returns>True if all crutial objects in Walsch's area were used</returns>
		private bool WalshItemsUsed()
		{
			foreach (string itemName in _walshItems)
			{
				Item item = World.GetItem(itemName);
				if (item != null && !item.Used)
					return false;
			}
			return true;
		}
	}
}