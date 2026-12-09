using System;
using System.Collections.Generic;
using System.Linq;
using Xmf2.NavigationGraph.Droid;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

public sealed class HostActivity { }

public sealed class OtherActivity { }

//an activity instance: the host stack designated by the navigation key of its intent (null without key) and its own fragment manager
public sealed class ActivityModel
{
	public ActivityModel(Type type, object navigationHost, FakeFragmentManager manager)
	{
		Type = type;
		NavigationHost = navigationHost;
		Manager = manager;
	}

	public Type Type { get; }

	public object NavigationHost { get; }

	public FakeFragmentManager Manager { get; }
}

//the stack of one host activity (ActivityInnerStack), as NavigationStack hands it to UpdateFragments: kept screens, popped ones (top first), pushed ones, dialogs over them.
//The glue of NavigationStack, the operations and BaseFragmentActivity is mirrored here: the planner, the host state and the routing are the real code.
public sealed class FragmentHostModel
{
	private int _created;
	private bool _hostStopped;
	private ActivityModel _launcher;
	private string[] _intentPushes;
	private readonly List<ActivityModel> _activitiesOver = new();
	private readonly List<ActivityModel> _otherActivities = new();
	private readonly Dictionary<string, DialogInstance> _heldDialogs = new();

	public FragmentHostModel(bool hostHasNavigationKey = true, bool disposesDestroyedFragments = true)
	{
		Activity = new ActivityModel(typeof(HostActivity), hostHasNavigationKey ? this : null, new FakeFragmentManager(disposesDestroyedFragments));
	}

	public Type ActivityType => typeof(HostActivity);

	public ActivityModel Activity { get; }

	public FakeFragmentManager Manager => Activity.Manager;

	internal FragmentHostState<string> State { get; } = new();

	public List<string> Stack { get; private set; } = new();

	public List<DialogInstance> Dialogs { get; } = new();

	public ActivityModel Current => _launcher ?? (_activitiesOver.Count > 0 ? _activitiesOver[^1] : Activity);

	internal List<FragmentOperation<string>> LastOperations { get; private set; } = new();

	//ActivityPushOperation: the screens pushed with the host travel in its intent until its OnCreate
	public static FragmentHostModel StartedFromAnotherActivity(params string[] screens)
	{
		FragmentHostModel host = new();
		host._launcher = host.Other(typeof(OtherActivity), navigationHost: null);
		host._intentPushes = host.Push(screens);
		host.Stack = host._intentPushes.ToList();
		return host;
	}

	public void CreateHost()
	{
		_launcher = null;
		Execute(new List<string>(), _intentPushes, runNow: true);
	}

	public string[] Navigate(int popCount, params string[] screens)
	{
		if (Current != Activity)
		{
			ReturnToHost();
		}

		return Navigate(popCount, screens, runNow: true);
	}

	//CommitAllowingStateLoss only schedules the transaction: the next navigation can be planned before it runs
	public string[] NavigateBeforeTheTransactionRuns(int popCount, params string[] screens) => Navigate(popCount, screens, runNow: false);

	public string[] NavigateWhileAnotherActivityIsCurrent(int popCount, params string[] screens)
	{
		if (Current == Activity)
		{
			PushActivity(typeof(OtherActivity));
		}

		return NavigateFromTheCurrentActivity(popCount, screens);
	}

	//the operations run with the current activity, as NavigationStack.ApplyActions does: Close(n) from an activity pushed over the host finishes it, then pops n - 1 screens of the host
	public string[] NavigateFromTheCurrentActivity(int popCount, params string[] screens) => Navigate(popCount, screens, runNow: true);

	public ActivityModel PushActivity(Type type, bool withItsOwnNavigationKey = false, bool stopsTheHost = true)
	{
		ActivityModel activity = Other(type, withItsOwnNavigationKey ? new object() : null);
		_activitiesOver.Add(activity);
		_hostStopped |= stopsTheHost;
		return activity;
	}

	public void ReturnToHost()
	{
		_activitiesOver.Clear();
		if (_hostStopped)
		{
			_hostStopped = false;
			Synchronize(Activity);
		}
	}

	//BaseFragmentActivity.OnSaveInstanceState
	public void SaveState()
	{
		Manager.SaveState();
		StateSaved(Activity);
	}

	public void RecreateActivity()
	{
		_activitiesOver.Clear();
		_hostStopped = false;
		Manager.RecreateFromSavedState();
		foreach (DialogInstance dialog in Manager.Dialogs.ToList())
		{
			CreateRestoredDialog(dialog);
		}

		Synchronize(Activity);
	}

	public DialogInstance PushDialog(string screen)
	{
		string tag = Push(new[] { screen })[0];
		string route = $"{tag}/{Guid.NewGuid():N}";
		FakeViewModel viewModel = new(tag);
		ViewModelLocatorService<FakeViewModel>.Instance.AddViewModel(route, viewModel);

		DialogInstance dialog = new(tag, route) { ViewModel = viewModel };
		_heldDialogs[tag] = dialog;
		Dialogs.Add(dialog);

		ActivityModel activity = Current;
		if (Hosts(activity))
		{
			UpdateFragments(activity, new List<string>(), Array.Empty<string>(), runNow: true);
			activity.Manager.Show(dialog);
		}

		return dialog;
	}

	public void CloseDialog()
	{
		DialogInstance dialog = Dialogs[^1];
		Dialogs.RemoveAt(Dialogs.Count - 1);
		Execute(new List<string> { dialog.Tag }, Array.Empty<string>(), runNow: true);
	}

	public List<string> Problems()
	{
		List<string> problems = new(Manager.Problems);
		foreach (ActivityModel other in _otherActivities)
		{
			problems.AddRange(other.Manager.Problems);
			List<string> misplaced = other.Manager.Managed.Concat(other.Manager.Dialogs.Select(x => x.Tag)).ToList();
			if (misplaced.Count > 0)
			{
				problems.Add($"screens of the host held by the fragment manager of another activity ({other.Type.Name}): {string.Join(", ", misplaced)}");
			}
		}

		if (Current != Activity)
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

		List<string> displayedDialogs = Manager.Dialogs.Select(x => x.Tag).ToList();
		List<string> expectedDialogs = Dialogs.Select(x => x.Tag).ToList();
		if (!displayedDialogs.SequenceEqual(expectedDialogs))
		{
			problems.Add($"dialogs displayed [{string.Join(", ", displayedDialogs)}] instead of [{string.Join(", ", expectedDialogs)}]");
		}

		return problems;
	}

	private string[] Push(string[] screens) => screens.Select(x => $"{x}#{++_created}").ToArray();

	private ActivityModel Other(Type type, object navigationHost)
	{
		ActivityModel activity = new(type, navigationHost, new FakeFragmentManager());
		_otherActivities.Add(activity);
		return activity;
	}

	private string[] Navigate(int popCount, string[] screens, bool runNow)
	{
		if (Dialogs.Count > 0)
		{
			throw new InvalidOperationException("the model closes the dialogs before the screens under them");
		}

		string[] pushed = Push(screens);
		List<string> kept = Stack.Take(Stack.Count - popCount).ToList();
		List<string> popped = Stack.Skip(kept.Count).Reverse().ToList();
		Stack = kept.Concat(pushed).ToList();
		Execute(popped, pushed, runNow);
		return pushed;
	}

	private bool Hosts(ActivityModel activity) => FragmentHostRouting.Hosts(activity.NavigationHost, activity.Type, this, ActivityType);

	//FragmentPopOperation, FragmentPushOperation and MergedFragmentPopPushOperation: the pops aimed at a host that is not the current activity wait for it, the pushes are dropped
	private void Execute(List<string> popped, string[] pushed, bool runNow)
	{
		ActivityModel activity = Current;
		if (Hosts(activity))
		{
			UpdateFragments(activity, popped, pushed, runNow);
		}
		else
		{
			State.DeferPops(popped);
			LastOperations = new List<FragmentOperation<string>>();
		}
	}

	private void UpdateFragments(ActivityModel activity, List<string> popped, string[] pushed, bool runNow)
	{
		foreach (string dialog in popped.Where(IsDialog))
		{
			Dismiss(activity.Manager, dialog);
		}

		List<string> kept = Stack.Except(pushed).ToList();
		LastOperations = FragmentTransactionPlanner.Plan(kept, popped.Where(x => !IsDialog(x)).ToList(), pushed, activity.Manager.IsManaged, activity.Manager.IsDisposed);
		Commit(activity.Manager, runNow);
	}

	private void Synchronize(ActivityModel activity)
	{
		if (activity.NavigationHost != this)
		{
			return;
		}

		List<string> popped = State.TakePopped();
		foreach (string dialog in popped.Where(IsDialog))
		{
			Dismiss(activity.Manager, dialog);
		}

		LastOperations = FragmentTransactionPlanner.PlanSynchronization(Stack, popped.Where(x => !IsDialog(x)).ToList(), activity.Manager.IsManaged, activity.Manager.IsDisposed);
		Commit(activity.Manager, runNow: true);
	}

	private void StateSaved(ActivityModel activity)
	{
		if (activity.NavigationHost == this)
		{
			State.StateSaved();
		}
	}

	private void Commit(FakeFragmentManager manager, bool runNow)
	{
		foreach (FragmentOperation<string> removal in LastOperations.Where(x => x.Kind == FragmentOperationKind.Remove))
		{
			State.Removed(removal.Fragment);
		}

		if (runNow)
		{
			manager.Apply(LastOperations);
		}
		else
		{
			manager.Commit(LastOperations);
		}
	}

	private void Dismiss(FakeFragmentManager manager, string dialog)
	{
		if (manager.IsManaged(dialog))
		{
			manager.Dismiss(manager.FindDialog(dialog) ?? _heldDialogs[dialog]);
			State.Removed(dialog);
		}
	}

	//BaseDialogFragment.OnCreate of a dialog the fragment manager restored: its saved route gives back its view model
	private void CreateRestoredDialog(DialogInstance dialog)
	{
		dialog.ViewModel = ViewModelLocatorService<FakeViewModel>.Instance.GetViewModel(dialog.Route);
		if (dialog.ViewModel == null)
		{
			Manager.Dismiss(dialog);
		}
	}

	private bool IsDialog(string fragment) => _heldDialogs.ContainsKey(fragment);
}
