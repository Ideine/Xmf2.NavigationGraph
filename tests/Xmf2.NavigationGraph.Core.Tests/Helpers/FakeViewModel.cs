using Xmf2.NavigationGraph.Core.Interfaces;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

public sealed class FakeViewModel : IViewModel
{
	private volatile bool _disposed;

	public FakeViewModel(string name)
	{
		Name = name;
	}

	public string Name { get; }

	public string Screen => Name.Split('#')[0];

	public bool Disposed => _disposed;

	public void Dispose() => _disposed = true;

	public override string ToString() => Disposed ? $"{Name} (disposed)" : Name;
}
