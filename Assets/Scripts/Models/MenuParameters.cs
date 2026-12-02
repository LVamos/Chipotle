using System;
using System.Collections.Generic;

public class MenuParameters
{
	public bool SayItemAtStartup { get; }
	public List<List<string>> Items { get; }
	public string IntroText { get; }
	public string Divider { get; }
	public int SearchIndex { get; }
	public bool WrappingAllowed { get; }
	public string IntroSound { get; }
	public string OutroSound { get; }
	public string SelectionSound { get; }
	public string WrapDownSound { get; }
	public string WrapUpSound { get; }
	public string UpperEdgeSound { get; }
	public string LowerEdgeSound { get; }
	public Action<int> MenuClosed { get; }
	public Func<int, bool> DeleteItem { get; }
	public int DefaultIndex { get; }

	/// <summary>
	/// Called with the index of each item the cursor moves to.
	/// </summary>
	public Action<int> ItemSelected { get; }

	public MenuParameters(
		List<List<string>> items,
		string introText = null,
		string divider = " ",
		int searchIndex = 0,
		bool wrappingAllowed = true,
		string introSound = null,
		string outroSound = null,
		string selectionSound = null,
		string wrapDownSound = null,
		string wrapUpSound = null,
		string upperEdgeSound = null,
		string lowerEdgeSound = null,
		Action<int> menuClosed = null,
		int defaultIndex = 0,
		bool sayItemAtStartup = true,
		Func<int, bool> deleteItem = null,
		Action<int> itemSelected = null
		)
	{
		Items = items;
		IntroText = introText;
		Divider = divider;
		SearchIndex = searchIndex;
		WrappingAllowed = wrappingAllowed;
		IntroSound = introSound;
		OutroSound = outroSound;
		SelectionSound = selectionSound;
		WrapDownSound = wrapDownSound;
		WrapUpSound = wrapUpSound;
		UpperEdgeSound = upperEdgeSound;
		LowerEdgeSound = lowerEdgeSound;
		MenuClosed = menuClosed;
		DefaultIndex = defaultIndex;
		SayItemAtStartup = sayItemAtStartup;
		DeleteItem = deleteItem;
		ItemSelected = itemSelected;
	}
}
