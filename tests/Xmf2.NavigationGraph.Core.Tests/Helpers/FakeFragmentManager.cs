using System.Collections.Generic;
using System.Linq;
using Xmf2.NavigationGraph.Droid;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

//follows androidx.fragment 1.8: a detached fragment stays managed with its state, a replaced or removed one outside the back stack is destroyed (and disposed by the Idelink fragments)
public sealed class FakeFragmentManager
{
	private readonly Dictionary<string, bool> _attachedByFragment = new();
	private readonly List<string> _attachOrder = new();
	private readonly HashSet<string> _destroyed = new();

	public List<string> Problems { get; } = new();

	public IReadOnlyCollection<string> Managed => _attachedByFragment.Keys;

	public IReadOnlyList<string> Attached => _attachOrder.Where(x => _attachedByFragment.TryGetValue(x, out bool attached) && attached).ToList();

	public int SavedFragmentCount => _attachedByFragment.Count;

	public bool IsManaged(string fragment) => _attachedByFragment.ContainsKey(fragment);

	internal void Apply(IEnumerable<FragmentOperation<string>> operations)
	{
		foreach (FragmentOperation<string> operation in operations)
		{
			string fragment = operation.Fragment;
			switch (operation.Kind)
			{
				case FragmentOperationKind.Remove:
					if (_attachedByFragment.Remove(fragment))
					{
						_destroyed.Add(fragment);
					}

					break;
				case FragmentOperationKind.Detach:
					if (Usable(operation, "would flag it detached for good: it could never be added again"))
					{
						_attachedByFragment[fragment] = false;
					}

					break;
				case FragmentOperationKind.Attach:
					if (Usable(operation, "is a no-op: blank screen"))
					{
						_attachedByFragment[fragment] = true;
						_attachOrder.Remove(fragment);
						_attachOrder.Add(fragment);
					}

					break;
				case FragmentOperationKind.Replace:
					if (_destroyed.Contains(fragment))
					{
						Problems.Add($"{operation}: re-adds a destroyed, hence disposed, fragment");
						break;
					}

					if (_attachedByFragment.TryGetValue(fragment, out bool attached) && !attached)
					{
						Problems.Add($"{operation}: a detached fragment is not added back by Replace, blank screen");
						break;
					}

					foreach (string other in Attached.Where(x => x != fragment).ToList())
					{
						_attachedByFragment.Remove(other);
						_destroyed.Add(other);
					}

					_attachedByFragment[fragment] = true;
					_attachOrder.Remove(fragment);
					_attachOrder.Add(fragment);
					break;
			}
		}
	}

	private bool Usable(FragmentOperation<string> operation, string unmanagedConsequence)
	{
		if (_destroyed.Contains(operation.Fragment))
		{
			Problems.Add($"{operation}: uses a destroyed, hence disposed, fragment");
			return false;
		}

		if (!IsManaged(operation.Fragment))
		{
			Problems.Add($"{operation}: the fragment is not in the fragment manager, the operation {unmanagedConsequence}");
			return false;
		}

		return true;
	}
}
