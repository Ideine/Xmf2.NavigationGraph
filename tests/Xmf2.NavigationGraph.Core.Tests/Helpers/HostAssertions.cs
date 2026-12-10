using System;
using System.Linq;
using Xmf2.NavigationGraph.Droid;
using Xunit;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

internal static class HostAssertions
{
	public static void AssertBoundedToStack(FragmentHostModel host)
	{
		AssertNoProblem(host);
		Assert.Equal(host.Stack.OrderBy(x => x), host.Manager.Managed.OrderBy(x => x));
		Assert.Equal(new[] { host.Stack[^1] }, host.Manager.Attached);
	}

	public static void AssertNoProblem(FragmentHostModel host, string context = null)
	{
		var problems = host.Problems();
		if (problems.Count > 0)
		{
			Assert.Fail($"{context}{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
		}
	}

	public static void AssertOperations(FragmentHostModel host, params (FragmentOperationKind kind, string fragment)[] expected)
	{
		Assert.Equal(expected, host.LastOperations.Select(x => (x.Kind, x.Fragment)));
	}
}
