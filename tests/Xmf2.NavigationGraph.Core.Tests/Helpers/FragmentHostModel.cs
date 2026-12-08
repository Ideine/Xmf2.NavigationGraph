using System;
using System.Collections.Generic;
using System.Linq;
using Xmf2.NavigationGraph.Droid;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

//the fragment stack of one host activity, as NavigationStack hands it to UpdateFragments: kept screens, popped ones (top first), pushed ones
public sealed class FragmentHostModel
{
	private int _created;

	public List<string> Stack { get; private set; } = new();

	public FakeFragmentManager Manager { get; } = new();

	internal List<FragmentOperation<string>> LastOperations { get; private set; } = new();

	public string[] Navigate(int popCount, params string[] screens) => Navigate(popCount, screens, Manager.Apply);

	//CommitAllowingStateLoss only schedules the transaction: the next navigation can be planned before it runs
	public string[] NavigateBeforeTheTransactionRuns(int popCount, params string[] screens) => Navigate(popCount, screens, Manager.Commit);

	//the presenter could not reach the host activity (another activity was current): the screen is in the stack, never in the fragment manager
	public string PushWithoutTransaction(string screen) => Navigate(0, new[] { screen }, commit: null)[0];

	public List<string> Problems()
	{
		List<string> problems = new(Manager.Problems);

		List<string> outsideStack = Manager.Managed.Except(Stack).ToList();
		if (outsideStack.Count > 0)
		{
			problems.Add($"fragments kept while out of the stack: {string.Join(", ", outsideStack)}");
		}

		string expectedTop = Stack.LastOrDefault(Manager.IsManaged);
		List<string> expectedAttached = expectedTop == null ? new List<string>() : new List<string> { expectedTop };
		if (!Manager.Attached.SequenceEqual(expectedAttached))
		{
			problems.Add($"displayed [{string.Join(", ", Manager.Attached)}] instead of [{string.Join(", ", expectedAttached)}] for stack [{string.Join(", ", Stack)}]");
		}

		return problems;
	}

	private string[] Navigate(int popCount, string[] screens, Action<List<FragmentOperation<string>>> commit)
	{
		string[] pushed = screens.Select(x => $"{x}#{++_created}").ToArray();
		List<string> kept = Stack.Take(Stack.Count - popCount).ToList();
		List<string> popped = Stack.Skip(kept.Count).Reverse().ToList();

		if (commit != null)
		{
			LastOperations = FragmentTransactionPlanner.Plan(kept, popped, pushed, Manager.IsManaged, Manager.IsDisposed);
			commit(LastOperations);
		}

		Stack = kept.Concat(pushed).ToList();
		return pushed;
	}
}
