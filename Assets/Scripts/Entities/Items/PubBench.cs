using Game.Entities.Characters;
using Game.Messaging.Commands.Physics;



using System.Collections.Generic;

using Rectangle = Game.Terrain.Rectangle;

namespace Game.Entities.Items
{
    /// <summary>
    /// Represents a table in the pub (výčep h1) zone.
    /// </summary>

    public class PubBench : Item
    {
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
                name,
                area,
                type,
                decorative,
                pickable,
                usable,
                passable,
                acousticObstacle: acousticObstacle);
        }

        /// <summary>
        /// Processes the UseObject message.
        /// </summary>
        /// <param name="message">The message to be processed</param>
        protected override void OnUseObjects(UseObjects message)
        {
            Character tuttle = World.GetCharacter("tuttle");

            if (
                !World.GetZone("ulice h1").IsItHere(tuttle)
                && !SameZone(tuttle)
            )
                _cutscene = "cs24";
            else
                _cutscene = "cs25";

            base.OnUseObjects(message);
        }
    }
}