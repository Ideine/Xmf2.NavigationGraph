using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

public abstract class ScenarioTest
{
	protected const int TAP_INTERVAL_MS = 150;

	private readonly ITestOutputHelper _output;

	protected ScenarioTest(ITestOutputHelper output)
	{
		_output = output;
	}

	protected async Task Run(NavigationWorld world, string[] initialStack, Func<NavigationWorld, Task> act, string[] expectedScreens = null)
	{
		world.Timeline.Attach();
		try
		{
			await world.Prepare(initialStack);
			await act(world);
			await world.Settle();
			List<string> problems = world.Problems(expectedScreens);
			if (problems.Count > 0)
			{
				Assert.Fail(string.Join(Environment.NewLine, problems));
			}
		}
		finally
		{
			world.Timeline.CopyTo(_output);
		}
	}
}
