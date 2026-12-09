using System;
using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xmf2.NavigationGraph.Droid;
using Xunit;
using static Xmf2.NavigationGraph.Core.Tests.Helpers.HostAssertions;

namespace Xmf2.NavigationGraph.Core.Tests;

//an operation on the fragments of a host runs with the current activity: it applies only to the activity hosting them, found by the host key NavigationGraph puts in the intent of every activity it starts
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

	//LoginActivity through AssociateActivity: an activity started without a pushed fragment has no fragment start key in its intent, only its host key
	[Fact]
	public void A5_HostStartedWithoutAScreen_ForgetsItsRemovalsOnceItsStateIsSaved()
	{
		FragmentHostModel host = new(startedWithAScreen: false);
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

	[Fact]
	public void A6_ScreenClosedFromAnActivityOverAHostStartedWithoutAScreen_IsRemovedWhenTheHostComesBack()
	{
		FragmentHostModel host = new(startedWithAScreen: false);
		host.Navigate(0, "Home", "Liste");
		host.PushActivity(typeof(OtherActivity));
		host.NavigateFromTheCurrentActivity(1);

		host.ReturnToHost();

		AssertBoundedToStack(host);
	}

	//an activity of the host's type started outside NavigationGraph has no host key: the type no longer designates the host
	[Fact]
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
	[Fact]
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
	[Fact]
	public void A9_ScreenPushedBeforeTheHostIsCreated_IsDisplayedOnceItIsCreated()
	{
		FragmentHostModel host = FragmentHostModel.StartedFromAnotherActivity("Home");
		host.NavigateFromTheCurrentActivity(0, "Fiche");

		host.CreateHost();

		AssertBoundedToStack(host);
	}

	[Fact]
	public void A10_TwoHostsOfTheSameType_AreToldApartByTheirKey_AndAClosedHostIsForgotten()
	{
		FragmentHostRegistry<object> registry = new();
		object first = new();
		object second = new();
		string firstKey = registry.Register(first);
		string secondKey = registry.Register(second);

		Assert.True(registry.Hosts(firstKey, first));
		Assert.False(registry.Hosts(secondKey, first));
		Assert.False(registry.Hosts(null, first));

		registry.Unregister(firstKey);

		Assert.Null(registry.Find(firstKey));
		Assert.Same(second, registry.Find(secondKey));
		Assert.Equal(1, registry.Count);
	}

	//LoginActivity of Idelink: an AppCompatActivity that is not a BaseFragmentActivity, hosting ForgottenPasswordDialogFragment
	[Fact]
	public void A11_HostThatIsNotABaseFragmentActivity_ForgetsTheDialogsClosedOnceItsStateIsSaved()
	{
		FragmentHostModel host = new(startedWithAScreen: false, hostIsABaseFragmentActivity: false);
		for (int i = 0 ; i < 10 ; i++)
		{
			host.PushDialog("ForgottenPassword");
			host.CloseDialog();
			host.SaveState();
		}

		AssertNoProblem(host);
		Assert.Empty(host.State.RemovedSinceSave);
	}
}
