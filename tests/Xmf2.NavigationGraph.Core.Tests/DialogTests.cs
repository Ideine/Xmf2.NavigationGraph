using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xunit;
using static Xmf2.NavigationGraph.Core.Tests.Helpers.HostAssertions;

namespace Xmf2.NavigationGraph.Core.Tests;

//a dialog is added by its tag over the displayed screen, and the fragment manager restores it as a new instance when the activity is recreated
public class DialogTests
{
	[Fact]
	public void D1_DialogPushedThenClosed_IsDismissedOverTheScreenUnderIt()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		DialogInstance dialog = host.PushDialog("Confirm");
		AssertBoundedToStack(host);

		host.CloseDialog();

		AssertBoundedToStack(host);
		Assert.True(dialog.Destroyed);
	}

	//the Idelink dialogs dispose themselves in OnDestroy: the instance kept by DialogFragmentInnerStack is disposed with the old activity
	[Fact]
	public void D2_DialogClosedAfterARecreation_IsDismissedThroughTheInstanceTheFragmentManagerRestored()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		DialogInstance pushed = host.PushDialog("Confirm");
		host.SaveState();
		host.RecreateActivity();
		DialogInstance restored = host.Manager.FindDialog(pushed.Tag);
		Assert.NotSame(pushed, restored);
		Assert.True(pushed.Disposed);

		host.CloseDialog();

		AssertBoundedToStack(host);
		Assert.True(restored.Destroyed);
	}

	[Fact]
	public void D3_DialogRestoredByTheRecreatedActivity_FindsItsViewModelByItsRoute()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		DialogInstance pushed = host.PushDialog("Confirm");
		host.SaveState();

		host.RecreateActivity();

		AssertBoundedToStack(host);
		Assert.Same(pushed.ViewModel, host.Manager.FindDialog(pushed.Tag).ViewModel);
	}

	//the dismissal committed after onSaveInstanceState is not in the saved state: the recreated activity restores the closed dialog
	[Fact]
	public void D4_DialogClosedAfterTheStateWasSaved_IsDismissedAgainWhenTheActivityIsRecreated()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		host.PushDialog("Confirm");
		host.SaveState();
		host.CloseDialog();

		host.RecreateActivity();

		AssertBoundedToStack(host);
		AssertOperations(host);
	}

	[Fact]
	public void D5_DialogClosedWhileAnotherActivityIsCurrent_IsDismissedWhenTheHostComesBack()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		host.PushDialog("Confirm");
		host.PushActivity(typeof(OtherActivity), withItsOwnNavigationKey: true);
		host.CloseDialog();
		AssertNoProblem(host);

		host.ReturnToHost();

		AssertBoundedToStack(host);
	}

	//the dialog added after onSaveInstanceState is not in the saved state; the first back then closes a dialog nobody sees
	[Fact(Skip = "R3 : Synchronize only puts back the FragmentInnerStack, a dialog lost by the recreated activity is never shown again")]
	public void D6_DialogPushedAfterTheStateWasSaved_IsShownAgainWhenTheActivityIsRecreated()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		host.SaveState();
		host.PushDialog("Confirm");

		host.RecreateActivity();

		AssertBoundedToStack(host);
	}

	[Fact(Skip = "R2 : a dialog pushed while its host is not the current activity is dropped, and Synchronize never shows a dialog")]
	public void D7_DialogPushedWhileAnotherActivityIsCurrent_IsShownWhenTheHostComesBack()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		host.PushActivity(typeof(OtherActivity), withItsOwnNavigationKey: true);
		host.PushDialog("Confirm");

		host.ReturnToHost();

		AssertBoundedToStack(host);
	}
}
