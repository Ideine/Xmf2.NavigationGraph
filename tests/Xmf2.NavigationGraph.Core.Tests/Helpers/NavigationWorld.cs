using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

public sealed class NavigationWorld
{
	public const int CREATION_DELAY_MS = 400;
	private const int NAVIGATION_TIMEOUT_MS = 5000;

	private static int _viewModelIds;

	private readonly Dictionary<string, ScreenDefinition<FakeViewModel>> _screens = new();
	private readonly HashSet<string> _failingScreens = new();
	private readonly List<FakeViewModel> _created = new();
	private readonly List<Task> _taps = new();
	private readonly List<Exception> _exceptions = new();
	private volatile bool _slowCreation;
	private bool _blocked;

	public NavigationWorld(params (string from, string to)[] edges)
	{
		Timeline = new Timeline();
		Presenter = new ScenarioPresenter(Timeline);
		Navigation = new NavigationService<FakeViewModel>(Presenter);
		foreach (var (from, to) in edges)
		{
			string name = to.Split('{')[0];
			if (!_screens.ContainsKey(name))
			{
				_screens[name] = new ScreenDefinition<FakeViewModel>(to.Contains('{') ? to.Substring(name.Length) : name, Creator(name));
			}
			if (from == null)
			{
				Navigation.RegisterEntryPoint(_screens[name]);
			}
			else
			{
				Navigation.Register(_screens[from], _screens[name]);
			}
		}
	}

	public Timeline Timeline { get; }

	public ScenarioPresenter Presenter { get; }

	public NavigationService<FakeViewModel> Navigation { get; }

	public Type ExpectedException { get; private set; }

	public bool AppMayClose { get; set; }

	public NavigationWorld FailingCreationOf(string screen)
	{
		_failingScreens.Add(screen);
		ExpectedException = typeof(UnauthorizedAccessException);
		return this;
	}

	public async Task Prepare(params string[] screens)
	{
		foreach (string screen in screens)
		{
			string[] parts = screen.Split(':');
			await Navigation.Show(_screens[parts[0]], parts.Length > 1 ? parts[1] : null, parts.Length > 1 ? Creator(screen) : null);
		}
		await Settle();
		_slowCreation = true;
		Timeline.Write("state", $"start: service [{ServiceScreens()}], screen [{DisplayedScreens()}]");
	}

	public Task Show(string screen, string parameter = null) => parameter == null
		? Tap($"Show({screen})", () => Navigation.Show(_screens[screen]))
		: Tap($"Show({screen}, \"{parameter}\")", () => Navigation.Show(_screens[screen], parameter, Creator($"{screen}:{parameter}")));

	public Task ShowRoute(string route) => Tap($"Show(\"{route}\")", () => Navigation.Show(route));

	public Task Close() => Tap("back => Close()", () => Navigation.Close());

	public Task Close(FakeViewModel viewModel) => Tap($"back on {viewModel.Name} => Close({viewModel.Name})", () => Navigation.Close(viewModel));

	public FakeViewModel Top() => Presenter.Displayed().LastOrDefault();

	public async Task Settle()
	{
		int known;
		do
		{
			Task[] taps = Snapshot(_taps);
			Task all = Task.WhenAll(taps);
			if (await Task.WhenAny(all, Task.Delay(NAVIGATION_TIMEOUT_MS)) != all)
			{
				_blocked = true;
				Timeline.Write("state", $"navigations still running after {NAVIGATION_TIMEOUT_MS} ms");
				return;
			}
			Task[] cleanups = Presenter.PendingCleanups();
			await Task.WhenAll(cleanups);
			known = taps.Length + cleanups.Length;
		} while (known != Snapshot(_taps).Length + Presenter.PendingCleanups().Length);
	}

	public string ServiceScreens() => string.Join(", ", Navigation.CurrentStack().Select(x => x.ViewModelInstance?.Screen ?? x.ToString()));

	public string DisplayedScreens() => string.Join(", ", Presenter.Displayed().Select(x => x?.Screen));

	public List<string> Problems(string[] expectedScreens)
	{
		FakeViewModel[] displayed = Presenter.Displayed();
		ScreenInstance<FakeViewModel>[] service = Navigation.CurrentStack();
		Timeline.Write("state", $"service [{ServiceScreens()}]");
		Timeline.Write("state", $"screen  [{string.Join(", ", displayed.Select(x => x?.ToString()))}]");

		List<string> problems = new();
		if (_blocked)
		{
			problems.Add("navigation still running");
		}
		if (displayed.Any(x => x == null || x.Disposed))
		{
			problems.Add("a displayed view model is disposed (frozen screen)");
		}
		if (service.Length != displayed.Length || service.Where((x, i) => !ReferenceEquals(x.ViewModelInstance, displayed[i])).Any())
		{
			problems.Add($"service [{ServiceScreens()}] != screen [{DisplayedScreens()}]");
		}
		int lost = Snapshot(_created).Count(x => !x.Disposed && !displayed.Contains(x));
		if (lost > 0)
		{
			problems.Add($"{lost} view model(s) never disposed");
		}
		foreach (string exception in Snapshot(_exceptions).Where(x => x.GetType() != ExpectedException).Select(x => $"{x.GetType().Name}: {x.Message}").Distinct())
		{
			problems.Add($"exception {exception}");
		}
		if (Presenter.AppClosed > 0 && !AppMayClose)
		{
			problems.Add("CloseApp() called: the application closed");
		}
		if (expectedScreens != null && !expectedScreens.SequenceEqual(displayed.Select(x => x?.Screen)))
		{
			problems.Add($"expected screen [{string.Join(", ", expectedScreens)}], got [{DisplayedScreens()}]");
		}
		return problems;
	}

	private Task Tap(string what, Func<Task> navigation)
	{
		Timeline.Write("user", what);
		Task task = Task.Run(async () =>
		{
			try
			{
				await navigation();
			}
			catch (Exception e)
			{
				Timeline.Write("exception", $"{e.GetType().Name}: {e.Message}");
				lock (_exceptions)
				{
					_exceptions.Add(e);
				}
			}
		});
		lock (_taps)
		{
			_taps.Add(task);
		}
		return task;
	}

	private ViewModelCreator<FakeViewModel> Creator(string screen) => async _ =>
	{
		int id = Interlocked.Increment(ref _viewModelIds);
		Timeline.Write("vm", $"creating {screen}#{id}");
		await Task.Delay(_slowCreation ? CREATION_DELAY_MS : 1).ConfigureAwait(false);
		if (_failingScreens.Contains(screen))
		{
			Timeline.Write("vm", $"{screen}#{id}: Initialize throws (403)");
			throw new UnauthorizedAccessException("403");
		}
		FakeViewModel viewModel = new($"{screen}#{id}");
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
}
