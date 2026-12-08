using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xunit;

namespace Xmf2.NavigationGraph.Core.Tests;

public class ViewModelLocatorTests
{
	//a restored dialog asks for the view model of a route it did not save
	[Fact]
	public void L1_ViewModelOfAMissingRoute_IsNull()
	{
		Assert.Null(ViewModelLocatorService<FakeViewModel>.Instance.GetViewModel(null));
	}
}
