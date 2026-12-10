using System;
using System.Collections.Generic;
using System.Linq;
using Xmf2.NavigationGraph.Droid;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

public sealed class HostActivity { }

public sealed class OtherActivity { }

//an activity instance: the extras of its intent and its own fragment manager
public sealed class ActivityModel
{
	public ActivityModel(Type type, string hostKey, bool hasFragmentStartKey, FakeFragmentManager manager, bool isABaseFragmentActivity = false)
	{
		Type = type;
		HostKey = hostKey;
		HasFragmentStartKey = hasFragmentStartKey;
		Manager = manager;
		IsABaseFragmentActivity = isABaseFragmentActivity;
	}

	public Type Type { get; }

	//its own hooks synchronize it and it has a fragment container (IFragmentActivity); otherwise an AppCompatActivity like the LoginActivity of Idelink, that only hosts dialogs
	public bool IsABaseFragmentActivity { get; }

	//ActivityPushOperation puts it in the intent of every activity NavigationGraph starts: null for an activity started outside NavigationGraph
	public string HostKey { get; }

	//only for an activity started with the screens pushed with it
	public bool HasFragmentStartKey { get; }

	public FakeFragmentManager Manager { get; }
}

//the stack of one host activity (ActivityInnerStack), as NavigationStack hands it to UpdateFragments: kept screens, popped ones (top first), pushed ones, dialogs over them.
//The glue of NavigationStack, the operations and BaseFragmentActivity is mirrored here: the planner, the host state and the routing are the real code.
public sealed class FragmentHostModel
{
	private readonly FragmentHostRegistry<object> _registry = new();
	private readonly List<object> _otherHosts = new();
	private int _created;
	private bool _hostStopped;
	private ActivityModel _launcher;
	private string[] _intentPushes;
	private readonly List<ActivityModel> _activitiesOver = new();
	private readonly List<ActivityModel> _otherActivities = new();
	private readonly Dictionary<string, DialogInstance> _heldDialogs = new();

	public FragmentHostModel(bool startedWithAScreen = true, bool disposesDestroyedFragments = true, bool hostIsABaseFragmentActivity = true)
	{
		Activity = new ActivityModel(typeof(HostActivity), _registry.Register(this), startedWithAScreen, new FakeFragmentManager(disposesDestroyedFragments), hostIsABaseFragmentActivity);
	}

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
		FragmentHostModel host = new(startedWithAScreen: screens.Length > 0);
		host._launcher = host.Other(typeof(OtherActivity), hostKey: null);
		host._intentPushes = host.Push(screens);
		host.Stack = host._intentPushes.ToList();
		return host;
	}

	//BaseFragmentActivity.OnCreate without saved state runs the push of its intent; the lifecycle callbacks run for every activity
	public void CreateHost()
	{
		_launcher = null;
		Callback(HostCallback.Created);
		if (Activity.IsABaseFragmentActivity && Activity.HasFragmentStartKey)
		{
			Execute(new List<string>(), _intentPushes, runNow: true);
		}

		Callback(HostCallback.PreStarted);
		Resume();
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

	//an activity pushed by NavigationGraph has the key of its own stack; one started outside NavigationGraph (picker, camera) has no key
	public ActivityModel PushActivity(Type type, bool withItsOwnNavigationKey = false, bool stopsTheHost = true)
	{
		ActivityModel activity = Other(type, withItsOwnNavigationKey ? RegisterOtherHost() : null);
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
			if (Activity.IsABaseFragmentActivity)
			{
				Synchronize(Activity, recreated: false);
			}

			Callback(HostCallback.PreStarted);
		}

		Resume();
	}

	//onActivitySaveInstanceState runs before androidx saves the fragments, BaseFragmentActivity.OnSaveInstanceState after
	public void SaveState()
	{
		Callback(HostCallback.SaveInstanceState);
		Manager.SaveState();
		if (Activity.IsABaseFragmentActivity)
		{
			StateSaved(Activity);
		}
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

		Callback(HostCallback.Recreated);
		if (Activity.IsABaseFragmentActivity)
		{
			Synchronize(Activity, recreated: true);
		}

		Callback(HostCallback.PreStarted);
		Resume();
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
		else
		{
			State.DeferPushes(new[] { tag });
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

	private ActivityModel Other(Type type, string hostKey)
	{
		ActivityModel activity = new(type, hostKey, hasFragmentStartKey: false, new FakeFragmentManager());
		_otherActivities.Add(activity);
		return activity;
	}

	private string RegisterOtherHost()
	{
		object otherHost = new();
		_otherHosts.Add(otherHost);
		return _registry.Register(otherHost);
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

	private bool Hosts(ActivityModel activity) => _registry.Hosts(activity.HostKey, this);

	//FragmentPopOperation, FragmentPushOperation and MergedFragmentPopPushOperation: the pops and pushes aimed at a host that is not the current activity wait for it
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
			State.DeferPushes(pushed);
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
		LastOperations = FragmentTransactionPlanner.Plan(kept, popped.Where(x => !IsDialog(x)).ToList(), pushed, activity.Manager.IsManaged, activity.Manager.IsDestroyed);
		Commit(activity.Manager, runNow);
	}

	//NavigationStack.Synchronize: BaseFragmentActivity.OnCreate from a saved state (recreated), OnRestart, and OnResume while operations wait for the host
	private void Synchronize(ActivityModel activity, bool recreated)
	{
		if (!Hosts(activity))
		{
			return;
		}

		List<string> popped = State.TakePopped();
		List<string> deferredDialogs = State.TakeDeferredPushes().Where(IsDialog).ToList();
		foreach (string dialog in popped.Where(IsDialog))
		{
			Dismiss(activity.Manager, dialog);
		}

		if (activity.IsABaseFragmentActivity)
		{
			LastOperations = FragmentTransactionPlanner.PlanSynchronization(Stack, popped.Where(x => !IsDialog(x)).ToList(), activity.Manager.IsManaged, activity.Manager.IsDestroyed);
			Commit(activity.Manager, runNow: true);
		}

		foreach (FragmentOperation<string> operation in FragmentTransactionPlanner.PlanDialogs(Dialogs.Select(x => x.Tag).ToList(), deferredDialogs, recreated, activity.Manager.IsManaged, x => _heldDialogs[x].Destroyed))
		{
			if (operation.Kind == FragmentOperationKind.Recreate)
			{
				RecreateDialog(operation.Fragment);
			}

			activity.Manager.Show(_heldDialogs[operation.Fragment]);
		}
	}

	private void SynchronizeIfDeferred(ActivityModel activity)
	{
		if (Hosts(activity) && State.HasDeferredOperations)
		{
			Synchronize(activity, recreated: false);
		}
	}

	//onActivityResumed runs within the base OnResume of the activity, before the hook of BaseFragmentActivity
	private void Resume()
	{
		Callback(HostCallback.Resumed);
		if (Activity.IsABaseFragmentActivity)
		{
			SynchronizeIfDeferred(Activity);
		}
	}

	//NavigationStack.OnLifecycle: the activity lifecycle callbacks of the library
	private void Callback(HostCallback callback)
	{
		switch (HostCallbacks.Synchronization(callback, Activity.IsABaseFragmentActivity))
		{
			case HostSynchronization.AfterRecreation:
				Synchronize(Activity, recreated: true);
				break;
			case HostSynchronization.IfDeferred:
				SynchronizeIfDeferred(Activity);
				break;
			case HostSynchronization.ForgetRemovals:
				StateSaved(Activity);
				break;
		}
	}

	private void StateSaved(ActivityModel activity)
	{
		if (Hosts(activity))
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

	//DialogFragmentInnerStack.RecreateFragment: a new instance from the factory with the same tag and route, whose BaseDialogFragment.OnCreate finds the view model
	private void RecreateDialog(string tag)
	{
		DialogInstance recreated = _heldDialogs[tag].Restore();
		recreated.ViewModel = ViewModelLocatorService<FakeViewModel>.Instance.GetViewModel(recreated.Route);
		_heldDialogs[tag] = recreated;
		Dialogs[Dialogs.FindIndex(x => x.Tag == tag)] = recreated;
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
