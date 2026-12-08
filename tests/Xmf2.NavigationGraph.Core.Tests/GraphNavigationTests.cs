using System.Threading.Tasks;
using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xunit;
using Xunit.Abstractions;

namespace Xmf2.NavigationGraph.Core.Tests;

public class GraphNavigationTests : ScenarioTest
{
	public GraphNavigationTests(ITestOutputHelper output) : base(output) { }

	[Fact]
	public Task G1_SameScreenAtTwoDepths_KeepsEachInstanceApart() => Run(new NavigationWorld(Graphs.Graph), new[] { "Home", "Fiche:1", "Annuaire", "Fiche:2" }, async world =>
	{
		Task first = world.Show("Fiche", "3");
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Show("Fiche", "1");
		await Task.WhenAll(first, second);
	});

	[Fact]
	public Task G2_PathThroughTheCancelledNavigation_RecreatesItsScreens() => Run(new NavigationWorld(Graphs.Graph), new[] { "Notifs", "Indicateurs" }, async world =>
	{
		Task first = world.ShowRoute("Home/Annuaire");
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Show("Fiche", "2");
		await Task.WhenAll(first, second);
	});

	[Fact]
	public Task G3_CycleAndDiamondWithThreeNavigations_KeepsServiceAndScreenInSync() => Run(new NavigationWorld(Graphs.Graph), new[] { "Home", "Indicateurs", "Categorie" }, async world =>
	{
		Task first = world.Show("Indicateurs");
		await Task.Delay(100);
		Task second = world.Show("Fiche", "5");
		await Task.Delay(100);
		Task third = world.Show("Categorie");
		await Task.WhenAll(first, second, third);
	});
}
