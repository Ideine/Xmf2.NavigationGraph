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

	//the dialog added after onSaveInstanceState is not in the saved state: the recreated activity shows it again, as a new instance since the old one was destroyed
	[Fact]
	public void D6_DialogPushedAfterTheStateWasSaved_IsShownAgainWhenTheActivityIsRecreated()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		host.SaveState();
		host.PushDialog("Confirm");

		host.RecreateActivity();

		AssertBoundedToStack(host);
	}

	[Fact]
	public void D7_DialogPushedWhileAnotherActivityIsCurrent_IsShownWhenTheHostComesBack()
	{
		FragmentHostModel host = new();
		host.Navigate(0, "Home");
		host.PushActivity(typeof(OtherActivity), withItsOwnNavigationKey: true);
		host.PushDialog("Confirm");

		host.ReturnToHost();

		AssertBoundedToStack(host);
	}

	//the LoginActivity of Idelink is an AppCompatActivity that is not a BaseFragmentActivity: the lifecycle callbacks of the library synchronize it
	[Fact]
	public void D8_DialogClosedWhileAnotherActivityIsCurrent_IsDismissedWhenAHostThatIsNotABaseFragmentActivityComesBack()
	{
		FragmentHostModel host = new(startedWithAScreen: false, hostIsABaseFragmentActivity: false);
		DialogInstance dialog = host.PushDialog("ForgottenPassword");
		host.PushActivity(typeof(OtherActivity), withItsOwnNavigationKey: true);
		host.CloseDialog();

		host.ReturnToHost();

		AssertNoProblem(host);
		Assert.True(dialog.Destroyed);
		Assert.Empty(host.State.DeferredPops);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void D9_DialogPushedWhileAnotherActivityIsCurrent_IsShownWhenAHostThatIsNotABaseFragmentActivityComesBack(bool stopsTheHost)
	{
		FragmentHostModel host = new(startedWithAScreen: false, hostIsABaseFragmentActivity: false);
		host.PushActivity(typeof(OtherActivity), withItsOwnNavigationKey: true, stopsTheHost: stopsTheHost);
		DialogInstance dialog = host.PushDialog("ForgottenPassword");

		host.ReturnToHost();

		AssertNoProblem(host);
		Assert.Same(dialog, host.Manager.FindDialog(dialog.Tag));
	}

	[Fact]
	public void D10_DialogPushedAfterTheStateWasSaved_IsShownAgainWhenAHostThatIsNotABaseFragmentActivityIsRecreated()
	{
		FragmentHostModel host = new(startedWithAScreen: false, hostIsABaseFragmentActivity: false);
		host.SaveState();
		DialogInstance pushed = host.PushDialog("ForgottenPassword");

		host.RecreateActivity();

		AssertNoProblem(host);
		Assert.Same(pushed.ViewModel, host.Manager.FindDialog(pushed.Tag).ViewModel);
	}
}
