using System;
using System.Collections.Generic;
using System.Linq;

namespace Xmf2.NavigationGraph.Droid
{
	internal sealed class FragmentHostState<TFragment>
	{
		private readonly List<TFragment> _deferredPops = new();
		private readonly List<TFragment> _removedSinceSave = new();

		public IReadOnlyList<TFragment> DeferredPops => _deferredPops;

		public IReadOnlyList<TFragment> RemovedSinceSave => _removedSinceSave;

		public void DeferPops(IEnumerable<TFragment> fragments) => _deferredPops.AddRange(fragments);

		public void Removed(TFragment fragment) => _removedSinceSave.Add(fragment);

		public void StateSaved() => _removedSinceSave.Clear();

		public List<TFragment> TakePopped()
		{
			List<TFragment> popped = _deferredPops.Concat(_removedSinceSave).ToList();
			Clear();
			return popped;
		}

		public void Clear()
		{
			_deferredPops.Clear();
			_removedSinceSave.Clear();
		}
	}

	internal static class FragmentHostRouting
	{
		internal static bool Hosts<THost>(THost activityHost, Type activityType, THost host, Type hostActivityType) where THost : class
		{
			return activityHost != null ? activityHost == host : activityType == hostActivityType;
		}
	}
}
