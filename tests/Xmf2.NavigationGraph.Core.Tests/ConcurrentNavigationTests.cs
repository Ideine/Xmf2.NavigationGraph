using System.Threading.Tasks;
using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xunit;
using Xunit.Abstractions;

namespace Xmf2.NavigationGraph.Core.Tests;

public class ConcurrentNavigationTests : ScenarioTest
{
	public ConcurrentNavigationTests(ITestOutputHelper output) : base(output) { }

	[Fact]
	public Task S1_DoubleTapOnATile_ReusesTheRunningNavigation() => Run(new NavigationWorld(Graphs.Modules), new[] { "Home" }, async world =>
	{
		Task first = world.Show("Indicateurs");
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Show("Indicateurs");
		await Task.WhenAll(first, second);
	});

	[Fact]
	public Task S2_ChildScreenRequestedWhileItsParentLoads_CancelsTheParentNavigation() => Run(new NavigationWorld(Graphs.Modules), new[] { "Home" }, async world =>
	{
		Task first = world.Show("Indicateurs");
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Show("Categorie");
		await Task.WhenAll(first, second);
	});

	[Fact]
	public Task S3_NavigationCancelledBetweenCreationAndCommit_IsNeverDisplayed() => Run(new NavigationWorld(Graphs.Modules), new[] { "Home" }, async world =>
	{
		world.Presenter.PreemptOnceBeforeCommit(() => world.Show("Annuaire"));
		await world.Show("Indicateurs");
		await world.Settle();
		await world.Close();
	});

	[Fact]
	public Task S4_ProductLoop_DisposesOnlyTheCancelledViewModel() => Run(new NavigationWorld(Graphs.ProductLoop), new[] { "Home", "Produit", "Similaire" }, async world =>
	{
		Task first = world.Show("Produit");
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Show("Similaire");
		await Task.WhenAll(first, second);
	});
}
