using System;
using System.Collections.Generic;
using System.Linq;
using Xmf2.NavigationGraph.Droid;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

//the fragment stack of one host activity, as NavigationStack hands it to UpdateFragments: kept screens, popped ones (top first), pushed ones
public sealed class FragmentHostModel
{
	private int _created;
	private bool _hostIsCurrent = true;
	private readonly List<string> _deferredPops = new();
	private readonly List<string> _removed = new();

	public List<string> Stack { get; private set; } = new();

	public FakeFragmentManager Manager { get; } = new();

	internal List<FragmentOperation<string>> LastOperations { get; private set; } = new();

	public string[] Navigate(int popCount, params string[] screens)
	{
		if (!_hostIsCurrent)
		{
			ReturnToHost();
		}

		return Navigate(popCount, screens, Manager.Apply);
	}

	//CommitAllowingStateLoss only schedules the transaction: the next navigation can be planned before it runs
	public string[] NavigateBeforeTheTransactionRuns(int popCount, params string[] screens) => Navigate(popCount, screens, Manager.Commit);

	//another activity is current (an activity pushed over the host, the camera…): the host fragment manager is not touched until the host comes back
	public string[] NavigateWhileAnotherActivityIsCurrent(int popCount, params string[] screens)
	{
		_hostIsCurrent = false;
		_deferredPops.AddRange(Stack.Skip(Stack.Count - popCount).Reverse());
		return Navigate(popCount, screens, commit: null);
	}

	public void ReturnToHost()
	{
		_hostIsCurrent = true;
		Synchronize();
	}

	public void RecreateActivity()
	{
		Manager.RecreateFromSavedState();
		ReturnToHost();
	}

	public List<string> Problems()
	{
		List<string> problems = new(Manager.Problems);
		if (!_hostIsCurrent)
		{
			return problems;
		}

		List<string> outsideStack = Manager.Managed.Except(Stack).ToList();
		if (outsideStack.Count > 0)
		{
			problems.Add($"fragments kept while out of the stack: {string.Join(", ", outsideStack)}");
		}

		List<string> expectedAttached = Stack.Count == 0 ? new List<string>() : new List<string> { Stack[^1] };
		if (!Manager.Attached.SequenceEqual(expectedAttached))
		{
			problems.Add($"displayed [{string.Join(", ", Manager.Attached)}] instead of [{string.Join(", ", expectedAttached)}] for stack [{string.Join(", ", Stack)}]");
		}

		return problems;
	}

	private void Synchronize()
	{
		List<string> popped = _deferredPops.Concat(_removed).ToList();
		_deferredPops.Clear();
		_removed.Clear();
		LastOperations = FragmentTransactionPlanner.PlanSynchronization(Stack, popped, Manager.IsManaged, Manager.IsDisposed);
		Remember(LastOperations);
		Manager.Apply(LastOperations);
	}

	//a removal may be lost (committed after the state was saved): the synchronization removes again the removed screens the manager still holds
	private void Remember(List<FragmentOperation<string>> operations)
	{
		_removed.AddRange(operations.Where(x => x.Kind == FragmentOperationKind.Remove).Select(x => x.Fragment));
	}

	private string[] Navigate(int popCount, string[] screens, Action<List<FragmentOperation<string>>> commit)
	{
		string[] pushed = screens.Select(x => $"{x}#{++_created}").ToArray();
		List<string> kept = Stack.Take(Stack.Count - popCount).ToList();
		List<string> popped = Stack.Skip(kept.Count).Reverse().ToList();

		if (commit != null)
		{
			LastOperations = FragmentTransactionPlanner.Plan(kept, popped, pushed, Manager.IsManaged, Manager.IsDisposed);
			Remember(LastOperations);
			commit(LastOperations);
		}

		Stack = kept.Concat(pushed).ToList();
		return pushed;
	}
}
