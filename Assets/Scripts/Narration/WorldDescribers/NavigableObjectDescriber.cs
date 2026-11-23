using Game.Models;

using System.Collections.Generic;

namespace Game.Narration.WorldDescribers
{
	public abstract class NavigableObjectDescriber
	{
		public abstract List<string> GetDescriptions(List<NavigableObjectInfo> records);

		public abstract List<string> GetStructuredDescription(NavigableObjectInfo info);


		public abstract List<List<string>> GetStructuredDescriptions(List<NavigableObjectInfo> records);

		public string GetDescription(NavigableObjectInfo record)
		{
			List<string> result = GetStructuredDescription(record);
			return string.Join(' ', result);
		}

		/// <summary>
		/// Generates a text representation of the specified distance in Czech.
		/// </summary>
		/// <returns>The text representation of the specified distance</returns>
		protected string GetDistanceDescription(NavigableObjectInfo info)
			=> World.GetDistanceDescription(info.Distance, info.ObserverStepLength);
	}
}
