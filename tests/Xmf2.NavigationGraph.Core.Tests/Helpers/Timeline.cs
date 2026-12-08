using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Xunit.Abstractions;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

public sealed class Timeline
{
	private static readonly AsyncLocal<Timeline> Current = new();

	private readonly Stopwatch _clock = Stopwatch.StartNew();
	private readonly List<string> _lines = new();

	static Timeline()
	{
		Trace.Listeners.Add(new LibraryTraceListener());
	}

	//the library traces through Debug.WriteLine: they go to the timeline attached to the flow of the test that navigates
	public void Attach() => Current.Value = this;

	public void Write(string who, string message)
	{
		lock (_lines)
		{
			_lines.Add($"{_clock.ElapsedMilliseconds,6} ms  T{Environment.CurrentManagedThreadId,-3} {who,-10} {message}");
		}
	}

	public void CopyTo(ITestOutputHelper output)
	{
		lock (_lines)
		{
			_lines.ForEach(output.WriteLine);
		}
	}

	private sealed class LibraryTraceListener : TraceListener
	{
		public override void Write(string message) { }

		public override void WriteLine(string message) => Current.Value?.Write("[lib]", message?.Trim());
	}
}
