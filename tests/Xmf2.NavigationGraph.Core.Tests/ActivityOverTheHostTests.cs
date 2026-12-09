using System;
using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xmf2.NavigationGraph.Droid;
using Xunit;
using static Xmf2.NavigationGraph.Core.Tests.Helpers.HostAssertions;

namespace Xmf2.NavigationGraph.Core.Tests;

//an operation on the fragments of a host runs with the current activity: it applies only to the activity hosting them, found by the navigation key of its intent
public class ActivityOverTheHostTests
{
	[Theory]
	[InlineData(typeof(HostActivity), true)]
	[InlineData(typeof(OtherActivity), true)]
	[InlineData(typeof(OtherActivity), false)]
	public void A1_ScreenClosedFromAnActivityOverTheHost_IsNotAppliedToThatActivity(Type activityType, bool withItsOwnNavigationKey)
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		ActivityModel activity = host.PushActivity(activityType, withItsOwnNavigationKey);

		host.NavigateFromTheCurrentActivity(1);

		AssertNoProblem(host);
		AssertOperations(host);
		Assert.Empty(activity.Manager.Managed);
		Assert.Equal(new[] { screens[1] }, host.State.DeferredPops);
	}

	[Fact]
	public void A2_ScreenClosedFromAnActivityOverTheHost_IsRemovedWhenTheHostComesBack()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		host.PushActivity(typeof(OtherActivity), withItsOwnNavigationKey: true);
		host.NavigateFromTheCurrentActivity(1);

		host.ReturnToHost();

		AssertOperations(host, (FragmentOperationKind.Remove, screens[1]), (FragmentOperationKind.Attach, screens[0]));
		AssertBoundedToStack(host);
		Assert.Empty(host.State.DeferredPops);
	}

	[Fact]
	public void A3_ScreenClosedFromAnActivityOverTheHost_IsRemovedWhenTheHostIsRecreated()
	{
		FragmentHostModel host = new();
		string[] screens = host.Navigate(0, "Home", "Liste");
		host.PushActivity(typeof(OtherActivity), withItsOwnNavigationKey: true);
		host.SaveState();
		host.NavigateFromTheCurrentActivity(1);

		host.RecreateActivity();

		AssertOperations(host, (FragmentOperationKind.Remove, screens[1]), (FragmentOperationKind.Attach, screens[0]));
		AssertBoundedToStack(host);
	}

	[Fact]
	public void A4_HostStartedWithItsScreens_DisplaysTheTopOnceCreated()
	{
		FragmentHostModel host = FragmentHostModel.StartedFromAnotherActivity("Home", "Liste");
		AssertNoProblem(host);

		host.CreateHost();

		AssertBoundedToStack(host);
	}

	//LoginActivity through AssociateActivity, or the launcher: an activity started without a pushed fragment has no navigation key
	[Fact(Skip = "R1 : StateSaved does not find a host without navigation key, its removals since the last save are never forgotten")]
	public void A5_HostWithoutNavigationKey_ForgetsItsRemovalsOnceItsStateIsSaved()
	{
		FragmentHostModel host = new(hostHasNavigationKey: false);
		host.Navigate(0, "Home");
		for (int i = 0 ; i < 10 ; i++)
		{
			host.Navigate(0, "Detail");
			host.Navigate(1);
			host.SaveState();
		}

		AssertBoundedToStack(host);
		Assert.Empty(host.State.RemovedSinceSave);
	}

	[Fact(Skip = "R1 : Synchronize does not find a host without navigation key, its deferred pops are never applied")]
	public void A6_ScreenClosedFromAnActivityOverAHostWithoutNavigationKey_IsRemovedWhenTheHostComesBack()
	{
		FragmentHostModel host = new(hostHasNavigationKey: false);
		host.Navigate(0, "Home", "Liste");
		host.PushActivity(typeof(OtherActivity));
		host.NavigateFromTheCurrentActivity(1);

		host.ReturnToHost();

		AssertBoundedToStack(host);
	}

	[Fact(Skip = "R1 : without navigation key, Hosts falls back on the type and applies the pop to another activity of the host's type")]
	public void A7_ScreenClosedFromAnotherActivityOfTheHostType_IsNotAppliedToThatActivity()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home", "Liste");
		host.PushActivity(typeof(HostActivity));

		host.NavigateFromTheCurrentActivity(1);
		AssertNoProblem(host);

		host.ReturnToHost();
		AssertBoundedToStack(host);
	}

	//an activity over the host that does not stop it (translucent): the host only resumes, it is not restarted
	[Fact(Skip = "R2 : a push aimed at a host that is not the current activity is dropped, and only OnRestart puts the host back in line")]
	public void A8_ScreenPushedWhileAnActivityThatDoesNotStopTheHostIsCurrent_IsAddedWhenTheHostComesBack()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		host.PushActivity(typeof(OtherActivity), stopsTheHost: false);
		host.NavigateFromTheCurrentActivity(0, "Fiche");

		host.ReturnToHost();

		AssertBoundedToStack(host);
	}

	//between StartActivity and the host's OnCreate, the current activity is still the one that started it
	[Fact(Skip = "R2 : a push arrived before the host's first OnCreate is dropped, the host only shows the screens of its intent")]
	public void A9_ScreenPushedBeforeTheHostIsCreated_IsDisplayedOnceItIsCreated()
	{
		FragmentHostModel host = FragmentHostModel.StartedFromAnotherActivity("Home");
		host.NavigateFromTheCurrentActivity(0, "Fiche");

		host.CreateHost();

		AssertBoundedToStack(host);
	}
}
