using System;
using System.Collections.Generic;
using System.Reflection;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

public static class NavigationServiceExtensions
{
	private static readonly FieldInfo StackField = Field("_navigationStack");
	private static readonly FieldInfo MutexField = Field("_mutex");

	//the stack the service computes navigations from is private: it is compared to the stack on screen, view model by view model
	public static ScreenInstance<FakeViewModel>[] CurrentStack(this NavigationService<FakeViewModel> navigation)
	{
		var stack = (List<ScreenInstance<FakeViewModel>>)StackField.GetValue(navigation);
		lock (MutexField.GetValue(navigation))
		{
			return stack.ToArray();
		}
	}

	private static FieldInfo Field(string name)
	{
		return typeof(NavigationService<FakeViewModel>).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
		       ?? throw new InvalidOperationException($"NavigationService no longer has a {name} field: update the tests that inspect its stack");
	}
}
