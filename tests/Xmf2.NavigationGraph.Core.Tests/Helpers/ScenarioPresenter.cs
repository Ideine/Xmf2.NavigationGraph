using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xmf2.NavigationGraph.Core.Interfaces;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

//same logic as the iOS and Android NavigationPresenter: create the view models, then either commit and apply the navigation,
//or abandon it and dispose its view models later (10 s on devices)
public sealed class ScenarioPresenter : IPresenterService<FakeViewModel>
{
	public const int CLEANUP_DELAY_MS = 80;

	private readonly Timeline _timeline;
	private readonly List<FakeViewModel> _displayed = new();
	private readonly List<Task> _cleanups = new();
	private Func<Task> _preemptBeforeCommit;
	private int _appClosed;

	public ScenarioPresenter(Timeline timeline)
	{
		_timeline = timeline;
	}

	public int AppClosed => Volatile.Read(ref _appClosed);

	public void PreemptOnceBeforeCommit(Func<Task> preemption) => _preemptBeforeCommit = preemption;

	public async Task UpdateNavigation(NavigationOperation<FakeViewModel> operation, INavigationInProgress navigationInProgress)
	{
		if (operation.Pushes.Count == 0 && operation.Pops.Count == 0)
		{
			_timeline.Write("presenter", "empty operation");
			return;
		}

		string label = string.Join(" ", operation.Pops.Select(x => "-" + x.Instance).Concat(operation.Pushes.Select(x => "+" + x.Instance)));
		_timeline.Write("presenter", $"start [{label}]: creating the view models");

		foreach (var push in operation.Pushes)
		{
			await push.Instance.GetViewModel("");
			_timeline.Write("presenter", $"{push.Instance} => {push.Instance.ViewModelInstance}");
		}

		Func<Task> preemption = Interlocked.Exchange(ref _preemptBeforeCommit, null);
		if (preemption != null)
		{
			_timeline.Write("presenter", $"[{label}] preempted right before TryCommit");
			await preemption();
			_timeline.Write("presenter", $"[{label}] resumes");
		}

		if (!navigationInProgress.TryCommit())
		{
			List<ScreenInstance<FakeViewModel>> abandoned = operation.Pushes.Select(x => x.Instance).ToList();
			_timeline.Write("presenter", $"[{label}] CANCELLED: its view models are disposed in {CLEANUP_DELAY_MS} ms");
			Cleanup(() =>
			{
				foreach (ScreenInstance<FakeViewModel> instance in abandoned)
				{
					FakeViewModel viewModel = instance.ViewModelInstance;
					_timeline.Write("presenter", $"cleanup of [{label}]: dispose {viewModel}{(IsDisplayed(viewModel) ? " WHICH IS DISPLAYED" : "")}");
					viewModel?.Dispose();
				}
			});
			return;
		}

		List<FakeViewModel> popped = new();
		lock (_displayed)
		{
			for (int i = 0 ; i < operation.Pops.Count ; i++)
			{
				popped.Add(_displayed[^1]);
				_displayed.RemoveAt(_displayed.Count - 1);
			}
			foreach (var push in operation.Pushes)
			{
				_displayed.Add(push.Instance.ViewModelInstance);
			}
		}
		_timeline.Write("presenter", $"[{label}] COMMIT => screen [{string.Join(", ", Displayed())}]");

		if (popped.Count > 0)
		{
			Cleanup(() => popped.ForEach(x => x?.Dispose()));
		}
	}

	public void CloseApp()
	{
		Interlocked.Increment(ref _appClosed);
		_timeline.Write("presenter", "CloseApp(): the application closes");
	}

	public FakeViewModel[] Displayed()
	{
		lock (_displayed)
		{
			return _displayed.ToArray();
		}
	}

	public Task[] PendingCleanups()
	{
		lock (_cleanups)
		{
			return _cleanups.ToArray();
		}
	}

	private bool IsDisplayed(FakeViewModel viewModel)
	{
		lock (_displayed)
		{
			return _displayed.Contains(viewModel);
		}
	}

	private void Cleanup(Action cleanup)
	{
		lock (_cleanups)
		{
			_cleanups.Add(Task.Run(async () =>
			{
				await Task.Delay(CLEANUP_DELAY_MS);
				cleanup();
			}));
		}
	}
}
