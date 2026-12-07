# Xmf2.NavigationGraph

Ideine tools for route navigation with complex graph.

## Tests

```bash
dotnet test tests/Xmf2.NavigationGraph.Core.Tests
```

`Xmf2.NavigationGraph.Core.Tests` drives `NavigationService` with a fake presenter that follows the iOS and Android `NavigationPresenter` (create the view models, then commit, or abandon the navigation and dispose its view models later). View model creation takes 400 ms, so a second navigation can land while the first one is still loading. Each test checks that no displayed view model is disposed, that the service stack matches the screen stack view model by view model, that every view model that left the screen is disposed, that no unexpected exception is thrown, and, for the back scenarios, which screens remain.

| Tests | Covers |
|---|---|
| `ConcurrentNavigationTests` (S1–S4) | double tap on a tile, child screen requested while its parent loads, cancellation racing with the commit (forced preemption), product → similar → product loop |
| `CloseTests` (S5–S9) | double tap on back with `Close()` (closes two screens by design) and with `Close(viewModel)` (closes one), back while a child screen loads |
| `FailedCreationTests` (S10–S11) | back with `Close()` or `Close(viewModel)` after a view model creation that throws |
| `GraphNavigationTests` (G1–G3) | same screen at two depths, two entry points, cycles and diamonds |
| `StressTests` | 200 runs of 30 random concurrent navigations on a graph with two entry points, cycles and diamonds, 30 % doubled, with 0 % and 10 % of view model creations failing |
| `FragmentBackStackTests` (B1–B9) | Android fragment transactions planned by `FragmentTransactionPlanner` (linked from the Droid project), applied to a fake fragment manager that follows androidx.fragment 1.8: the fragment manager keeps exactly the displayed stack (open/close loops, 60 screens deep, several screens pushed at once, pop and push merged, whole stack replaced, screen pushed while its host was not the current activity, random navigations), back re-attaches the previous screen, no destroyed fragment is reused |

The suite takes about 20 seconds; the console logger shows the timeline of each scenario (library traces in Debug, presenter, view models, final stacks) with `--logger "console;verbosity=detailed"`.
