using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xmf2.NavigationGraph.Core.Interfaces;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

//random concurrent navigations on Graphs.Graph, fired from thread pool threads with random delays, 30 % of them doubled (double tap).
//The presenter commits and applies the navigation under one lock: the service is tested, not the order in which presenters apply
public sealed class StressSession
{
	private const int CLEANUP_DELAY_MS = 80;
	private const int OPERATIONS = 30;
	private const int NAVIGATION_TIMEOUT_MS = 10_000;

	private static readonly string[] Routes =
	{
		"Home/Indicateurs", "Home/Indicateurs/Categorie", "Notifs/Indicateurs/Categorie", "Home/Annuaire",
		"Home/id:2", "Notifs/Indicateurs/Categorie/Indicateurs"
	};

	private static readonly string[] ScreenNames = { "Home", "Notifs", "Indicateurs", "Categorie", "Annuaire", "Fiche" };

	private static int _viewModelIds;

	private readonly int _failPercent;
	private readonly StressPresenter _presenter = new();
	private readonly NavigationService<FakeViewModel> _navigation;
	private readonly Dictionary<string, ScreenDefinition<FakeViewModel>> _screens = new();
	private readonly List<FakeViewModel> _created = new();
	private readonly List<Task> _operations = new();
	private readonly List<Exception> _exceptions = new();

	private StressSession(int failPercent)
	{
		_failPercent = failPercent;
		_navigation = new NavigationService<FakeViewModel>(_presenter);
		foreach (var (from, to) in Graphs.Graph)
		{
			string name = to.Split('{')[0];
			if (!_screens.ContainsKey(name))
			{
				_screens[name] = new ScreenDefinition<FakeViewModel>(to.Contains('{') ? to.Substring(name.Length) : name, Creator(name));
			}
			if (from == null)
			{
				_navigation.RegisterEntryPoint(_screens[name]);
			}
			else
			{
				_navigation.Register(_screens[from], _screens[name]);
			}
		}
	}

	public static async Task<List<string>> Run(int seed, int failPercent)
	{
		StressSession session = new(failPercent);
		Random random = new(seed);
		await session._navigation.Show(session._screens["Home"]);

		for (int i = 0 ; i < OPERATIONS ; i++)
		{
			Func<Task> navigation = session.RandomNavigation(random);
			session.Fire(navigation);
			if (random.Next(100) < 30)
			{
				await Task.Delay(random.Next(5, 150));
				session.Fire(navigation);
			}
			await Task.Delay(random.Next(0, 50));
		}

		return await session.Problems();
	}

	private Func<Task> RandomNavigation(Random random)
	{
		int kind = random.Next(100);
		if (kind < 45)
		{
			string name = ScreenNames[random.Next(ScreenNames.Length)];
			string parameter = name == "Fiche" ? random.Next(1, 4).ToString() : null;
			return () => _navigation.Show(_screens[name], parameter);
		}
		if (kind < 60)
		{
			string route = Routes[random.Next(Routes.Length)];
			return () => _navigation.Show(route);
		}
		if (kind < 85)
		{
			FakeViewModel top = _presenter.Displayed().LastOrDefault();
			return () => top == null ? Task.CompletedTask : _navigation.Close(top);
		}
		return () => _navigation.Close();
	}

	private void Fire(Func<Task> navigation)
	{
		Task task = Task.Run(async () =>
		{
			try
			{
				await navigation();
			}
			catch (Exception e)
			{
				lock (_exceptions)
				{
					_exceptions.Add(e);
				}
			}
		});
		lock (_operations)
		{
			_operations.Add(task);
		}
	}

	private async Task<List<string>> Problems()
	{
		List<string> problems = new();
		Task all = Task.WhenAll(Snapshot(_operations));
		if (await Task.WhenAny(all, Task.Delay(NAVIGATION_TIMEOUT_MS)) != all)
		{
			problems.Add("navigation still running");
		}
		await Task.WhenAll(_presenter.PendingCleanups());

		FakeViewModel[] displayed = _presenter.Displayed();
		ScreenInstance<FakeViewModel>[] service = _navigation.CurrentStack();
		if (displayed.Any(x => x == null || x.Disposed))
		{
			problems.Add("a displayed view model is disposed");
		}
		if (service.Length != displayed.Length || service.Where((x, i) => !ReferenceEquals(x.ViewModelInstance, displayed[i])).Any())
		{
			problems.Add("service != screen");
		}
		if (Snapshot(_created).Any(x => !x.Disposed && !displayed.Contains(x)))
		{
			problems.Add("view model never disposed");
		}
		if (_presenter.PopUnderflow > 0)
		{
			problems.Add("pop on an empty screen");
		}
		problems.AddRange(Snapshot(_exceptions).Where(x => x is not UnauthorizedAccessException).Select(x => $"exception {x.GetType().Name}: {x.Message.Split('\n')[0]}").Distinct());
		return problems;
	}

	private ViewModelCreator<FakeViewModel> Creator(string name) => async _ =>
	{
		await Task.Delay(Random.Shared.Next(0, 40)).ConfigureAwait(false);
		if (name != "Home" && Random.Shared.Next(100) < _failPercent)
		{
			throw new UnauthorizedAccessException("403");
		}
		FakeViewModel viewModel = new($"{name}#{Interlocked.Increment(ref _viewModelIds)}");
		lock (_created)
		{
			_created.Add(viewModel);
		}
		return viewModel;
	};

	private static T[] Snapshot<T>(List<T> items)
	{
		lock (items)
		{
			return items.ToArray();
		}
	}

	private sealed class StressPresenter : IPresenterService<FakeViewModel>
	{
		private readonly List<FakeViewModel> _displayed = new();
		private readonly List<Task> _cleanups = new();
		private int _popUnderflow;

		public int PopUnderflow => Volatile.Read(ref _popUnderflow);

		public async Task UpdateNavigation(NavigationOperation<FakeViewModel> operation, INavigationInProgress navigationInProgress)
		{
			if (operation.Pushes.Count == 0 && operation.Pops.Count == 0)
			{
				return;
			}

			foreach (var push in operation.Pushes)
			{
				await push.Instance.GetViewModel("");
			}

			await Task.Delay(Random.Shared.Next(0, 6));

			bool committed;
			List<FakeViewModel> popped = new();
			lock (_displayed)
			{
				committed = navigationInProgress.TryCommit();
				if (committed)
				{
					for (int i = 0 ; i < operation.Pops.Count ; i++)
					{
						if (_displayed.Count == 0)
						{
							Interlocked.Increment(ref _popUnderflow);
							continue;
						}
						popped.Add(_displayed[^1]);
						_displayed.RemoveAt(_displayed.Count - 1);
					}
					foreach (var push in operation.Pushes)
					{
						_displayed.Add(push.Instance.ViewModelInstance);
					}
				}
			}

			List<ScreenInstance<FakeViewModel>> abandoned = committed ? null : operation.Pushes.Select(x => x.Instance).ToList();
			lock (_cleanups)
			{
				_cleanups.Add(Task.Run(async () =>
				{
					await Task.Delay(CLEANUP_DELAY_MS);
					if (abandoned != null)
					{
						abandoned.ForEach(x => x.ViewModelInstance?.Dispose());
					}
					else
					{
						popped.ForEach(x => x?.Dispose());
					}
				}));
			}
		}

		public void CloseApp() { }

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
	}
}
