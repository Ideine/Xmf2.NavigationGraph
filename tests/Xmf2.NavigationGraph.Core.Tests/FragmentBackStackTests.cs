using System;
using System.Linq;
using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xmf2.NavigationGraph.Droid;
using Xunit;
using static Xmf2.NavigationGraph.Core.Tests.Helpers.HostAssertions;

namespace Xmf2.NavigationGraph.Core.Tests;

//Android saves every fragment its manager keeps: kept fragments must stay bounded to the displayed stack (TransactionTooLargeException at onStop otherwise)
public class FragmentBackStackTests
{
	[Fact]
	public void B1_SixtyScreensOpenedAndClosed_KeepOnlyTheDisplayedStack()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");

		for (int i = 0 ; i < 60 ; i++)
		{
			host.Navigate(0, "Detail");
			AssertBoundedToStack(host);
			host.Navigate(1);
			AssertBoundedToStack(host);
			host.Navigate(0, "Liste");
			host.Navigate(1, "Fiche");
			AssertBoundedToStack(host);
			host.Navigate(1);
			AssertBoundedToStack(host);
		}

		Assert.Equal(1, host.Manager.SavedFragmentCount);
	}

	[Fact]
	public void B2_SixtyScreensDeep_KeepEveryDisplayedScreenAndBackShowsThemAgain()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		for (int i = 0 ; i < 60 ; i++)
		{
			host.Navigate(0, "Detail");
			AssertBoundedToStack(host);
		}

		Assert.Equal(61, host.Manager.SavedFragmentCount);

		while (host.Stack.Count > 1)
		{
			string previous = host.Stack[^2];
			host.Navigate(1);
			Assert.Equal(FragmentOperationKind.Attach, host.LastOperations[^1].Kind);
			Assert.Equal(previous, host.LastOperations[^1].Fragment);
			AssertBoundedToStack(host);
		}
	}

	[Fact]
	public void B3_Push_DetachesTheCoveredScreenInsteadOfDestroyingIt()
	{
		FragmentHostModel host = new();
		string home = host.Navigate(0, "Home")[0];
		string detail = host.Navigate(0, "Detail")[0];

		AssertOperations(host, (FragmentOperationKind.Detach, home), (FragmentOperationKind.Replace, detail));
		AssertBoundedToStack(host);
	}

	[Fact]
	public void B4_Pop_RemovesTheTopAndReattachesThePreviousScreen()
	{
		FragmentHostModel host = new();
		string home = host.Navigate(0, "Home")[0];
		string detail = host.Navigate(0, "Detail")[0];
		host.Navigate(1);

		AssertOperations(host, (FragmentOperationKind.Remove, detail), (FragmentOperationKind.Attach, home));
		AssertBoundedToStack(host);
	}

	[Fact]
	public void B5_SeveralScreensPushedAtOnce_KeepTheIntermediateOnesDetached()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste", "Fiche");

		AssertOperations(host,
			(FragmentOperationKind.Replace, screens[0]), (FragmentOperationKind.Detach, screens[0]),
			(FragmentOperationKind.Replace, screens[1]), (FragmentOperationKind.Detach, screens[1]),
			(FragmentOperationKind.Replace, screens[2]));
		AssertBoundedToStack(host);

		host.Navigate(1);
		AssertOperations(host, (FragmentOperationKind.Remove, screens[2]), (FragmentOperationKind.Attach, screens[1]));
		host.Navigate(1);
		AssertOperations(host, (FragmentOperationKind.Remove, screens[1]), (FragmentOperationKind.Attach, screens[0]));
		AssertBoundedToStack(host);
	}

	[Fact]
	public void B6_PopAndPushMerged_SwapsTheTopScreen()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home", "Liste");
		host.Navigate(1, "Fiche");

		AssertBoundedToStack(host);
		Assert.Equal(2, host.Manager.SavedFragmentCount);
	}

	[Fact]
	public void B7_WholeStackReplaced_RemovesEveryPreviousScreen()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home", "Liste", "Fiche", "Detail");
		host.Navigate(4, "Accueil");

		AssertBoundedToStack(host);
		Assert.Equal(1, host.Manager.SavedFragmentCount);
	}

	[Fact]
	public void B8_ScreenPushedWhileTheHostWasNotTheCurrentActivity_IsAddedWhenTheHostComesBack()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		string missed = host.NavigateWhileAnotherActivityIsCurrent(0, "Fiche")[0];
		AssertNoProblem(host);

		host.ReturnToHost();
		AssertOperations(host, (FragmentOperationKind.Detach, screens[1]), (FragmentOperationKind.Replace, missed));
		AssertBoundedToStack(host);

		host.Navigate(0, "Detail");
		host.Navigate(1);
		host.Navigate(1);
		AssertBoundedToStack(host);
	}

	[Theory]
	[InlineData(1, true)]
	[InlineData(2, true)]
	[InlineData(3, true)]
	[InlineData(4, true)]
	[InlineData(5, true)]
	[InlineData(6, false)]
	[InlineData(7, false)]
	public void B9_RandomNavigations_NeverLeakNorReuseADestroyedScreen(int seed, bool disposesDestroyedFragments)
	{
		Random random = new(seed);
		FragmentHostModel host = new(disposesDestroyedFragments: disposesDestroyedFragments);
		host.Navigate(0, "Home");

		for (int step = 0 ; step < 2_000 ; step++)
		{
			int popCount = random.Next(0, Math.Min(host.Stack.Count, 4));
			int pushCount = random.Next(popCount == host.Stack.Count ? 1 : 0, 4);
			string[] screens = Enumerable.Range(0, pushCount).Select(x => $"S{step}.{x}").ToArray();

			if (popCount == 0 && pushCount == 1 && random.Next(10) == 0)
			{
				host.NavigateWhileAnotherActivityIsCurrent(0, screens[0]);
			}
			else
			{
				host.Navigate(popCount, screens);
			}

			AssertNoProblem(host, $"seed {seed}, step {step}");
			Assert.True(host.Manager.SavedFragmentCount <= host.Stack.Count);
		}
	}

	//a transaction committed after onSaveInstanceState is not in the saved state: the recreated activity does not restore its fragment, whose .NET peer was disposed with the old activity
	[Fact]
	public void B10_ScreenLostUnderTheTopByTheRecreatedActivity_IsCreatedAgainWhenItIsRevealed()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		host.SaveState();
		string lost = host.Navigate(0, "Fiche")[0];
		string top = host.Navigate(0, "Detail")[0];
		host.RecreateActivity();
		AssertOperations(host, (FragmentOperationKind.Detach, screens[1]), (FragmentOperationKind.Recreate, top));
		AssertNoProblem(host);

		host.Navigate(1);
		AssertOperations(host, (FragmentOperationKind.Remove, top), (FragmentOperationKind.Recreate, lost));
		AssertBoundedToStack(host);

		host.Navigate(1);
		AssertOperations(host, (FragmentOperationKind.Remove, lost), (FragmentOperationKind.Attach, screens[1]));
		AssertBoundedToStack(host);
	}

	[Fact]
	public void B11_ClosedScreenLostByTheRecreatedActivity_IsNotRemovedAgain()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		host.SaveState();
		host.Navigate(0, "Fiche");
		string top = host.Navigate(0, "Detail")[0];
		host.RecreateActivity();

		host.Navigate(2);
		AssertBoundedToStack(host);
		AssertOperations(host, (FragmentOperationKind.Remove, top), (FragmentOperationKind.Attach, screens[1]));
	}

	[Fact]
	public void B12_ScreenClosedBeforeItsPushTransactionRan_IsStillRemoved()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		string fiche = host.NavigateBeforeTheTransactionRuns(0, "Fiche")[0];
		host.NavigateBeforeTheTransactionRuns(1);
		AssertOperations(host, (FragmentOperationKind.Remove, fiche), (FragmentOperationKind.Attach, screens[1]));

		host.Manager.ExecutePendingTransactions();
		AssertBoundedToStack(host);
	}

	[Fact]
	public void B13_TopScreenLostByTheRecreatedActivity_IsDisplayedAgainAtRecreation()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		host.SaveState();
		string lost = host.Navigate(0, "Fiche")[0];
		host.RecreateActivity();

		AssertBoundedToStack(host);
		AssertOperations(host, (FragmentOperationKind.Detach, screens[1]), (FragmentOperationKind.Recreate, lost));
	}

	//Close(2) from an activity pushed over the host: the host fragment manager is only reached once the host comes back
	[Fact]
	public void B14_ScreenClosedWhileAnotherActivityIsCurrent_IsRemovedWhenTheHostComesBack()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		host.NavigateWhileAnotherActivityIsCurrent(1);
		AssertNoProblem(host);

		host.ReturnToHost();
		AssertBoundedToStack(host);
		AssertOperations(host, (FragmentOperationKind.Remove, screens[1]), (FragmentOperationKind.Attach, screens[0]));
	}

	[Fact]
	public void B15_ScreenClosedWhileAnotherActivityIsCurrent_IsRemovedWhenTheHostIsRecreated()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		host.SaveState();
		host.NavigateWhileAnotherActivityIsCurrent(1);
		host.RecreateActivity();

		AssertBoundedToStack(host);
		AssertOperations(host, (FragmentOperationKind.Remove, screens[1]), (FragmentOperationKind.Attach, screens[0]));
	}

	//the removal committed after onSaveInstanceState is not in the saved state: the recreated activity restores the closed screen, attached
	[Fact]
	public void B16_ScreenClosedAfterTheStateWasSaved_IsRemovedAgainWhenTheActivityIsRecreated()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste", "Fiche");
		host.SaveState();
		host.Navigate(1);
		AssertBoundedToStack(host);

		host.RecreateActivity();
		AssertBoundedToStack(host);
		AssertOperations(host, (FragmentOperationKind.Remove, screens[2]), (FragmentOperationKind.Attach, screens[1]));

		host.Navigate(1);
		AssertBoundedToStack(host);
	}

	//BaseFragmentActivity.OnSaveInstanceState: the removals already in the saved state are forgotten, those still pending run before the state is saved
	[Fact]
	public void B17_ScreensClosedBeforeTheStateWasSaved_AreForgottenOnceItIsSaved()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");

		for (int i = 0 ; i < 60 ; i++)
		{
			host.Navigate(0, "Detail");
			host.Navigate(1);
			host.NavigateBeforeTheTransactionRuns(0, "Fiche");
			host.NavigateBeforeTheTransactionRuns(1);
			host.SaveState();
			Assert.Empty(host.State.RemovedSinceSave);
			AssertBoundedToStack(host);
		}

		host.RecreateActivity();
		AssertOperations(host);
		AssertBoundedToStack(host);
	}

	//the top is attached again only after a removal: a pop the fragment manager does not hold changes nothing on screen
	[Fact]
	public void B18_SynchronizationThatRemovesNothing_LeavesTheTopAsItIs()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home", "Liste");
		host.NavigateWhileAnotherActivityIsCurrent(0);
		host.ReturnToHost();
		AssertOperations(host);
		AssertBoundedToStack(host);

		host.SaveState();
		host.Navigate(0, "Fiche");
		host.NavigateWhileAnotherActivityIsCurrent(1);
		host.RecreateActivity();
		AssertOperations(host);
		AssertBoundedToStack(host);
	}

	//the BaseFragment of the library does not dispose itself in OnDestroy: a destroyed fragment keeps its .NET peer, and its Java instance cannot be added again
	[Fact(Skip = "R4 : Reveal only knows a disposed fragment (IsFragmentDisposed) and re-adds the destroyed instance with Replace")]
	public void B19_TopScreenLostByTheRecreatedActivity_IsCreatedAgainEvenIfItsFragmentWasNotDisposed()
	{
		FragmentHostModel host = new(disposesDestroyedFragments: false);
		string[] screens = host.Navigate(0, "Home", "Liste");
		host.SaveState();
		string lost = host.Navigate(0, "Fiche")[0];
		host.RecreateActivity();

		AssertBoundedToStack(host);
		AssertOperations(host, (FragmentOperationKind.Detach, screens[1]), (FragmentOperationKind.Recreate, lost));
	}
}
