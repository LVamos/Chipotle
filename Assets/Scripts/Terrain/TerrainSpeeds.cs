using System.Collections.Generic;

namespace Game.Terrain
{
	public static class TerrainSpeeds
	{
		/// <summary>
		/// Duration of one step on the terrain, in milliseconds.
		/// </summary>
		private static readonly Dictionary<TerrainType, int> _speeds = new()
		{
			[TerrainType.Grass] = 500,
			[TerrainType.Linoleum] = 400,
			[TerrainType.Carpet] = 400,
			[TerrainType.Gravel] = 453,
			[TerrainType.Asphalt] = 400,
			[TerrainType.Cobblestones] = 430,
			[TerrainType.Tiles] = 400,
			[TerrainType.Wood] = 400,
			[TerrainType.Mud] = 740,
			[TerrainType.Puddle] = 450,
			[TerrainType.Concrete] = 400,
			[TerrainType.Clay] = 460,
			[TerrainType.Bush] = 970
		};

		public static int GetWalkSpeed(this TerrainType terrain)
			=> _speeds[terrain];
	}
}
