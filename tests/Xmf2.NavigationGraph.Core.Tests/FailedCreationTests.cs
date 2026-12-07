using System.Threading.Tasks;
using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xunit;
using Xunit.Abstractions;

namespace Xmf2.NavigationGraph.Core.Tests;

public class FailedCreationTests : ScenarioTest
{
	public FailedCreationTests(ITestOutputHelper output) : base(output) { }

	private static NavigationWorld LibraryDenied() => new NavigationWorld(Graphs.LibraryLink).FailingCreationOf("Library");

	[Fact]
	public Task S10_BackWithCloseAfterAFailedCreation_ClosesOneScreen() => Run(LibraryDenied(), new[] { "Home", "News", "Detail" }, async world =>
	{
		await world.Show("Library");
		await world.Settle();
		await world.Close();
	}, new[] { "Home", "News" });

	[Fact]
	public Task S11_BackWithCloseViewModelAfterAFailedCreation_ClosesOneScreen() => Run(LibraryDenied(), new[] { "Home", "News", "Detail" }, async world =>
	{
		FakeViewModel detail = world.Top();
		await world.Show("Library");
		await world.Settle();
		await world.Close(detail);
	}, new[] { "Home", "News" });
}
