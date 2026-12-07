using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xmf2.NavigationGraph.Core.Tests.Helpers;
using Xunit;
using Xunit.Abstractions;

namespace Xmf2.NavigationGraph.Core.Tests;

[CollectionDefinition(nameof(StressTests), DisableParallelization = true)]
public class StressCollection { }

[Collection(nameof(StressTests))]
public class StressTests
{
	private const int RUNS = 200;
	private const int PARALLEL_RUNS = 50;

	private readonly ITestOutputHelper _output;

	public StressTests(ITestOutputHelper output)
	{
		_output = output;
	}

	[Theory]
	[InlineData(0)]
	[InlineData(10)]
	public async Task RandomConcurrentNavigations_KeepServiceAndScreenInSync(int failingCreationPercent)
	{
		Dictionary<string, int> runsByProblem = new();
		List<int> failedSeeds = new();
		using SemaphoreSlim parallelism = new(PARALLEL_RUNS);

		await Task.WhenAll(Enumerable.Range(1, RUNS).Select(async seed =>
		{
			await parallelism.WaitAsync();
			try
			{
				List<string> problems = await StressSession.Run(seed, failingCreationPercent);
				lock (runsByProblem)
				{
					if (problems.Count > 0)
					{
						failedSeeds.Add(seed);
					}
					foreach (string problem in problems.Distinct())
					{
						runsByProblem[problem] = runsByProblem.GetValueOrDefault(problem) + 1;
					}
				}
			}
			finally
			{
				parallelism.Release();
			}
		}));

		string summary = $"{failedSeeds.Count}/{RUNS} runs failed ({failingCreationPercent} % of view model creations fail)"
		                 + string.Concat(runsByProblem.OrderByDescending(x => x.Value).Select(x => $"\n  {x.Key}: {x.Value} runs"))
		                 + (failedSeeds.Count > 0 ? $"\n  first seeds: {string.Join(", ", failedSeeds.OrderBy(x => x).Take(8))}" : "");
		_output.WriteLine(summary);
		Assert.True(failedSeeds.Count == 0, summary);
	}
}
