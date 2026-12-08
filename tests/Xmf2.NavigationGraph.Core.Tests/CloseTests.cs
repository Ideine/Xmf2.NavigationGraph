using System;
using System.Threading.Tasks;
using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xunit;
using Xunit.Abstractions;

namespace Xmf2.NavigationGraph.Core.Tests;

public class CloseTests : ScenarioTest
{
	public CloseTests(ITestOutputHelper output) : base(output) { }

	//Close() cannot tell a double tap from two back requests: a back button must call Close(viewModel) (S7, S8)
	[Fact]
	public Task S5_DoubleTapOnBackWithClose_ClosesTwoScreens() => Run(new NavigationWorld(Graphs.Modules), new[] { "Home", "Indicateurs", "Categorie" }, async world =>
	{
		Task first = world.Close();
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Close();
		await Task.WhenAll(first, second);
	}, new[] { "Home" });

	[Fact]
	public Task S6_DoubleTapOnBackWithCloseOnAFirstLevelScreen_ClosesTheApp() => Run(new NavigationWorld(Graphs.Modules) { AppMayClose = true }, new[] { "Home", "Indicateurs" }, async world =>
	{
		Task first = world.Close();
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Close();
		await Task.WhenAll(first, second);
		Assert.Equal(1, world.Presenter.AppClosed);
	}, Array.Empty<string>());

	[Fact]
	public Task S7_DoubleTapOnBackWithCloseViewModel_ClosesOneScreen() => Run(new NavigationWorld(Graphs.Modules), new[] { "Home", "Indicateurs", "Categorie" }, async world =>
	{
		FakeViewModel categorie = world.Top();
		Task first = world.Close(categorie);
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Close(categorie);
		await Task.WhenAll(first, second);
	}, new[] { "Home", "Indicateurs" });

	[Fact]
	public Task S8_DoubleTapOnBackWithCloseViewModelOnAFirstLevelScreen_KeepsTheAppOpen() => Run(new NavigationWorld(Graphs.Modules), new[] { "Home", "Indicateurs" }, async world =>
	{
		FakeViewModel indicateurs = world.Top();
		Task first = world.Close(indicateurs);
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Close(indicateurs);
		await Task.WhenAll(first, second);
	}, new[] { "Home" });

	[Fact]
	public Task S9_BackWhileAChildScreenLoads_CancelsTheChildNavigation() => Run(new NavigationWorld(Graphs.Modules), new[] { "Home", "Indicateurs" }, async world =>
	{
		FakeViewModel indicateurs = world.Top();
		Task first = world.Show("Categorie");
		await Task.Delay(TAP_INTERVAL_MS);
		Task second = world.Close(indicateurs);
		await Task.WhenAll(first, second);
	}, new[] { "Home" });
}
