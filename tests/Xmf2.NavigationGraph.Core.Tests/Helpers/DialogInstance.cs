namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

//one Java instance of a BaseDialogFragment: the fragment manager restores a saved dialog as a new instance with the same tag and the route it saved
public sealed class DialogInstance
{
	private static int _created;
	private readonly int _id = System.Threading.Interlocked.Increment(ref _created);

	public DialogInstance(string tag, string route)
	{
		Tag = tag;
		Route = route;
	}

	public string Tag { get; }

	public string Route { get; }

	public FakeViewModel ViewModel { get; set; }

	public bool Destroyed { get; private set; }

	public bool Disposed { get; private set; }

	public DialogInstance Restore() => new(Tag, Route);

	public void Destroy(bool dispose)
	{
		Destroyed = true;
		Disposed = dispose;
	}

	public override string ToString() => $"{Tag} (instance {_id})";
}
